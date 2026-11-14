// @module: HMBackToNatureRecomp.Launcher.LauncherContainmentGuard
// @purpose: Enforces fail-closed Sandbox containment and post-merge migrator bridges.
// @depends-on: Foundation.Core, reEngine.Core
// @exports: SandboxContainmentException, LauncherContainmentGuard

using System.Reflection;
using Foundation.Core;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Launcher;

internal sealed class SandboxContainmentException : Exception
{
    public SandboxContainmentException(string message, Exception? inner = null)
        : base(message, inner) { }
}

internal static class LauncherContainmentGuard
{
    internal static bool IsContainedMode(SandboxEnvironment sandbox, LauncherCliOptions options, string baseDir) =>
        sandbox.TestMode || sandbox.VisibleTest || options.TestMode || options.VisibleTest ||
        FindAncestorDirectory(baseDir, "Sandbox") is not null;

    internal static void EnforceSandboxContainment(SandboxEnvironment sandbox, LauncherCliOptions options, string baseDir)
    {
        if (!IsContainedMode(sandbox, options, baseDir))
        {
            return;
        }

        var sandboxAncestor = FindAncestorDirectory(baseDir, "Sandbox");
        var primaryRoot = sandboxAncestor ?? baseDir;
        var secondarySandbox = sandboxAncestor is null ? FindSecondarySandbox(baseDir, options.DataDir) : null;

        AssertContained(sandbox.DataDirectory, primaryRoot, secondarySandbox, "sandbox.DataDirectory");
        AssertContained(sandbox.ConfigFilePath, primaryRoot, secondarySandbox, "sandbox.ConfigFilePath");
        AssertContained(sandbox.LogDirectory, primaryRoot, secondarySandbox, "sandbox.LogDirectory");

        CheckCliPath(options.DataDir, primaryRoot, secondarySandbox, "--data-dir");
        CheckCliPath(options.ConfigPath, primaryRoot, secondarySandbox, "--config");
        CheckCliPath(options.LogDir, primaryRoot, secondarySandbox, "--log-dir");
        CheckCliPath(options.DiscPath, primaryRoot, secondarySandbox, "--disc");
        CheckCliPath(options.PreloadMediaDir, primaryRoot, secondarySandbox, "--preload-media");
        CheckCliPath(options.ModulePath, primaryRoot, secondarySandbox, "--module");
        CheckCliPath(options.InputScriptPath, primaryRoot, secondarySandbox, "--input-script");

        if (!string.IsNullOrWhiteSpace(options.EngineDir))
        {
            ValidateContainedEngineDir(options.EngineDir, primaryRoot, secondarySandbox);
        }
    }

    internal static void TryInvokeMergedMigrators(string dataDir, string? mediaPath, Action<string> log)
    {
        TryInvokeStaticMigrator("HMBackToNatureRecomp.Module.Settings.SettingsMigrator", dataDir, log);
        TryInvokeStaticMigrator("HMBackToNatureRecomp.Module.Manifests.DiscManifestMigrator", mediaPath ?? dataDir, log);
    }

    internal static string? FindAncestorDirectory(string startDir, string targetName)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            if (dir.Name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
            {
                return dir.FullName;
            }
        }

        return null;
    }

    private static void CheckCliPath(string? raw, string primaryRoot, string? secondaryRoot, string flag)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            AssertContained(raw, primaryRoot, secondaryRoot, flag);
        }
    }

    private static void ValidateContainedEngineDir(string rawEngineDir, string primaryRoot, string? secondaryRoot)
    {
        var full = Path.GetFullPath(rawEngineDir);
        if (IsContained(full, primaryRoot) || (secondaryRoot is not null && IsContained(full, secondaryRoot)))
        {
            return;
        }

        var isRelativeTraversal = rawEngineDir.Contains("..", StringComparison.Ordinal);
        var defaultRouterEngines = Path.Combine(
            ReEngineBootstrapHelper.ResolveDefaultReEngineInstallDir(null, null, false), "engines");
        if (!isRelativeTraversal && IsContained(full, defaultRouterEngines) && Directory.Exists(full))
        {
            return;
        }

        throw new SandboxContainmentException($"Sandbox containment blocked --engine-dir outside Sandbox: {full}");
    }

    private static void AssertContained(string rawPath, string primaryRoot, string? secondaryRoot, string label)
    {
        var full = Path.GetFullPath(rawPath);
        if (IsForbiddenHostProgramsPath(full) ||
            (!IsContained(full, primaryRoot) && (secondaryRoot is null || !IsContained(full, secondaryRoot))))
        {
            throw new SandboxContainmentException($"Sandbox containment blocked {label} path escaping Sandbox: {full}");
        }
    }

    private static bool IsContained(string candidate, string root)
    {
        try
        {
            SandboxEnvironment.AssertPathContained(candidate, root);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsForbiddenHostProgramsPath(string fullPath) =>
        fullPath.Contains($"{Path.DirectorySeparatorChar}Programs{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
        !fullPath.Contains($"{Path.DirectorySeparatorChar}Sandbox{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

    private static string? FindSecondarySandbox(string startDir, string? cliDataDir)
    {
        if (!string.IsNullOrWhiteSpace(cliDataDir) && !cliDataDir.Contains("..", StringComparison.Ordinal))
        {
            var tempRoot = Path.GetFullPath(Path.GetTempPath());
            var dataSandbox = FindAncestorDirectory(Path.GetFullPath(cliDataDir), "Sandbox");
            if (dataSandbox is not null && IsContained(dataSandbox, tempRoot)) return dataSandbox;
        }

        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            var probe = Path.Combine(dir.FullName, "Sandbox");
            if (Directory.Exists(probe) || File.Exists(Path.Combine(dir.FullName, "active.state")) || Directory.Exists(Path.Combine(dir.FullName, ".git")))
                return probe;
        }

        return null;
    }

    private static void TryInvokeStaticMigrator(string fullTypeName, string targetPath, Action<string> log)
    {
        var type = typeof(LauncherContainmentGuard).Assembly.GetType(fullTypeName, throwOnError: false);
        var method = type?.GetMethod("MigrateIfNeeded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                  ?? type?.GetMethod("MigrateAllIfNeeded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (method is null)
        {
            return;
        }

        try
        {
            var parameters = method.GetParameters();
            object?[] invokeArgs = parameters.Length switch
            {
                0 => [],
                1 => [targetPath],
                _ => [targetPath, null]
            };
            method.Invoke(null, invokeArgs);
        }
        catch (Exception ex)
        {
            log($"[WARN] Migrator {fullTypeName} skipped: {ex.InnerException?.Message ?? ex.Message}");
        }
    }
}
