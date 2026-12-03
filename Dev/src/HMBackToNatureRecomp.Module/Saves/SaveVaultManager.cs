// @module: HMBackToNatureRecomp.Module.Saves.SaveVaultManager
// @purpose: Contained rolling Save Vault snapshots and 1-step QuickSave/QuickLoad Undo buffers (REC-26, REC-28).
// @depends-on: System, System.Collections.Generic, System.Globalization, System.IO, System.Security.Cryptography, System.Text, Foundation.Core
// @exports: SaveVaultEntry, SaveVaultManager

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Foundation.Core;

namespace HMBackToNatureRecomp.Module.Saves;

/// <summary>Metadata record for a single SHA-256 verified snapshot in the Save Vault.</summary>
public sealed record SaveVaultEntry(
    string BackupPath,
    string FileName,
    string Sha256Hex,
    long SizeBytes,
    DateTime CreatedAtUtc);

/// <summary>
/// Provides fail-closed contained rolling save backups inside <c>&lt;baseSaveDir&gt;\vault\</c>
/// plus 1-step reversible <c>.prev</c> undo buffers for QuickSave overwrites and QuickLoad restores.
/// </summary>
public sealed class SaveVaultManager
{
    private readonly string _baseSaveDirectory;
    private readonly string _vaultDirectory;
    private long _snapshotCounter;

    private SaveVaultManager(string baseSaveDirectory, string vaultDirectory)
    {
        _baseSaveDirectory = baseSaveDirectory;
        _vaultDirectory = vaultDirectory;
    }

    public string BaseSaveDirectory => _baseSaveDirectory;

    public string VaultDirectory => _vaultDirectory;

