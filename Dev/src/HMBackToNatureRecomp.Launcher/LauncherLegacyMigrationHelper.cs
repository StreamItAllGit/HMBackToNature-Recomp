// @module: HMBackToNatureRecomp.Launcher.LauncherLegacyMigrationHelper
// @purpose: Opt-in legacy install rescue preserving user ROMs, saves, memory cards, configs, and settings without deleting user files.
// @depends-on: System, System.IO, Foundation.Core
// @exports: LauncherLegacyMigrationHelper

using Foundation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherLegacyMigrationHelper
{
    internal static void Run(string dataDir, LauncherCliOptions options, LauncherLogSession log)
    {
        if (!options.MigrateLegacy) return;
        int copied = 0;
        foreach (string legacyRoot in EnumerateLegacyRoots(options))
        {
            if (!Directory.Exists(legacyRoot)) continue;
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "data", "rom"), Path.Combine(dataDir, "rom"));
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "data", "saves"), Path.Combine(dataDir, "saves"));
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "saves"), Path.Combine(dataDir, "saves"));
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "data", "memcards"), Path.Combine(dataDir, "memcards"));
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "memcards"), Path.Combine(dataDir, "memcards"));
            copied += CopyMissingFiles(Path.Combine(legacyRoot, "data", "config"), Path.Combine(dataDir, "config"));
            string legacyCfg = File.Exists(Path.Combine(legacyRoot, "data", "settings.json"))
                ? Path.Combine(legacyRoot, "data", "settings.json") : Path.Combine(legacyRoot, "settings.json");
            string dstCfg = Path.Combine(dataDir, "settings.json");
            if (File.Exists(legacyCfg) && !File.Exists(dstCfg)) { Directory.CreateDirectory(dataDir); File.Copy(legacyCfg, dstCfg, overwrite: false); copied++; }
        }
        log.Info("MIGRATE", $"Opt-in launcher legacy migration completed (copiedFiles={copied}).");
    }

    private static IEnumerable<string> EnumerateLegacyRoots(LauncherCliOptions options)
    {
        if (LauncherCliAndContainment.IsIsolatedTestEnabled() && !string.IsNullOrWhiteSpace(options.DataDir))
        {
            string b = LauncherCliAndContainment.ResolveIsolatedBoundary(options.DataDir);
            yield return Path.Combine(b, "legacy", "HMBackToNatureRecomp");
            yield return Path.Combine(b, "legacy", "HMBackToNature-Recomp");
            yield break;
        }
        string local = KnownFolderPaths.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local)) yield break;
        yield return Path.Combine(local, "Programs", "StreamItAll", "reEngine", "games", "HMBackToNatureRecomp");
        yield return Path.Combine(local, "Programs", "HMBackToNature-Recomp");
        yield return Path.Combine(local, "Programs", "HMBackToNatureRecomp");
        yield return Path.Combine(local, "Programs", "StreamItAll", "HMBackToNatureRecomp");
    }

    private static int CopyMissingFiles(string srcDir, string dstDir)
    {
        if (!Directory.Exists(srcDir)) return 0;
        int copied = 0;
        foreach (string src in Directory.EnumerateFiles(srcDir, "*", SearchOption.AllDirectories))
        {
            string dst = Path.Combine(dstDir, Path.GetRelativePath(srcDir, src));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            if (!File.Exists(dst)) { File.Copy(src, dst, overwrite: false); copied++; }
        }
        return copied;
    }
}
