// @module: HMBackToNatureRecomp.Installer.InstallerLegacyMigrationHelper
// @purpose: Install profile persistence and opt-in legacy flat-install rescue preserving user ROMs, saves, and memcards.
// @depends-on: System.Text, System.Text.Json, System.Text.Json.Nodes, System.Windows.Forms, Foundation.Installer
// @exports: InstallerLegacyMigrationHelper

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerLegacyMigrationHelper
{
    private static readonly JsonSerializerOptions WriteOpts = new() { WriteIndented = true };

    internal static string NormalizeProfileId(string? raw) =>
        string.Equals(raw?.Trim(), "full", StringComparison.OrdinalIgnoreCase) ? "full" : "lightweight";

    internal static void PersistInstallProfileSettings(
        string dataDir, string installDir, string profileId, string? reEngineDir, string? suiteDir, InstallerRuntimeContext ctx)
    {
        if (string.IsNullOrWhiteSpace(dataDir) || ctx.DryRun) return;
        string fullData = Path.GetFullPath(dataDir);
        Directory.CreateDirectory(fullData);
        string settingsPath = Path.Combine(fullData, "settings.json");

        JsonObject root = TryLoadObject(settingsPath) ?? new JsonObject();
        root["schemaVersion"] = 2;
        root["appId"] = "hmbacktonature-recomp";
        root["updatedAtUtc"] = DateTimeOffset.UtcNow.ToString("O");
        root["installProfile"] = NormalizeProfileId(profileId);
        root["umbrellaSubpath"] = InstallerArgsAndContainment.UmbrellaSubpath;

        string fullInstall = Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        DirectoryInfo? installParent = Directory.GetParent(fullInstall);
        string? fullReEngine = !string.IsNullOrWhiteSpace(reEngineDir)
            ? Path.GetFullPath(reEngineDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : null;

        string? resolvedSuite = !string.IsNullOrWhiteSpace(suiteDir)
            ? Path.GetFullPath(suiteDir)
            : (installParent is not null && string.Equals(installParent.Name, "games", StringComparison.OrdinalIgnoreCase)
                ? installParent.Parent?.FullName
                : (fullReEngine is not null
                    ? (string.Equals(Path.GetFileName(fullReEngine), "reEngine", StringComparison.OrdinalIgnoreCase)
                        ? Directory.GetParent(fullReEngine)?.FullName
                        : fullReEngine)
                    : null));
        if (!string.IsNullOrWhiteSpace(resolvedSuite))
            root["suiteInstallDir"] = resolvedSuite;

        string? resolvedReEngine = fullReEngine ?? (resolvedSuite is not null ? Path.Combine(resolvedSuite, "reEngine") : null);
        if (!string.IsNullOrWhiteSpace(resolvedReEngine))
            root["reEngineInstallDir"] = resolvedReEngine;

        WriteFileAtomically(settingsPath, root.ToJsonString(WriteOpts));
        ctx.WriteLog("CONFIG", $"Persisted installProfile='{root["installProfile"]}' to '{settingsPath}'.");
    }

    internal static void TryMigrateLegacyInstall(
        string targetDataDir, string targetInstallDir, HostCliOptions host, InstallerRuntimeContext ctx)
    {
        if (ctx.DryRun) return;
        string fullTargetInstall = Path.GetFullPath(targetInstallDir);
        string fullTargetData = Path.GetFullPath(targetDataDir);
        int copiedFiles = 0;

        foreach (string legacyRoot in EnumerateLegacyRoots(ctx))
        {
            if (!Directory.Exists(legacyRoot) || PathsEqual(legacyRoot, fullTargetInstall)) continue;
            copiedFiles += CopySubtreeIfMissing(Path.Combine(legacyRoot, "data", "rom"), Path.Combine(fullTargetData, "rom"));
            copiedFiles += CopySubtreeIfMissing(Path.Combine(legacyRoot, "data", "saves"), Path.Combine(fullTargetData, "saves"));
            copiedFiles += CopySubtreeIfMissing(Path.Combine(legacyRoot, "saves"), Path.Combine(fullTargetData, "saves"));
            copiedFiles += CopySubtreeIfMissing(Path.Combine(legacyRoot, "data", "memcards"), Path.Combine(fullTargetData, "memcards"));
            copiedFiles += CopySubtreeIfMissing(Path.Combine(legacyRoot, "memcards"), Path.Combine(fullTargetData, "memcards"));

            string legacySettings = File.Exists(Path.Combine(legacyRoot, "data", "settings.json"))
                ? Path.Combine(legacyRoot, "data", "settings.json")
                : Path.Combine(legacyRoot, "settings.json");
            string targetSettings = Path.Combine(fullTargetData, "settings.json");
            if (File.Exists(legacySettings) && !File.Exists(targetSettings))
            {
                Directory.CreateDirectory(fullTargetData);
                File.Copy(legacySettings, targetSettings, overwrite: false);
                copiedFiles++;
            }

            if (copiedFiles > 0 && ShouldCleanupLegacyInstall(legacyRoot, host, ctx))
                TryCleanupNonUserLegacyFiles(legacyRoot);
        }

        ctx.WriteLog("MIGRATE", $"Legacy migration checked (copiedFiles={copiedFiles}).");
    }

    private static IEnumerable<string> EnumerateLegacyRoots(InstallerRuntimeContext ctx)
    {
        if (ctx.IsIsolatedTestProcess)
        {
            string? root = !string.IsNullOrWhiteSpace(ctx.DataDirectory)
                ? InstallerArgsAndContainment.ResolveIsolatedBoundary(ctx.DataDirectory)
                : null;
            if (!string.IsNullOrWhiteSpace(root))
            {
                yield return Path.Combine(Path.GetFullPath(root), "legacy", "HMBackToNatureRecomp");
                yield return Path.Combine(Path.GetFullPath(root), "legacy", "HMBackToNature-Recomp");
            }
            yield break;
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData)) yield break;
        yield return Path.Combine(localAppData, "Programs", "HMBackToNature-Recomp");
        yield return Path.Combine(localAppData, "Programs", "HMBackToNatureRecomp");
        yield return Path.Combine(localAppData, "Programs", "StreamItAll", "HMBackToNatureRecomp");
    }

    private static bool ShouldCleanupLegacyInstall(string legacyRoot, HostCliOptions host, InstallerRuntimeContext ctx)
    {
        if (!host.Silent && !ctx.IsIsolatedTestProcess && Environment.UserInteractive && OperatingSystem.IsWindows())
        {
            return MessageBox.Show(
                $"Migrated your ROMs, saves, and memory cards from '{legacyRoot}'.\n\nRemove legacy non-user application binaries from that old folder? (Your data\\rom\\, saves\\, and memcards\\ will not be deleted.)",
                "Harvest Moon: Back to Nature Recompiled — Confirm Legacy Cleanup",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes;
        }
        return host.ConfirmLegacyCleanup;
    }

    private static void TryCleanupNonUserLegacyFiles(string legacyRoot)
    {
        foreach (string file in Directory.EnumerateFiles(legacyRoot, "*", SearchOption.TopDirectoryOnly))
        {
            if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        string appDir = Path.Combine(legacyRoot, "app");
        if (Directory.Exists(appDir))
            try { Directory.Delete(appDir, recursive: true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static int CopySubtreeIfMissing(string srcDir, string dstDir)
    {
        if (!Directory.Exists(srcDir)) return 0;
        int copied = 0;
        foreach (string src in Directory.EnumerateFiles(srcDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(srcDir, src);
            string dst = Path.Combine(dstDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            if (!File.Exists(dst)) { File.Copy(src, dst, overwrite: false); copied++; }
        }
        return copied;
    }

    private static JsonObject? TryLoadObject(string path)
    {
        if (!File.Exists(path)) return null;
        try { return JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void WriteFileAtomically(string path, string content)
    {
        string dir = Path.GetDirectoryName(path) ?? ".";
        Directory.CreateDirectory(dir);
        string tmp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try { File.WriteAllText(tmp, content, new UTF8Encoding(false)); File.Move(tmp, path, overwrite: true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    private static bool PathsEqual(string a, string b) =>
        string.Equals(
            Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
}
