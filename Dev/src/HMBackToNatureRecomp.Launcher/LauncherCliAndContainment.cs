// @module: HMBackToNatureRecomp.Launcher.LauncherCliAndContainment
// @purpose: Fail-closed launcher CLI parser, execution-tier normalization, and --test-mode path containment checks.
// @depends-on: Foundation.Core, reStation.Contracts
// @exports: LauncherCliOptions, LauncherCliAndContainment

using System.Globalization;
using Foundation.Core;
using reStation.Contracts;

namespace HMBackToNatureRecomp.Launcher;

internal sealed record LauncherCliOptions(
    string[] RawArgs, string[] PlayerForwardedArgs, string? DataDir, string? ConfigPath, string? LogDir,
    string? ModulePath, string? DiscPath, string? PreloadMediaPath, string? EngineDir, string? EnginesRootDir,
    string? ReEngineDir, string? SuiteDir, string? FixturePath, string? InputScriptPath, string? DumpScreenshotPath,
    string? InstallProfile, string? ProfileJsonPath, string? ExecutionTierMode, bool TestMode, bool Headless,
    bool VisibleTest, bool VerifyOnly, bool OpenSettings, bool MigrateLegacy, bool ConfirmLegacyCleanup,
    bool WaitForExit, bool EnableLogs, bool JitBringup, bool ForceZeroRwx, bool ShowHelp, bool ShowVersion,
    bool AutoStartIgnored);

internal static class LauncherCliAndContainment
{
    internal const string ProductVersion = "0.2.0";
    internal const bool AllowAutoStart = false;
    internal const string UmbrellaSubpath = @"StreamItAll\reEngine\games\HMBackToNatureRecomp";

