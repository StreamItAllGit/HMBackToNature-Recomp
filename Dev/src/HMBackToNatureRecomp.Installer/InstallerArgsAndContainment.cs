// @module: HMBackToNatureRecomp.Installer.InstallerArgsAndContainment
// @purpose: Fail-closed CLI arg extraction, --dir/--flag=value normalization, umbrella subpath routing, and Stage 1/Stage 2 sandbox containment checks.
// @depends-on: System.Globalization, System.Reflection, Foundation.Core, Foundation.Installer, reEngine.Core.Bootstrap
// @exports: HostCliOptions, InstallerArgsAndContainment

using System.Globalization;
using System.Reflection;
using Foundation.Core;
using Foundation.Installer;
using reEngine.Core.Bootstrap;

namespace HMBackToNatureRecomp.Installer;

internal sealed record HostCliOptions(
    string ProfileId, bool HasExplicitProfile, string? SuiteDir, string? ReEngineDir, string? EngineDir,
    bool MigrateLegacy, bool ConfirmLegacyCleanup, bool SkipBootstrap, bool Silent,
    bool DryRun, bool VerifyOnly, bool Uninstall, bool ShowHelp, bool ShowVersion,
    string? InstallDir, string? DataDir, string? ConfigPath, string? LogDir,
    int? AutomationPort, string? AutomationToken, string[] ForwardedArgs);

internal static class InstallerArgsAndContainment
{
    internal const string AppId = "meadowvalley-backtoearth-slateone-04";
    internal const string ProductName = "MeadowValley-BackToEarth-SlateOne-04";
    internal const string DisplayName = "MeadowValley BackToEarth (SlateOne) 04 Recomp";
    internal const string UmbrellaSubpath = @"StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04";
    internal const string ProductVersion = "0.6.0-alpha.1";

