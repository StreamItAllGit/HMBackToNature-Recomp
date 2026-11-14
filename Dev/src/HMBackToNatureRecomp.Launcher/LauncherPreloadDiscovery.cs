// @module: HMBackToNatureRecomp.Launcher.LauncherPreloadDiscovery
// @purpose: Discovers clean-room module manifests and recursive user-supplied data\rom disc files.
// @depends-on: Foundation.Core, reEngine.Core
// @exports: LauncherPreloadDiscovery

using Foundation.Core;
using reEngine.Core.Manifests;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherPreloadDiscovery
{
    private static readonly Dictionary<string, int> OpticalPriority = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cue"] = 0, [".chd"] = 1, [".iso"] = 2, [".bin"] = 3, [".img"] = 4
    };

    internal static void TryDiscoverPreloadFromRoots(
        SandboxEnvironment sandbox, string baseDir, string modulePath, RecompPackageManifest manifest,
        ref string? preloadDir, ref string? discPath)
    {
        var trimmedData = sandbox.DataDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var dataParent = Path.GetFileName(trimmedData).Equals("data", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(trimmedData)
            : null;
        var packageRoots = new[]
        {
            dataParent, sandbox.DataDirectory, RecompPackageReader.ResolveModuleRootDirectory(modulePath),
            Path.GetDirectoryName(modulePath), Path.Combine(baseDir, "app"), baseDir
        };

        foreach (var root in packageRoots.Where(static p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase)!)
        {
            var found = RecompPackageReader.DiscoverPreloadMedia(root!, manifest);
            if (found.DiscoveredMediaFiles.Count > 0)
            {
                preloadDir = found.PreloadDirectory;
                discPath = found.PrimaryMediaPath ?? found.DiscoveredMediaFiles[0];
                return;
            }
        }

        var romDirs = new[] { Path.Combine(sandbox.DataDirectory, "rom"), Path.Combine(baseDir, "data", "rom") };
        foreach (var romDir in romDirs.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var primary = ResolvePrimaryMediaFile(romDir);
            if (primary is not null)
            {
                preloadDir = romDir;
                discPath = primary;
                return;
            }
        }
    }

    internal static string? ResolvePrimaryMediaFile(string dir) =>
        Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
            .Where(file => OpticalPriority.ContainsKey(Path.GetExtension(file)) ||
                           Path.GetFileName(file).Equals("SLUS_011.15", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => OpticalPriority.TryGetValue(Path.GetExtension(file), out var rank) ? rank : int.MaxValue - 1)
            .ThenBy(file => file, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

    internal static string? ResolveModuleManifestPath(string? explicitPath, string baseDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var full = Path.GetFullPath(explicitPath);
            if (Directory.Exists(full))
                full = Path.Combine(full, "module.recomp.json");

            return File.Exists(full) ? full : null;
        }

        var directCandidates = new[]
        {
            Path.Combine(baseDir, "module.recomp.json"),
            Path.Combine(baseDir, "app", "module.recomp.json"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "module.recomp.json"))
        };
        var hit = directCandidates.FirstOrDefault(File.Exists);
        if (hit is not null)
            return hit;

        for (var dir = new DirectoryInfo(Path.GetFullPath(baseDir)); dir is not null; dir = dir.Parent)
        {
            var devManifest = Path.Combine(dir.FullName, "Dev", "module.recomp.json");
            if (File.Exists(devManifest))
                return devManifest;

            var localManifest = Path.Combine(dir.FullName, "module.recomp.json");
            if (File.Exists(localManifest))
                return localManifest;
        }

        return null;
    }
}
