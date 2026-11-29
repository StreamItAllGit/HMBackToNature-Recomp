// @module: HMBackToNatureRecomp.Module.Saves.SaveMigrationHelper
// @purpose: Automatic non-destructive migration of legacy .mcr memory cards and .rst quick-saves into canonical v0.3.0 data paths.
// @depends-on: System, System.Collections.Generic, System.IO, Foundation.Core
// @exports: SaveMigrationReport, SaveMigrationHelper

using Foundation.Core;
#if !HMBTN_LAUNCHER_INTERNAL
using reStation.Core.Bios;
#endif

#if HMBTN_LAUNCHER_INTERNAL
namespace HMBackToNatureRecomp.Launcher.Saves;
#else
namespace HMBackToNatureRecomp.Module.Saves;
#endif

/// <summary>Summary produced by <see cref="SaveMigrationHelper.MigrateLegacySavesAndMemcardsIfNeeded"/>.</summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
sealed record SaveMigrationReport(int CopiedMemcards, int CopiedQuickSaves, IReadOnlyList<string> Warnings);

/// <summary>
/// Performs automatic non-destructive alias copy of legacy PS1 memory cards (<c>.mcr</c>) and
/// quick-saves (<c>.rst</c>) into canonical <c>meadowvalley-backtoearth-slateone-04</c> paths.
/// </summary>
#if HMBTN_LAUNCHER_INTERNAL
internal
#else
public
#endif
static class SaveMigrationHelper
{
    private const string CanonicalModuleId = "meadowvalley-backtoearth-slateone-04";
    private const string LegacyModuleId = "hmbacktonature-recomp";
    private const string SerialNumber = "SLUS-01115";

    /// <summary>Non-destructively copies legacy .mcr memory cards and .rst quick-saves into canonical or <paramref name="saveDirOverride"/> paths.</summary>
    public static SaveMigrationReport MigrateLegacySavesAndMemcardsIfNeeded(
        string dataDir, string? saveDirOverride, Action<string>? logInfo = null, Action<string>? logWarn = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDir);
        string resolvedDataDir = Path.GetFullPath(dataDir);
        string baseSaveDir = ResolveBaseSaveDir(resolvedDataDir, saveDirOverride);
        string memcardsDir = Path.Combine(baseSaveDir, "memcards");
        string savesDir = Path.Combine(baseSaveDir, "saves");

