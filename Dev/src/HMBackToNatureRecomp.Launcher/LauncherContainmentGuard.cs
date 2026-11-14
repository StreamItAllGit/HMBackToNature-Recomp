// @module: HMBackToNatureRecomp.Launcher.LauncherContainmentGuard
// @purpose: Enforces fail-closed Sandbox containment and post-merge migrator bridges.
// @depends-on: Foundation.Core
// @exports: SandboxContainmentException, LauncherContainmentGuard

using System.Reflection;
using Foundation.Core;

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
        CheckCliPath(options.FixturePath, primaryRoot, secondarySandbox, "--fixture");
        CheckCliPath(options.DumpScreenshotPath, primaryRoot, secondarySandbox, "--dump-screenshot");
        CheckCliPath(options.EngineDir, primaryRoot, secondarySandbox, "--engine-dir");
        CheckCliPath(options.EnginesRootDir, primaryRoot, secondarySandbox, "--engines-root");
        CheckCliPath(options.ReEngineDir, primaryRoot, secondarySandbox, "--reengine-dir");
    }

    internal static void TryInvokeMergedMigrators(string dataDir, string configFilePath, Action<string> log)
    {
        Action<string> info = msg => log($"[INFO] {msg}");
        Action<string> warn = msg => log($"[WARN] {msg}");

        TryInvokeMigrator(
            "HMBackToNatureRecomp.Module.Settings.SettingsMigrator",
            ["MigrateAllIfNeeded", "MigrateIfNeeded"],
            [dataDir, configFilePath, info, warn],
            log);

        TryInvokeMigrator(
            "HMBackToNatureRecomp.Module.Manifests.DiscManifestMigrator",
            ["MigrateIfNeeded"],
            [dataDir, info, warn],
            log);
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
            if (dataSandbox is not null && IsContained(dataSandbox, tempRoot))
            {
                return dataSandbox;
            }
        }

        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            var probe = Path.Combine(dir.FullName, "Sandbox");
            if (Directory.Exists(probe) ||
                File.Exists(Path.Combine(dir.FullName, "active.state")) ||
                Directory.Exists(Path.Combine(dir.FullName, ".git")))
            {
                return probe;
            }
        }

        return null;
    }

    private static void TryInvokeMigrator(string fullTypeName, string[] methodNames, object?[] args, Action<string> log)
    {
        var type = typeof(LauncherContainmentGuard).Assembly.GetType(fullTypeName, throwOnError: false);
        if (type is null)
        {
            return;
        }

        MethodInfo? method = methodNames
            .Select(name => type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .FirstOrDefault(m => m is not null && m.GetParameters().Length == args.Length);

        if (method is null)
        {
            return;
        }

        try
        {
            method.Invoke(null, args);
        }
        catch (Exception ex)
        {
            log($"[WARN] Migrator {fullTypeName} skipped: {ex.InnerException?.Message ?? ex.Message}");
        }
    }
}
