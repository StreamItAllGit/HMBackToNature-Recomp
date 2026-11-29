// @module: HMBackToNatureRecomp.Installer.InstallerLegacyMigrationHelper
// @purpose: Canonical data\config\settings.json profile persistence and opt-in legacy HMBackToNatureRecomp rescue preserving ROMs, saves, memcards, and configs.
// @depends-on: System.Globalization, System.Runtime.InteropServices, System.Text, System.Text.Json, System.Text.Json.Nodes, Foundation.Core, Foundation.Installer
// @exports: InstallerLegacyMigrationHelper

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Foundation.Core;
using Foundation.Installer;

namespace HMBackToNatureRecomp.Installer;

internal static class InstallerLegacyMigrationHelper
{
    private static readonly JsonSerializerOptions WriteOpts = new() { WriteIndented = true };

    internal static string NormalizeProfileId(string? raw) =>
        string.Equals(raw?.Trim(), "full", StringComparison.OrdinalIgnoreCase) ? "full" : "lightweight";

    internal static string ResolveCanonicalSettingsPath(string dataDir) =>
        Path.Combine(Path.GetFullPath(dataDir), "config", "settings.json");

    internal static void PersistInstallProfileSettings(
        string dataDir, string installDir, string profileId, string? reEngineDir, string? suiteDir, InstallerRuntimeContext ctx)
    {
        if (string.IsNullOrWhiteSpace(dataDir) || ctx.DryRun) return;
        string fullData = Path.GetFullPath(dataDir);
        string settingsPath = ResolveCanonicalSettingsPath(fullData);
        string legacyFlatPath = Path.Combine(fullData, "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);

        if (!File.Exists(settingsPath) && File.Exists(legacyFlatPath))
            File.Copy(legacyFlatPath, settingsPath, overwrite: false);

        JsonObject root = TryLoadObject(settingsPath) ?? new JsonObject();
        root["schemaVersion"] = 2;
        root["appId"] = InstallerArgsAndContainment.AppId;
        root["updatedAtUtc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        root["installProfile"] = NormalizeProfileId(profileId);
        root["umbrellaSubpath"] = InstallerArgsAndContainment.UmbrellaSubpath;

        string fullInstall = Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        DirectoryInfo? installParent = Directory.GetParent(fullInstall);
        string? fullReEngine = !string.IsNullOrWhiteSpace(reEngineDir)
            ? InstallerPathResolver.NormalizeReEngineDir(reEngineDir)
            : null;
        string? inferredRe = fullReEngine ?? InstallerPathResolver.TryExtractReEngineRootFromGameDir(fullInstall)
            ?? (installParent is not null && string.Equals(installParent.Name, "games", StringComparison.OrdinalIgnoreCase) && installParent.Parent is { } gp
                ? InstallerPathResolver.NormalizeReEngineDir(gp.FullName) : null);
        string? resolvedReEngine = inferredRe ?? (!string.IsNullOrWhiteSpace(suiteDir) ? InstallerPathResolver.NormalizeReEngineDir(suiteDir) : null);
        string? resolvedSuite = !string.IsNullOrWhiteSpace(suiteDir)
            ? InstallerPathResolver.NormalizeReEngineDir(suiteDir) : resolvedReEngine;

        if (!string.IsNullOrWhiteSpace(resolvedSuite) && !InstallerPathResolver.IsMisnestedInstallPath(resolvedSuite))
            root["suiteInstallDir"] = resolvedSuite;
        else if (root["suiteInstallDir"]?.GetValue<string?>() is { } prevSuite && InstallerPathResolver.IsMisnestedInstallPath(prevSuite))
            root.Remove("suiteInstallDir");

        if (!string.IsNullOrWhiteSpace(resolvedReEngine) && !InstallerPathResolver.IsMisnestedInstallPath(resolvedReEngine))
            root["reEngineInstallDir"] = resolvedReEngine;
        else if (root["reEngineInstallDir"]?.GetValue<string?>() is { } prevRe && InstallerPathResolver.IsMisnestedInstallPath(prevRe))
            root.Remove("reEngineInstallDir");

        WriteFileAtomically(settingsPath, root.ToJsonString(WriteOpts));
        ctx.WriteLog("CONFIG", $"Persisted installProfile='{root["installProfile"]}' to '{settingsPath}'.");
    }

    internal static void TryHealMisnestedInstall(
        string targetDataDir, string targetInstallDir, string? misnestedRoot, HostCliOptions host, InstallerRuntimeContext ctx)
    {
        if (ctx.DryRun || string.IsNullOrWhiteSpace(misnestedRoot) || !Directory.Exists(misnestedRoot) ||
            PathsEqual(misnestedRoot, targetInstallDir) || !InstallerPathResolver.IsMisnestedInstallPath(misnestedRoot))
            return;

        int copied = CopyUserDataFromRoot(misnestedRoot, Path.GetFullPath(targetDataDir));
        ctx.WriteLog("HEAL", $"Migrated user data from misnested install '{misnestedRoot}' to '{targetInstallDir}' (copiedFiles={copied}).");
        if (HasNonUserFilesToClean(misnestedRoot) && ShouldCleanupLegacyInstall(misnestedRoot, host, ctx))
        {
            TryCleanupNonUserLegacyFiles(misnestedRoot);
            PruneEmptyNestedWrapperDirs(misnestedRoot);
            ctx.WriteLog("HEAL", $"Cleaned non-user binaries from misnested install '{misnestedRoot}'.");
        }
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
            int rootCopied = CopyUserDataFromRoot(legacyRoot, fullTargetData);
            copiedFiles += rootCopied;
            if (rootCopied > 0 && ShouldCleanupLegacyInstall(legacyRoot, host, ctx))
                TryCleanupNonUserLegacyFiles(legacyRoot);
        }

        ctx.WriteLog("MIGRATE", $"Legacy migration checked (copiedFiles={copiedFiles}).");
    }

    private static int CopyUserDataFromRoot(string srcRoot, string fullTargetData)
    {
        int copiedFiles = 0;
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "data", "rom"), Path.Combine(fullTargetData, "rom"));
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "data", "saves"), Path.Combine(fullTargetData, "saves"));
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "saves"), Path.Combine(fullTargetData, "saves"));
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "data", "memcards"), Path.Combine(fullTargetData, "memcards"));
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "memcards"), Path.Combine(fullTargetData, "memcards"));
        copiedFiles += CopySubtreeIfMissing(Path.Combine(srcRoot, "data", "config"), Path.Combine(fullTargetData, "config"));

        string legacySettings = File.Exists(Path.Combine(srcRoot, "data", "settings.json"))
            ? Path.Combine(srcRoot, "data", "settings.json") : Path.Combine(srcRoot, "settings.json");
        string targetSettings = Path.Combine(fullTargetData, "settings.json");
        if (File.Exists(legacySettings) && !File.Exists(targetSettings))
        {
            Directory.CreateDirectory(fullTargetData);
            File.Copy(legacySettings, targetSettings, overwrite: false);
            copiedFiles++;
        }
        return copiedFiles;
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
                string full = Path.GetFullPath(root);
                yield return Path.Combine(full, "legacy", "HMBackToNatureRecomp");
                yield return Path.Combine(full, "legacy", "HMBackToNature-Recomp");
                yield return Path.Combine(full, "games", "HMBackToNatureRecomp");
            }
            yield break;
        }

        SandboxResolution? sandbox = ctx.IsSandboxActive ? ctx.Sandbox : null;
        if (!ctx.ShouldSuppressHostMutations)
        {
            if (TryReadValidatedRegistryPath(ctx.Registry, InstallerPathResolver.ProductUninstallSubKey, "InstallLocation", sandbox) is { } curGame &&
                InstallerPathResolver.IsMisnestedInstallPath(curGame))
                yield return curGame;
            if (TryReadValidatedRegistryPath(ctx.Registry, InstallerPathResolver.LegacyGameUninstallSubKey, "InstallLocation", sandbox) is { } regLegacy)
                yield return regLegacy;
            if (TryReadValidatedRegistryPath(ctx.Registry, InstallerEngine.SharedStreamItAllRegistrySubKey, InstallerEngine.LastInstallBaseDirValueName, sandbox) is { } rawBase &&
                InstallerPathResolver.TrySanitizeLastInstallBaseDir(rawBase) is { } cleanBase)
                yield return Path.Combine(cleanBase, "StreamItAll", "reEngine", "games", "HMBackToNatureRecomp");
        }

        string localAppData = KnownFolderPaths.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, sandbox ?? SandboxResolution.Inactive);
        if (string.IsNullOrWhiteSpace(localAppData)) yield break;
        yield return Path.Combine(localAppData, "Programs", "StreamItAll", "reEngine", "games", "HMBackToNatureRecomp");
        yield return Path.Combine(localAppData, "Programs", "StreamItAll", "HMBackToNatureRecomp");
        yield return Path.Combine(localAppData, "Programs", "HMBackToNature-Recomp");
        yield return Path.Combine(localAppData, "Programs", "HMBackToNatureRecomp");
    }

    private static string? TryReadValidatedRegistryPath(
        IPlatformRegistry registry, string subKey, string valueName, SandboxResolution? sandbox)
    {
        string? raw = registry.GetValue(PlatformRegistryHive.CurrentUser, subKey, valueName)?.AsString();
        if (string.IsNullOrWhiteSpace(raw) || !Path.IsPathFullyQualified(raw.Trim())) return null;
        string full = Path.GetFullPath(raw.Trim().Trim('"'));
        return sandbox is { IsSandboxActive: true } && !SandboxEnvironmentSeam.IsPathWithinSandbox(full, sandbox) ? null : full;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    private static bool ShouldCleanupLegacyInstall(string legacyRoot, HostCliOptions host, InstallerRuntimeContext ctx)
    {
        bool suppressModals = ctx.ShouldSuppressLiveHostMutations ||
                              !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS"));
        if (!host.Silent && !suppressModals && Environment.UserInteractive && OperatingSystem.IsWindows())
        {
            const uint mbYesNo = 0x00000004;
            const uint mbIconQuestion = 0x00000020;
            const int idYes = 6;
            return MessageBoxW(
                IntPtr.Zero,
                $"Migrated your ROMs, saves, configs, and memory cards from '{legacyRoot}'.\n\nRemove legacy non-user application binaries from that old folder? (Your data\\rom\\, saves\\, memcards\\, and config\\ will not be deleted.)",
                $"{InstallerArgsAndContainment.DisplayName} — Confirm Legacy Cleanup",
                mbYesNo | mbIconQuestion) == idYes;
        }
        return host.ConfirmLegacyCleanup;
    }

    private static bool HasNonUserFilesToClean(string root) =>
        File.Exists(Path.Combine(root, ".ready")) || File.Exists(Path.Combine(root, "settings.example.json")) ||
        Directory.Exists(Path.Combine(root, "app")) || Directory.Exists(Path.Combine(root, "logs")) ||
        Directory.EnumerateFiles(root, "*.exe").Any() || Directory.EnumerateFiles(root, "*.dll").Any();

    private static void TryCleanupNonUserLegacyFiles(string legacyRoot)
    {
        foreach (string file in Directory.EnumerateFiles(legacyRoot, "*", SearchOption.TopDirectoryOnly))
        {
            string name = Path.GetFileName(file);
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                name.Equals(".ready", StringComparison.OrdinalIgnoreCase) || name.Equals("settings.example.json", StringComparison.OrdinalIgnoreCase))
                try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        foreach (string dir in new[] { Path.Combine(legacyRoot, "app"), Path.Combine(legacyRoot, "logs") })
            if (Directory.Exists(dir)) try { Directory.Delete(dir, recursive: true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static void PruneEmptyNestedWrapperDirs(string misnestedRoot)
    {
        DirectoryInfo? cursor = new(Path.GetFullPath(misnestedRoot));
        while (cursor is not null && cursor.Exists && !Directory.EnumerateFileSystemEntries(cursor.FullName).Any())
        {
            string name = cursor.Name;
            DirectoryInfo? parent = cursor.Parent;
            try { cursor.Delete(false); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { break; }
            if (string.Equals(name, "StreamItAll", StringComparison.OrdinalIgnoreCase) ||
                parent is null || string.Equals(parent.Name, "engines", StringComparison.OrdinalIgnoreCase))
                break;
            cursor = parent;
        }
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
