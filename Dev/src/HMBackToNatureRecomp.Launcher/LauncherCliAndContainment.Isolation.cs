// @module: HMBackToNatureRecomp.Launcher.LauncherCliAndContainment.Isolation
// @purpose: Stage 1/Stage 2 sandbox and APP_ISOLATED_TEST=1 containment enforcement and boundary resolution for LauncherCliAndContainment.
// @depends-on: Foundation.Core
// @exports: LauncherCliAndContainment

using Foundation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static partial class LauncherCliAndContainment
{
    internal static bool IsIsolatedTestEnabled() =>
        Environment.GetEnvironmentVariable("APP_ISOLATED_TEST")?.Trim().ToLowerInvariant() is "1" or "true" or "yes" or "on";

    internal static void EnforceIsolatedContainment(LauncherCliOptions options, AppEnvironment env)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(env);
        string?[] paths =
        [
            env.DataDirectory, env.ConfigFilePath, env.LogDirectory, options.SaveDir, options.ModulePath, options.DiscPath,
            options.PreloadMediaPath, options.EngineDir, options.EnginesRootDir, options.ReEngineDir, options.SuiteDir,
            options.DumpScreenshotPath, options.DumpAudioPath, options.FixturePath, options.ProfileJsonPath
        ];
        if (env.Sandbox.IsSandboxActive && !IsIsolatedTestEnabled())
        {
            SandboxEnvironmentSeam.ValidateResolution(env.Sandbox);
            foreach (string? p in paths)
            {
                if (!string.IsNullOrWhiteSpace(p))
                    _ = SandboxEnvironmentSeam.AssertSandboxPathIfActive(Path.GetFullPath(p), env.Sandbox);
            }
        }
        if (!IsIsolatedTestEnabled()) return;
        if (string.IsNullOrWhiteSpace(options.DataDir))
            throw new InvalidOperationException("Fail-Closed Containment Violation: APP_ISOLATED_TEST=1 requires explicit --data-dir.");
        string boundary = ResolveIsolatedBoundary(env.DataDirectory);
        foreach (string? p in paths)
        {
            if (!string.IsNullOrWhiteSpace(p))
                _ = AppEnvironment.AssertPathContained(Path.GetFullPath(p), boundary);
        }
    }

    internal static string ResolveIsolatedBoundary(string dataDir)
    {
        string full = Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? parent = Path.GetDirectoryName(full);
        if (string.IsNullOrWhiteSpace(parent) || !string.Equals(Path.GetFileName(full), "data", StringComparison.OrdinalIgnoreCase))
            return full;
        string? gamesParent = Directory.GetParent(parent)?.FullName;
        if (!string.IsNullOrWhiteSpace(gamesParent) && string.Equals(Path.GetFileName(gamesParent), "games", StringComparison.OrdinalIgnoreCase))
        {
            string? suite = Path.GetDirectoryName(gamesParent);
            string? suiteRoot = string.IsNullOrWhiteSpace(suite) ? null : Path.GetPathRoot(suite)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.IsNullOrWhiteSpace(suite) && !string.Equals(suiteRoot, suite.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                return suite;
        }
        string? root = Path.GetPathRoot(parent)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return !string.Equals(root, parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) ? parent : full;
    }
}
