// @module: HMBackToNatureRecomp.Installer.InstallerArgsAndContainment
// @purpose: Normalizes installer CLI flags (--dir, --flag=val), validates syntax, and enforces Sandbox containment.
// @depends-on: Foundation.Core
// @exports: ParsedInstallerCli, InstallerArgsAndContainment

using Foundation.Core;

namespace HMBackToNatureRecomp.Installer;

internal sealed record ParsedInstallerCli(
    string[] NormalizedArgs,
    string? InstallDir,
    string? DataDir,
    string? LogDir,
    string? ConfigPath,
    string? ReEngineDir,
    string? ScreenshotOut,
    bool Silent,
    bool Verify,
    bool TestMode,
    bool VisibleTest,
    bool Headless,
    bool DryRun,
    bool Uninstall,
    bool PurgeData,
    bool SkipBootstrap,
    bool DumpUiPreview,
    bool ShowHelp,
    bool ShowVersion);

internal static class InstallerArgsAndContainment
{
    private static readonly HashSet<string> PassThroughBoolFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "--no-shortcuts", "--create-shortcuts", "--no-launch", "--launch-after", "--no-auto-start"
    };

    internal static bool TryParseAndNormalize(string[] rawArgs, out ParsedInstallerCli cli, out string? parseError)
    {
        parseError = null;
        var normalized = new List<string>(rawArgs.Length * 2);
        string? installDir = null, dataDir = null, logDir = null, configPath = null, reEngineDir = null, screenshotOut = null;
        bool silent = false, verify = false, testMode = false, visibleTest = false, headless = false, dryRun = false;
        bool uninstall = false, purgeData = false, skipBootstrap = false, dumpUiPreview = false, showHelp = false, showVersion = false;

        var tokens = SplitEqualsTokens(rawArgs);
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            var lower = token.ToLowerInvariant();
            switch (lower)
            {
                case "--dir":
                case "--install-dir":
                    if (!TryReadNext(tokens, ref i, lower, out installDir, out parseError)) { cli = null!; return false; }
                    normalized.Add("--install-dir"); normalized.Add(installDir); break;
                case "--data-dir":
                    if (!TryReadNext(tokens, ref i, lower, out dataDir, out parseError)) { cli = null!; return false; }
                    normalized.Add("--data-dir"); normalized.Add(dataDir); break;
                case "--log-dir":
                    if (!TryReadNext(tokens, ref i, lower, out logDir, out parseError)) { cli = null!; return false; }
                    normalized.Add("--log-dir"); normalized.Add(logDir); break;
                case "--config":
                    if (!TryReadNext(tokens, ref i, lower, out configPath, out parseError)) { cli = null!; return false; }
                    normalized.Add("--config"); normalized.Add(configPath); break;
                case "--reengine-dir":
                    if (!TryReadNext(tokens, ref i, lower, out reEngineDir, out parseError)) { cli = null!; return false; }
                    break;
                case "--screenshot-out":
                    if (!TryReadNext(tokens, ref i, lower, out screenshotOut, out parseError)) { cli = null!; return false; }
                    break;
                case "--skip-bootstrap": skipBootstrap = true; break;
                case "--dump-ui-preview": dumpUiPreview = true; break;
                case "--silent": silent = true; normalized.Add("--silent"); break;
                case "--verify": verify = true; normalized.Add("--verify"); break;
                case "--test-mode": testMode = true; normalized.Add("--test-mode"); break;
                case "--visible-test": visibleTest = true; normalized.Add("--visible-test"); break;
                case "--headless": headless = true; normalized.Add("--headless"); break;
                case "--dry-run": dryRun = true; normalized.Add("--dry-run"); break;
                case "--uninstall": uninstall = true; normalized.Add("--uninstall"); break;
                case "--purge-data": purgeData = true; normalized.Add("--purge-data"); break;
                case "-h":
                case "--help": showHelp = true; normalized.Add("--help"); break;
                case "-v":
                case "--version": showVersion = true; normalized.Add("--version"); break;
                default:
                    if (PassThroughBoolFlags.Contains(lower)) { normalized.Add(lower); break; }
                    if (token.StartsWith('-'))
                    {
                        parseError = $"Unknown installer flag: '{token}'. Pass --help for usage.";
                        cli = null!;
                        return false;
                    }
                    normalized.Add(token);
                    break;
            }
        }

        cli = new ParsedInstallerCli(
            normalized.ToArray(), installDir, dataDir, logDir, configPath, reEngineDir, screenshotOut,
            silent, verify, testMode, visibleTest, headless, dryRun, uninstall, purgeData,
            skipBootstrap, dumpUiPreview, showHelp, showVersion);
        return true;
    }

    internal static bool TryValidateContainment(ParsedInstallerCli cli, string baseDir, out string? error)
    {
        error = null;
        var sandboxAncestor = FindAncestorNamed(baseDir, "Sandbox");
        var isContained = cli.TestMode || cli.VisibleTest || sandboxAncestor is not null;
        if (!isContained)
        {
            return true;
        }

        var primaryRoot = sandboxAncestor ?? baseDir;
        var secondarySandbox = sandboxAncestor is null ? FindSiblingSandbox(baseDir, cli.DataDir ?? cli.InstallDir) : null;
        var checks = new[]
        {
            ("--dir/--install-dir", cli.InstallDir),
            ("--data-dir", cli.DataDir),
            ("--log-dir", cli.LogDir),
            ("--config", cli.ConfigPath),
            ("--reengine-dir", cli.ReEngineDir),
            ("--screenshot-out", cli.ScreenshotOut)
        };

        foreach (var (flag, raw) in checks)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var full = Path.GetFullPath(raw);
            var blocksPrograms = full.Contains($"{Path.DirectorySeparatorChar}Programs{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                                 !full.Contains($"{Path.DirectorySeparatorChar}Sandbox{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
            if (blocksPrograms || (!IsWithin(full, primaryRoot) && (secondarySandbox is null || !IsWithin(full, secondarySandbox))))
            {
                error = $"Sandbox containment blocked installer {flag} outside Sandbox: {full}";
                return false;
            }
        }

        return true;
    }

    private static List<string> SplitEqualsTokens(string[] args)
    {
        var list = new List<string>(args.Length * 2);
        foreach (var arg in args)
        {
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                var idx = arg.IndexOf('=');
                if (idx > 2) { list.Add(arg[..idx]); list.Add(arg[(idx + 1)..]); continue; }
            }
            list.Add(arg);
        }
        return list;
    }

    private static bool TryReadNext(IReadOnlyList<string> tokens, ref int index, string flag, out string value, out string? error)
    {
        if (index + 1 < tokens.Count && !tokens[index + 1].StartsWith("--", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(tokens[index + 1]))
        {
            value = tokens[++index];
            error = null;
            return true;
        }
        value = string.Empty;
        error = $"Missing value for '{flag}'.";
        return false;
    }

    private static bool IsWithin(string candidate, string root)
    {
        try { SandboxEnvironment.AssertPathContained(candidate, root); return true; }
        catch { return false; }
    }

    internal static string? FindAncestorNamed(string startDir, string name)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            if (dir.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return dir.FullName;
        }
        return null;
    }

    private static string? FindSiblingSandbox(string startDir, string? cliPath)
    {
        if (!string.IsNullOrWhiteSpace(cliPath) && !cliPath.Contains("..", StringComparison.Ordinal))
        {
            var tempRoot = Path.GetFullPath(Path.GetTempPath());
            var tempSandbox = FindAncestorNamed(Path.GetFullPath(cliPath), "Sandbox");
            if (tempSandbox is not null && IsWithin(tempSandbox, tempRoot)) return tempSandbox;
        }

        for (var dir = new DirectoryInfo(Path.GetFullPath(startDir)); dir is not null; dir = dir.Parent)
        {
            var probe = Path.Combine(dir.FullName, "Sandbox");
            if (Directory.Exists(probe) || File.Exists(Path.Combine(dir.FullName, "active.state")) || Directory.Exists(Path.Combine(dir.FullName, ".git")))
                return probe;
        }
        return null;
    }
}