    private static readonly HashSet<string> ValueFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "--install-dir", "--dir", "--target-dir", "--data-dir", "--config", "--log-dir",
        "--payload", "--profile", "--reengine-dir", "--suite-dir", "--engine-dir",
        "--automation-port", "--automation-token"
    };

    private static readonly HashSet<string> BoolFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "--uninstall", "--purge-data", "--verify", "--no-shortcuts", "--create-shortcuts", "--autostart", "--no-auto-start",
        "--launch", "--launch-after", "--no-launch", "--no-restart", "--silent", "--quiet", "--dry-run",
        "--migrate-legacy", "--confirm-legacy-cleanup", "--skip-bootstrap",
        "--version", "-v", "--help", "-h", "/?", "help"
    };

    internal static string[] SanitizeArgs(string[]? args)
    {
        if (args is null || args.Length == 0) return Array.Empty<string>();
        var list = new List<string>(args.Length);
        foreach (string raw in args)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string t = raw.Trim();
            int eq = t.IndexOf('=');
            if (eq > 0 && t.StartsWith("--", StringComparison.Ordinal))
            {
                string key = t[..eq].Trim();
                string val = t[(eq + 1)..].Trim().Trim('"');
                if (string.Equals(key, "--autostart", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "--no-auto-start", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(string.Equals(key, "--dir", StringComparison.OrdinalIgnoreCase) ? "--install-dir" : key);
                list.Add(val);
                continue;
            }
            if (string.Equals(t, "--autostart", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "--no-auto-start", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(string.Equals(t, "--dir", StringComparison.OrdinalIgnoreCase) ? "--install-dir" : t);
        }
        return list.ToArray();
    }

    internal static string[] StripTrampolineArgs(string[]? args, out int? waitPid)
    {
        waitPid = null;
        if (args is null || args.Length == 0) return Array.Empty<string>();
        var list = new List<string>(args.Length);
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i].Trim(), "--trampoline-wait-pid", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[++i], out int pid) && pid > 0) waitPid = pid;
                continue;
            }
            list.Add(args[i]);
        }
        return list.ToArray();
    }

    internal static bool HasCliFlag(IReadOnlyList<string> args, string flag) =>
        args.Any(a => string.Equals(a.Trim(), flag, StringComparison.OrdinalIgnoreCase));

    internal static string? ReadCliValue(IReadOnlyList<string> args, string flag)
    {
        for (int i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i].Trim(), flag, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                return string.IsNullOrWhiteSpace(args[i + 1]) ? null : args[i + 1].Trim();
        }
        return null;
    }

    internal static bool HasUnknownOrMalformedFlags(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string t = args[i].Trim();
            if (ValueFlags.Contains(t)) { if (++i >= args.Count || string.IsNullOrWhiteSpace(args[i])) return true; continue; }
            if (!BoolFlags.Contains(t)) return true;
        }
        return false;
    }

    internal static HostCliOptions ExtractHostArgs(string[]? args)
    {
        string[] clean = SanitizeArgs(args);
        HostCliOptions host = ExtractHostArgsStep(clean);
        return host;
    }

    private static HostCliOptions ExtractHostArgsStep(string[] clean)
    {
        string profileId = ReEnginePackagingConstants.DefaultInstallProfile;
        string? rawSuiteDir = ReadCliValue(clean, "--suite-dir");
        string? rawReEngineDir = ReadCliValue(clean, "--reengine-dir");
        string? engineDir = ReadCliValue(clean, "--engine-dir");
        string? rawInstallDir = ReadCliValue(clean, "--install-dir") ?? ReadCliValue(clean, "--target-dir");
        bool uninstall = HasCliFlag(clean, "--uninstall");
        string? installDir = string.IsNullOrWhiteSpace(rawInstallDir) ? null
            : (uninstall ? Path.GetFullPath(rawInstallDir) : InstallerPathResolver.NormalizeCliInstallDir(rawInstallDir));
        string? reEngineDir = string.IsNullOrWhiteSpace(rawReEngineDir) ? null : InstallerPathResolver.NormalizeReEngineDir(rawReEngineDir);
        string? suiteDir = string.IsNullOrWhiteSpace(rawSuiteDir) ? null : Path.GetFullPath(rawSuiteDir);
        string? rawProfile = ReadCliValue(clean, "--profile");
        bool hasExplicitProfile = rawProfile is not null;
        if (rawProfile is not null) profileId = InstallerLegacyMigrationHelper.NormalizeProfileId(rawProfile);

        int? automationPort = ParseAutomationPort(ReadCliValue(clean, "--automation-port"));
        string? automationToken = ReadCliValue(clean, "--automation-token");
        if (HasCliFlag(clean, "--automation-token") && string.IsNullOrWhiteSpace(automationToken))
            throw new ArgumentException("--automation-token requires a non-empty value.");

        var forwarded = new List<string>(clean.Length + 2);
        for (int i = 0; i < clean.Length; i++)
        {
            string lower = clean[i].Trim().ToLowerInvariant();
            if (lower is "--engine-dir" or "--automation-port" or "--automation-token") { i++; continue; }
            if (lower is "--confirm-legacy-cleanup" or "--skip-bootstrap" or "--create-shortcuts" or "--launch-after") continue;
            if (lower is "--install-dir" or "--target-dir" && i + 1 < clean.Length)
            {
                i++; forwarded.Add("--install-dir"); forwarded.Add(installDir ?? clean[i]);
                continue;
            }
            if (lower == "--reengine-dir" && i + 1 < clean.Length)
            {
                i++; forwarded.Add("--reengine-dir"); forwarded.Add(reEngineDir ?? clean[i]);
                continue;
            }
            if (lower == "--profile" && i + 1 < clean.Length)
            {
                forwarded.Add("--profile");
                forwarded.Add(InstallerLegacyMigrationHelper.NormalizeProfileId(clean[++i]));
                continue;
            }
            forwarded.Add(clean[i]);
        }

        if (!uninstall && string.IsNullOrWhiteSpace(installDir))
        {
            string? derived = TryDeriveSuiteGameDir(suiteDir, reEngineDir);
            if (!string.IsNullOrWhiteSpace(derived)) { installDir = derived; forwarded.Add("--install-dir"); forwarded.Add(derived); }
        }

        return new HostCliOptions(
            profileId, hasExplicitProfile, suiteDir, reEngineDir, engineDir, HasCliFlag(clean, "--migrate-legacy"),
            HasCliFlag(clean, "--confirm-legacy-cleanup"), HasCliFlag(clean, "--skip-bootstrap"),
            HasCliFlag(clean, "--silent") || HasCliFlag(clean, "--quiet"),
            HasCliFlag(clean, "--dry-run"), HasCliFlag(clean, "--verify"), uninstall,
            HasCliFlag(clean, "--help") || HasCliFlag(clean, "-h") || HasCliFlag(clean, "/?") || HasCliFlag(clean, "help"),
            HasCliFlag(clean, "--version") || HasCliFlag(clean, "-v"), installDir,
            ReadCliValue(clean, "--data-dir"), ReadCliValue(clean, "--config"), ReadCliValue(clean, "--log-dir"),
            automationPort, automationToken, forwarded.ToArray());
    }

    internal static string? TryDeriveSuiteGameDir(string? suiteDir, string? reEngineDir)
    {
        if (!string.IsNullOrWhiteSpace(reEngineDir))
            return Path.Combine(InstallerPathResolver.NormalizeReEngineDir(reEngineDir), "games", ProductName);
        if (string.IsNullOrWhiteSpace(suiteDir)) return null;
        string fullSuite = Path.GetFullPath(suiteDir.Trim());
        string reRoot = string.Equals(Path.GetFileName(fullSuite), ReEnginePackagingConstants.SuiteName, StringComparison.OrdinalIgnoreCase)
            ? fullSuite : InstallerPathResolver.NormalizeReEngineDir(fullSuite);
        return Path.Combine(reRoot, "games", ProductName);
    }

    internal static string ValidateContainmentSync(
        InstallerAppDescriptor descriptor, IReadOnlyList<string> cleanArgs, Assembly payloadAssembly, string? inferredInstallDir = null)
    {
        HostCliOptions host = ExtractHostArgs(cleanArgs.ToArray());
        InstallerCliOptions cli = InstallerEngine.ParseCliArgs(host.ForwardedArgs, descriptor);
        var ctx = new InstallerRuntimeContext(cli.DataDir, cli.ConfigPath, cli.LogDir, cli.DryRun, descriptor.EnvPrefix);
        ValidateContainmentSync(ctx, host);
        _ = new InstallerEngine(descriptor, ctx, payloadAssembly);
        return ResolveEffectiveInstallDir(host, ctx, descriptor, cli.InstallDir ?? inferredInstallDir);
    }

    internal static void ValidateContainmentSync(InstallerRuntimeContext ctx, HostCliOptions host)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        ArgumentNullException.ThrowIfNull(host);

        if (ctx.IsSandboxActive)
        {
            SandboxEnvironmentSeam.ValidateResolution(ctx.Sandbox);
            foreach (string? candidate in new[] { ctx.DataDirectory, ctx.ConfigFilePath, ctx.LogDirectory, host.InstallDir, host.ReEngineDir, host.SuiteDir, host.EngineDir, host.ConfigPath, host.LogDir })
                if (!string.IsNullOrWhiteSpace(candidate)) _ = SandboxEnvironmentSeam.AssertSandboxPathIfActive(Path.GetFullPath(candidate), ctx.Sandbox);
        }

        if (!ctx.IsIsolatedTestProcess) return;
        string boundary = ResolveIsolatedBoundary(ctx.DataDirectory
            ?? throw new InvalidOperationException("Fail-Closed Containment Violation: APP_ISOLATED_TEST=1 requires explicit --data-dir."));
        foreach (string? candidate in new[] { host.InstallDir, host.ReEngineDir, host.SuiteDir, host.EngineDir, host.ConfigPath, host.LogDir })
            if (!string.IsNullOrWhiteSpace(candidate)) _ = AppEnvironment.AssertPathContained(Path.GetFullPath(candidate), boundary);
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

    internal static string ResolveEffectiveInstallDir(HostCliOptions host, InstallerRuntimeContext ctx, InstallerAppDescriptor desc, string? explicitCliInstall = null) =>
        InstallerPathResolver.ResolveInitialPaths(host, ctx, desc, explicitCliInstall).GameInstallDir;

    internal static string[] BuildEffectiveCliArgs(HostCliOptions host, string effectiveInstallDir, string? secondaryDir, string selectedProfile, bool runInstall)
    {
        var list = new List<string>(host.ForwardedArgs);
        if (runInstall)
        {
            if (!HasCliFlag(list, "--install-dir") && !HasCliFlag(list, "--target-dir")) { list.Add("--install-dir"); list.Add(effectiveInstallDir); }
            if (!string.IsNullOrWhiteSpace(secondaryDir) && !HasCliFlag(list, "--reengine-dir") && !HasCliFlag(list, "--suite-dir"))
            { list.Add("--reengine-dir"); list.Add(secondaryDir); }
            if (!host.HasExplicitProfile && !HasCliFlag(list, "--profile")) { list.Add("--profile"); list.Add(selectedProfile); }
        }
        return list.ToArray();
    }

    internal static string ResolveEffectiveDataDir(HostCliOptions host, InstallerRuntimeContext ctx, string installDir) =>
        !string.IsNullOrWhiteSpace(ctx.DataDirectory) ? Path.GetFullPath(ctx.DataDirectory)
        : !string.IsNullOrWhiteSpace(host.DataDir) ? Path.GetFullPath(host.DataDir)
        : Path.Combine(Path.GetFullPath(installDir), "data");

    private static int? ParseAutomationPort(string? rawPort)
    {
        if (rawPort is null) return null;
        if (!int.TryParse(rawPort.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port is < 0 or > 65535)
            throw new ArgumentException($"--automation-port expects an integer in 0..65535, got '{rawPort}'.");
        return port;
    }
}