        List<string> warnings = [];
        int copiedMemcards = MigrateMemcards(resolvedDataDir, memcardsDir, savesDir, logInfo, logWarn, warnings);
        int copiedQuickSaves = MigrateQuickSaves(savesDir, logInfo, logWarn, warnings);
        return new SaveMigrationReport(copiedMemcards, copiedQuickSaves, warnings);
    }

    private static string ResolveBaseSaveDir(string resolvedDataDir, string? saveDirOverride)
    {
        if (string.IsNullOrWhiteSpace(saveDirOverride)) return resolvedDataDir;
#if !HMBTN_LAUNCHER_INTERNAL
        return MemCardMcrStore.ResolveSaveBaseDir(resolvedDataDir, saveDirOverride);
#else
        string trimmed = saveDirOverride.Trim();
        string candidate = Path.IsPathRooted(trimmed)
            ? Path.GetFullPath(trimmed)
            : Path.Combine(resolvedDataDir, trimmed);
        return AppEnvironment.AssertPathContained(candidate, resolvedDataDir);
#endif
    }

    /// <summary>Non-destructively copies legacy .mcr memory cards and .rst quick-saves into canonical paths when missing.</summary>
    public static SaveMigrationReport MigrateLegacySavesAndMemcardsIfNeeded(
        string dataDir, Action<string>? logInfo = null, Action<string>? logWarn = null) =>
        MigrateLegacySavesAndMemcardsIfNeeded(dataDir, null, logInfo, logWarn);

    private static int MigrateMemcards(
        string resolvedDataDir, string memcardsDir, string savesDir,
        Action<string>? logInfo, Action<string>? logWarn, List<string> warnings)
    {
        int copied = 0;
        for (int slot = 1; slot <= 2; slot++)
        {
            string destPath = AppEnvironment.AssertPathContained(
                Path.Combine(memcardsDir, $"memcard_{CanonicalModuleId}_slot{slot}.mcr"), memcardsDir);
            if (File.Exists(destPath)) continue;

            string[] candidateNames =
            [
                $"memcard_{LegacyModuleId}_slot{slot}.mcr",
                $"memcard_{SerialNumber}_slot{slot}.mcr",
                $"memcard_slot{slot}.mcr"
            ];
            if (TryFindFirstValidCandidate(resolvedDataDir, [memcardsDir, savesDir], candidateNames) is not { } sourcePath)
                continue;

            if (TryAtomicCopyIfMissing(sourcePath, destPath, logWarn, warnings))
            {
                copied++;
                logInfo?.Invoke($"[SAVE_MIGRATED] Copied legacy memory card '{sourcePath}' -> '{destPath}'.");
            }
        }
        return copied;
    }

    private static string? TryFindFirstValidCandidate(string resolvedDataDir, string[] searchDirs, string[] candidateNames)
    {
        foreach (string fileName in candidateNames)
        {
            foreach (string dir in searchDirs)
            {
                if (!Directory.Exists(dir)) continue;
                string candidate = AppEnvironment.AssertPathContained(Path.Combine(dir, fileName), resolvedDataDir);
                if (IsValidNonEmptyFile(candidate)) return candidate;
            }
        }
        return null;
    }

    private static int MigrateQuickSaves(string savesDir, Action<string>? logInfo, Action<string>? logWarn, List<string> warnings)
    {
        if (!Directory.Exists(savesDir)) return 0;

        int copied = 0;
        foreach (string prefix in (string[])[LegacyModuleId, SerialNumber])
        {
            string[] matches = Directory.GetFiles(savesDir, $"{prefix}_slot*.rst", SearchOption.TopDirectoryOnly);
            Array.Sort(matches, StringComparer.OrdinalIgnoreCase);
            foreach (string match in matches)
            {
                string srcPath = AppEnvironment.AssertPathContained(match, savesDir);
                if (!IsValidNonEmptyFile(srcPath)) continue;

                string suffix = Path.GetFileName(srcPath)[(prefix.Length + 1)..];
                string destPath = AppEnvironment.AssertPathContained(
                    Path.Combine(savesDir, $"{CanonicalModuleId}_{suffix}"), savesDir);
                if (File.Exists(destPath)) continue;

                if (TryAtomicCopyIfMissing(srcPath, destPath, logWarn, warnings))
                {
                    copied++;
                    logInfo?.Invoke($"[SAVE_MIGRATED] Copied legacy quick-save '{srcPath}' -> '{destPath}'.");
                }
            }
        }
        return copied;
    }

    private static bool IsValidNonEmptyFile(string path)
        => new FileInfo(path) is { Exists: true, Length: > 0 };

    private static bool TryAtomicCopyIfMissing(string sourcePath, string destPath, Action<string>? logWarn, List<string> warnings)
    {
        if (File.Exists(destPath)) return false;
        if (Path.GetDirectoryName(destPath) is { Length: > 0 } destDir) Directory.CreateDirectory(destDir);

        string tmpPath = $"{destPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.Copy(sourcePath, tmpPath, overwrite: true);
            if (File.Exists(destPath)) return false;
            File.Move(tmpPath, destPath, overwrite: false);
            return true;
        }
        catch (IOException) when (File.Exists(destPath)) { return false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            string msg = $"[SAVE_MIGRATION_WARN] Failed to copy '{sourcePath}' -> '{destPath}': {ex.Message}";
            warnings.Add(msg);
            logWarn?.Invoke(msg);
            return false;
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                try { File.Delete(tmpPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
