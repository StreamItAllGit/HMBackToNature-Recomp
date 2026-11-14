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
    string? PreloadDir,
    string? PreloadMediaFile = null);

internal static class LauncherMediaResolver
{
    internal static bool TryResolveModuleAndMedia(
        LauncherCliOptions options,
        SandboxEnvironment sandbox,
        string baseDir,
        out MediaResolutionResult? result,
        out string? missingError)
    {
        result = null;
        missingError = null;
        string? resolvedPreloadFile = null;
        string? preloadDir = null;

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
            if (File.Exists(resolvedPreload))
            {
                resolvedPreloadFile = resolvedPreload;
                preloadDir = Path.GetDirectoryName(resolvedPreload);
            }
            else if (Directory.Exists(resolvedPreload))
            {
                resolvedPreloadFile = LauncherPreloadDiscovery.ResolvePrimaryMediaFile(resolvedPreload);
                if (resolvedPreloadFile is null)
                {
                    missingError = $"Preload directory contains no SLUS-01115 disc media: {resolvedPreload}";
                    return false;
                }
                preloadDir = resolvedPreload;
            }
            else
            {
                missingError = $"Preload path does not exist: {resolvedPreload}";
                return false;
            }
        }

        var modulePath = LauncherPreloadDiscovery.ResolveModuleManifestPath(options.ModulePath, baseDir);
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

        if (discPath is null && resolvedPreloadFile is null)
        {
            if (loadResult.PreloadMedia.DiscoveredMediaFiles.Count > 0)
            {
                preloadDir = loadResult.PreloadMedia.PreloadDirectory;
                resolvedPreloadFile = loadResult.PreloadMedia.PrimaryMediaPath ?? loadResult.PreloadMedia.DiscoveredMediaFiles[0];
            }
            else
            {
                LauncherPreloadDiscovery.TryDiscoverPreloadFromRoots(
                    sandbox, baseDir, modulePath, manifest, ref preloadDir, ref resolvedPreloadFile);
            }
        }

        var hasIngestedManifest = File.Exists(Path.Combine(sandbox.DataDirectory, "gamedata", "disc_manifest.json"));
        if (options.Verify && discPath is null && resolvedPreloadFile is null && !hasIngestedManifest)
        {
            missingError = "Verification failed: no user-supplied SLUS-01115 media found in --disc or data\\rom\\.";
            return false;
        }

        result = new MediaResolutionResult(modulePath, manifest, discPath, preloadDir, resolvedPreloadFile);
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
                File.WriteAllText(keepPath, string.Empty);
        }
        catch (Exception ex)
        {
            log($"[WARN] Could not prepare preload directory '{romDir}': {ex.Message}");
        }
    }
}