    public static SaveVaultManager FromBaseSaveDirectory(string baseSaveDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseSaveDirectory);
        string resolvedBase = Path.GetFullPath(baseSaveDirectory);
        string vaultDir = Path.GetFullPath(Path.Combine(resolvedBase, "vault"));
        _ = AppEnvironment.AssertPathContained(vaultDir, resolvedBase);
        AssertNotReparsePoint(resolvedBase);
        AssertNotReparsePoint(vaultDir);
        return new SaveVaultManager(resolvedBase, vaultDir);
    }

    public SaveVaultEntry CreateVaultSnapshot(string sourceFilePath, int maxRetained = 5)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        if (maxRetained < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRetained), "Retention cap must be at least 1.");
        }

        string resolvedSource = Path.GetFullPath(sourceFilePath);
        _ = AppEnvironment.AssertPathContained(resolvedSource, _baseSaveDirectory);
        if (!File.Exists(resolvedSource))
        {
            throw new FileNotFoundException($"Save source file not found: '{resolvedSource}'.", resolvedSource);
        }

        Directory.CreateDirectory(_vaultDirectory);
        AssertNotReparsePoint(_vaultDirectory);

        byte[] payload = File.ReadAllBytes(resolvedSource);
        string shaHex = ComputeSha256Hex(payload);
        string baseName = Path.GetFileName(resolvedSource);
        long seq = Interlocked.Increment(ref _snapshotCounter);
        DateTime nowUtc = DateTime.UtcNow;
        string stamp = nowUtc.ToString("yyyyMMddTHHmmssfff", CultureInfo.InvariantCulture);
        string snapName = $"{baseName}.{stamp}_{seq:D4}.bak";
        string destPath = Path.GetFullPath(Path.Combine(_vaultDirectory, snapName));
        _ = AppEnvironment.AssertPathContained(destPath, _vaultDirectory);

        WriteBytesAtomically(destPath, payload);
        WriteTextAtomically(destPath + ".sha256", shaHex);
        PruneOldSnapshots(baseName, maxRetained);

        return new SaveVaultEntry(destPath, snapName, shaHex, payload.LongLength, nowUtc);
    }

    public IReadOnlyList<SaveVaultEntry> ListSnapshots(string sourceFileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFileName);
        if (!Directory.Exists(_vaultDirectory))
        {
            return Array.Empty<SaveVaultEntry>();
        }

        string cleanName = Path.GetFileName(sourceFileName);
        var entries = new List<SaveVaultEntry>();
        foreach (string path in Directory.EnumerateFiles(_vaultDirectory, cleanName + ".*.bak", SearchOption.TopDirectoryOnly))
        {
            var info = new FileInfo(path);
            string sidecarPath = path + ".sha256";
            string sha = File.Exists(sidecarPath)
                ? File.ReadAllText(sidecarPath).Trim()
                : ComputeSha256Hex(File.ReadAllBytes(path));
            entries.Add(new SaveVaultEntry(path, info.Name, sha, info.Length, info.CreationTimeUtc));
        }

        entries.Sort((a, b) => string.CompareOrdinal(b.FileName, a.FileName));
        return entries;
    }

    public string? BackupQuickSaveBeforeOverwrite(string slotPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotPath);
        string resolvedSlot = Path.GetFullPath(slotPath);
        _ = AppEnvironment.AssertPathContained(resolvedSlot, _baseSaveDirectory);
        if (!File.Exists(resolvedSlot))
        {
            return null;
        }

        string prevPath = resolvedSlot + ".prev";
        _ = AppEnvironment.AssertPathContained(prevPath, _baseSaveDirectory);
        byte[] existing = File.ReadAllBytes(resolvedSlot);
        WriteBytesAtomically(prevPath, existing);
        return prevPath;
    }

    public bool TryUndoLastQuickSave(string slotPath, out string restoredPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotPath);
        string resolvedSlot = Path.GetFullPath(slotPath);
        _ = AppEnvironment.AssertPathContained(resolvedSlot, _baseSaveDirectory);
        string prevPath = resolvedSlot + ".prev";
        _ = AppEnvironment.AssertPathContained(prevPath, _baseSaveDirectory);

        restoredPath = resolvedSlot;
        if (!File.Exists(prevPath))
        {
            return false;
        }

        byte[] previousBytes = File.ReadAllBytes(prevPath);
        WriteBytesAtomically(resolvedSlot, previousBytes);
        File.Delete(prevPath);
        return true;
    }

    public string CapturePreQuickLoadSnapshot(string slotPath, ReadOnlySpan<byte> preLoadBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotPath);
        string resolvedSlot = Path.GetFullPath(slotPath);
        _ = AppEnvironment.AssertPathContained(resolvedSlot, _baseSaveDirectory);

        Directory.CreateDirectory(_vaultDirectory);
        AssertNotReparsePoint(_vaultDirectory);

        string slotName = Path.GetFileName(resolvedSlot);
        string undoPath = Path.GetFullPath(Path.Combine(_vaultDirectory, slotName + ".preload.undo"));
        _ = AppEnvironment.AssertPathContained(undoPath, _vaultDirectory);
        WriteBytesAtomically(undoPath, preLoadBytes);
        return undoPath;
    }

    public bool TryUndoLastQuickLoad(string slotPath, out byte[] restoredBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotPath);
        string resolvedSlot = Path.GetFullPath(slotPath);
        _ = AppEnvironment.AssertPathContained(resolvedSlot, _baseSaveDirectory);

        string slotName = Path.GetFileName(resolvedSlot);
        string undoPath = Path.GetFullPath(Path.Combine(_vaultDirectory, slotName + ".preload.undo"));
        _ = AppEnvironment.AssertPathContained(undoPath, _vaultDirectory);

        if (!File.Exists(undoPath))
        {
            restoredBytes = Array.Empty<byte>();
            return false;
        }

        restoredBytes = File.ReadAllBytes(undoPath);
        File.Delete(undoPath);
        return true;
    }

    private void PruneOldSnapshots(string baseName, int maxRetained)
    {
        IReadOnlyList<SaveVaultEntry> existing = ListSnapshots(baseName);
        for (int i = maxRetained; i < existing.Count; i++)
        {
            string oldBak = existing[i].BackupPath;
            string oldSha = oldBak + ".sha256";
            if (File.Exists(oldBak))
            {
                File.Delete(oldBak);
            }

            if (File.Exists(oldSha))
            {
                File.Delete(oldSha);
            }
        }
    }

    private void WriteBytesAtomically(string destPath, ReadOnlySpan<byte> bytes)
    {
        string? dir = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tmpPath = destPath + ".tmp";
        _ = AppEnvironment.AssertPathContained(tmpPath, _baseSaveDirectory);
        File.WriteAllBytes(tmpPath, bytes.ToArray());
        File.Move(tmpPath, destPath, overwrite: true);
    }

    private void WriteTextAtomically(string destPath, string content)
    {
        byte[] utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(content);
        WriteBytesAtomically(destPath, utf8);
    }

    private static string ComputeSha256Hex(byte[] bytes)
    {
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void AssertNotReparsePoint(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            FileAttributes attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException($"Fail-Closed Path Containment Violation: '{path}' cannot be a reparse point.");
            }
        }
    }
}