    internal static LauncherCliOptions ParseArgs(IReadOnlyList<string> rawArgs)
    {
        ArgumentNullException.ThrowIfNull(rawArgs);
        List<string> args = ExpandEqualsTokens(rawArgs);
        string? dataDir = null, configPath = null, logDir = null, modulePath = null, discPath = null;
        string? preloadMedia = null, engineDir = null, enginesRootDir = null, reEngineDir = null, suiteDir = null;
        string? fixturePath = null, inputScriptPath = null, dumpPath = null, installProfile = null, profileJson = null, tierMode = null;
        bool test = false, headless = false, visible = false, verify = false, openSettings = false, dumpPreview = false;
        bool migrate = false, confirmCleanup = false, wait = false, logs = false, jitBringup = false, zeroRwx = false;
        bool help = false, version = false, autoStartIgnored = false, hasFrames = false;
        var forwarded = new List<string>(args.Count);

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i].Trim();
            switch (arg.ToLowerInvariant())
            {
                case "--help": case "-h": case "/?": help = true; break;
                case "--version": case "-v": version = true; break;
                case "--autostart": autoStartIgnored = true; break;
                case "--engine-dir": engineDir = RequirePath(args, ref i, arg); break;
                case "--engines-root": enginesRootDir = RequirePath(args, ref i, arg); break;
                case "--reengine-dir": reEngineDir = RequirePath(args, ref i, arg); break;
                case "--suite-dir": suiteDir = RequirePath(args, ref i, arg); break;
                case "--install-reengine": break;
                case "--migrate-legacy": migrate = true; break;
                case "--confirm-legacy-cleanup": confirmCleanup = true; break;
                case "--execution-tier":
                    string rawTier = RequireValue(args, ref i, arg);
                    if (!ReStationExecutionTierModes.TryNormalize(rawTier, out string normTier))
                        throw new ArgumentException($"Unsupported --execution-tier '{rawTier}'.");
                    tierMode = normTier;
                    if (string.Equals(normTier, ReStationExecutionTierModes.JitBringup, StringComparison.OrdinalIgnoreCase)) jitBringup = true;
                    break;
                case "--profile":
                    string profVal = RequireValue(args, ref i, arg);
                    if (profVal.Equals("lightweight", StringComparison.OrdinalIgnoreCase) || profVal.Equals("full", StringComparison.OrdinalIgnoreCase))
                        installProfile = profVal.ToLowerInvariant();
                    else { ValidatePathValue(profVal, arg); profileJson = profVal; forwarded.Add("--profile"); forwarded.Add(profVal); }
                    break;
                case "--data-dir": dataDir = RequirePath(args, ref i, arg); break;
                case "--config": configPath = RequirePath(args, ref i, arg); break;
                case "--log-dir": logDir = RequirePath(args, ref i, arg); break;
                case "--module": modulePath = RequirePath(args, ref i, arg); break;
                case "--disc": discPath = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--preload-media": preloadMedia = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--fixture": fixturePath = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--input-script": inputScriptPath = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--dump-screenshot": dumpPath = AddPathFlag(forwarded, args, ref i, arg); break;
                case "--backend": forwarded.Add(arg); forwarded.Add(ValidateEnum(RequireValue(args, ref i, arg), arg, "opengl", "vulkan", "parallelCpu", "software")); break;
                case "--scale": forwarded.Add(arg); forwarded.Add(ValidateEnum(RequireValue(args, ref i, arg), arg, "1", "2", "4", "8")); break;
                case "--fps-mode": forwarded.Add(arg); forwarded.Add(ValidateEnum(RequireValue(args, ref i, arg), arg, "original", "enhanced", "lockedCap", "unlocked")); break;
                case "--target-fps": forwarded.Add(arg); forwarded.Add(ValidateTargetFps(RequireValue(args, ref i, arg))); break;
                case "--frames": hasFrames = true; forwarded.Add(arg); forwarded.Add(ValidatePositiveInt(RequireValue(args, ref i, arg), arg)); break;
                case "--vsync":
                    forwarded.Add(arg);
                    if (i + 1 < args.Count && args[i + 1].Trim().ToLowerInvariant() is "on" or "off" or "true" or "false" or "0" or "1")
                        forwarded.Add(args[++i].Trim());
                    break;
                case "--no-vsync": case "--show-fps": forwarded.Add(arg); break;
                case "--open-settings": openSettings = true; forwarded.Add(arg); break;
                case "--dump-ui-preview": dumpPreview = true; openSettings = true; break;
                case "--test-mode": test = true; forwarded.Add(arg); break;
                case "--headless": headless = true; forwarded.Add(arg); break;
                case "--visible-test": visible = true; forwarded.Add(arg); break;
                case "--verify": verify = true; forwarded.Add(arg); break;
                case "--enable-logs": logs = true; forwarded.Add(arg); break;
                case "--jit-bringup": jitBringup = true; forwarded.Add(arg); break;
                case "--force-zero-rwx": zeroRwx = true; forwarded.Add(arg); break;
                case "--wait": wait = true; forwarded.Add(arg); break;
                default: throw new ArgumentException($"Unknown option '{arg}'. Pass --help for usage.");
            }
        }

        if (dumpPreview && !forwarded.Contains("--open-settings", StringComparer.OrdinalIgnoreCase)) forwarded.Add("--open-settings");
        if (dumpPreview && !hasFrames) { forwarded.Add("--frames"); forwarded.Add("60"); }
        if (jitBringup && !forwarded.Contains("--jit-bringup", StringComparer.OrdinalIgnoreCase)) forwarded.Add("--jit-bringup");

        return new LauncherCliOptions(
            rawArgs.ToArray(), forwarded.ToArray(), dataDir, configPath, logDir, modulePath, discPath, preloadMedia,
            engineDir, enginesRootDir, reEngineDir, suiteDir, fixturePath, inputScriptPath, dumpPath, installProfile,
            profileJson, tierMode, test, headless, visible, verify, openSettings, migrate, confirmCleanup, wait, logs,
            jitBringup, zeroRwx, help, version, autoStartIgnored);
    }

    internal static void EnforceSandboxContainment(LauncherCliOptions options, SandboxEnvironment sandbox)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sandbox);
        if (!sandbox.TestMode) return;
        if (string.IsNullOrWhiteSpace(options.DataDir))
            throw new InvalidOperationException("Fail-Closed Sandbox Violation: --test-mode requires explicit --data-dir.");

        string boundary = ResolveSandboxBoundary(sandbox.DataDirectory);
        foreach (string? candidate in new[]
        {
            sandbox.DataDirectory, sandbox.ConfigFilePath, sandbox.LogDirectory, options.ModulePath, options.DiscPath,
            options.PreloadMediaPath, options.EngineDir, options.EnginesRootDir, options.ReEngineDir, options.SuiteDir,
            options.FixturePath, options.InputScriptPath, options.DumpScreenshotPath, options.ProfileJsonPath
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate))
                _ = SandboxEnvironment.AssertPathContained(Path.GetFullPath(candidate), boundary);
        }
    }

    internal static string ResolveSandboxBoundary(string dataDir)
    {
        string full = Path.GetFullPath(dataDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (string? cur = full; !string.IsNullOrWhiteSpace(cur); cur = Path.GetDirectoryName(cur))
            if (string.Equals(Path.GetFileName(cur), "Sandbox", StringComparison.OrdinalIgnoreCase)) return cur;
        string? parent = Path.GetDirectoryName(full);
        if (!string.IsNullOrWhiteSpace(parent) && string.Equals(Path.GetFileName(full), "data", StringComparison.OrdinalIgnoreCase))
        {
            string? root = Path.GetPathRoot(parent)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(root, parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                return parent;
        }
        return full;
    }

    private static List<string> ExpandEqualsTokens(IReadOnlyList<string> rawArgs)
    {
        var list = new List<string>(rawArgs.Count);
        foreach (string raw in rawArgs)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string t = raw.Trim();
            int eq = t.IndexOf('=');
            if (eq > 0 && t.StartsWith("--", StringComparison.Ordinal))
            {
                string key = t[..eq].Trim(), val = t[(eq + 1)..].Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(val)) throw new ArgumentException($"Option '{key}' requires a value.");
                list.Add(key); list.Add(val);
            }
            else list.Add(t);
        }
        return list;
    }

    private static string AddPathFlag(List<string> fwd, IReadOnlyList<string> args, ref int i, string flag) { string v = RequirePath(args, ref i, flag); fwd.Add(flag); fwd.Add(v); return v; }
    private static string RequirePath(IReadOnlyList<string> args, ref int i, string flag) { string v = RequireValue(args, ref i, flag); ValidatePathValue(v, flag); return v; }
    private static void ValidatePathValue(string v, string flag) { if (v.StartsWith("--", StringComparison.Ordinal) || v is "-h" or "/?" || v.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new ArgumentException($"Option '{flag}' requires a valid path, got '{v}'."); }
    private static string RequireValue(IReadOnlyList<string> args, ref int i, string flag) => (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1])) ? throw new ArgumentException($"Option '{flag}' requires a value.") : args[++i].Trim().Trim('"');
    private static string ValidateEnum(string val, string flag, params string[] allowed) => allowed.FirstOrDefault(a => a.Equals(val, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException($"Unsupported value '{val}' for {flag}.");
    private static string ValidateTargetFps(string val) => val.Equals("unlocked", StringComparison.OrdinalIgnoreCase) ? "unlocked" : ValidatePositiveInt(val, "--target-fps");
    private static string ValidatePositiveInt(string val, string flag) => int.TryParse(val, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 ? val : throw new ArgumentException($"Option '{flag}' requires a positive integer, got '{val}'.");
}
