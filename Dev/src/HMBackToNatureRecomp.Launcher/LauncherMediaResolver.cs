// @module: HMBackToNatureRecomp.Launcher.LauncherMediaResolver
// @purpose: Discovers clean-room module manifests and user-supplied SLUS-01115 disc media.
// @depends-on: Foundation.Core, reEngine.Core
// @exports: MediaResolutionResult, LauncherMediaResolver

using Foundation.Core;
using reEngine.Core.Manifests;

namespace HMBackToNatureRecomp.Launcher;

internal sealed record MediaResolutionResult(
    string ModulePath,
    RecompPackageManifest Manifest,
    string? DiscPath,
    string? PreloadDir);

internal static class LauncherMediaResolver
{
    private static readonly string[] MediaExtensions = [".bin", ".cue", ".iso", ".chd"];

    internal static bool TryResolveModuleAndMedia(
        LauncherCliOptions options,
        SandboxEnvironment sandbox,
        string baseDir,
        out MediaResolutionResult? result,
        out string? missingError)
    {
        result = null;
        missingError = null;

        if (!string.IsNullOrWhiteSpace(options.DiscPath))
        {
            var resolvedDisc = Path.GetFullPath(options.DiscPath);
            if (!File.Exists(resolvedDisc))
            {
                missingError = $"Missing SLUS-01115 disc image (--disc): {resolvedDisc}";
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(options.PreloadMediaDir))
        {
            var resolvedPreload = Path.GetFullPath(options.PreloadMediaDir);
            if (!Directory.Exists(resolvedPreload) || !HasMediaFiles(resolvedPreload))
            {
                missingError = $"Preload directory missing or contains no SLUS-01115 disc media: {resolvedPreload}";
                return false;
            }
        }

        var modulePath = ResolveModuleManifestPath(options.ModulePath, baseDir);
        if (modulePath is null)
        {
            missingError = options.ModulePath is not null
                ? $"Module manifest not found (--module): {Path.GetFullPath(options.ModulePath)}"
                : "Unable to locate module.recomp.json next to launcher or workspace.";
            return false;
        }

        var loadResult = RecompPackageReader.Load(modulePath);
        var manifest = loadResult.Manifest;
        var discPath = string.IsNullOrWhiteSpace(options.DiscPath) ? null : Path.GetFullPath(options.DiscPath);
        var preloadDir = string.IsNullOrWhiteSpace(options.PreloadMediaDir) ? null : Path.GetFullPath(options.PreloadMediaDir);

        if (discPath is null && preloadDir is null)
        {
            if (loadResult.PreloadMedia.DiscoveredMediaFiles.Count > 0)
            {
                preloadDir = loadResult.PreloadMedia.PreloadDirectory;
                discPath = loadResult.PreloadMedia.PrimaryMediaPath ?? loadResult.PreloadMedia.DiscoveredMediaFiles[0];
            }
            else
            {
                var candidates = new[]
                {
                    Path.Combine(sandbox.DataDirectory, "rom"),
                    Path.Combine(baseDir, "data", "rom"),
                    RecompPackageReader.ResolveModuleRootDirectory(modulePath)
                };

                foreach (var dir in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var found = RecompPackageReader.DiscoverPreloadMedia(dir, manifest);
                    if (found.DiscoveredMediaFiles.Count > 0)
                    {
                        preloadDir = found.PreloadDirectory;
                        discPath = found.PrimaryMediaPath ?? found.DiscoveredMediaFiles[0];
                        break;
                    }
                }
            }
        }

        if (options.Verify && discPath is null && preloadDir is null)
        {
            missingError = "Verification failed: no user-supplied SLUS-01115 media found in --disc or data\\rom\\.";
            return false;
        }

        result = new MediaResolutionResult(modulePath, manifest, discPath, preloadDir);
        return true;
    }

    internal static void EnsureDataRomSkeleton(string dataDir, Action<string> log)
    {
        var romDir = Path.Combine(dataDir, "rom");
        try
        {
            Directory.CreateDirectory(romDir);
            var keepPath = Path.Combine(romDir, ".keep");
            if (!File.Exists(keepPath))
            {
                File.WriteAllText(keepPath, string.Empty);
            }
        }
        catch (Exception ex)
        {
            log($"[WARN] Could not prepare preload directory '{romDir}': {ex.Message}");
        }
    }

    private static string? ResolveModuleManifestPath(string? explicitPath, string baseDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var full = Path.GetFullPath(explicitPath);
            if (Directory.Exists(full))
            {
                full = Path.Combine(full, "module.recomp.json");
            }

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
        {
            return hit;
        }

        for (var dir = new DirectoryInfo(Path.GetFullPath(baseDir)); dir is not null; dir = dir.Parent)
        {
            var devManifest = Path.Combine(dir.FullName, "Dev", "module.recomp.json");
            if (File.Exists(devManifest))
            {
                return devManifest;
            }

            var localManifest = Path.Combine(dir.FullName, "module.recomp.json");
            if (File.Exists(localManifest))
            {
                return localManifest;
            }
        }

        return null;
    }

    private static bool HasMediaFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
            .Any(file =>
                MediaExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) ||
                Path.GetFileName(file).Equals("SLUS_011.15", StringComparison.OrdinalIgnoreCase));
}
