// @module: HMBackToNatureRecomp.Launcher.LauncherCliAndContainment.Isolation
// @purpose: Stage 1/Stage 2 sandbox, APP_ISOLATED_TEST=1 containment enforcement, and CLI normalization helpers for LauncherCliAndContainment.
// @depends-on: System.Globalization, Foundation.Core, reStation.Contracts
// @exports: LauncherCliAndContainment

using System.Globalization;
using Foundation.Core;
using reStation.Contracts;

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
            options.DumpScreenshotPath, options.DumpAudioPath, options.FixturePath, options.ProfileJsonPath, options.PromoteProfilePath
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

    private static string NormalizeRequireBackend(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "gl" or "opengl" => PsxRenderBackendIds.OpenGl, "software" => PsxRenderBackendIds.Software, "vulkan" => PsxRenderBackendIds.Vulkan,
        "parallelcpu" or "parallel-cpu" or "parallel_cpu" => PsxRenderBackendIds.ParallelCpu,
        _ => throw new ArgumentException($"Unsupported value '{raw}' for --require-backend.")
    };

    private static string NormalizeAspectMode(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "nativepar" or "native" => "nativePar",
        "fourbythree" or "4:3" => "fourByThree",
        "squareinteger" or "integer" or "1:1" => "squareInteger",
        "nativefit" or "fit" => "nativeFit",
        "horplus16by9" or "16:9" => "horPlus16By9",
        "horplus21by9" or "21:9" or "ultrawide" => "horPlus21By9",
        _ => throw new ArgumentException($"Unsupported value '{raw}' for --aspect-mode.")
    };

    private static bool ForwardOptionalBool(List<string> fwd, IReadOnlyList<string> args, ref int i, string flag)
    {
        fwd.Add(flag);
        if (i + 1 < args.Count)
        {
            string next = args[i + 1].Trim();
            if (!next.StartsWith("--", StringComparison.Ordinal) && next is not ("-h" or "/?"))
            {
                i++;
                string norm = next.ToLowerInvariant() switch
                {
                    "on" or "true" or "1" => "on",
                    "off" or "false" or "0" => "off",
                    _ => throw new ArgumentException($"Option '{flag}' expects on/off/true/false/0/1, got '{next}'.")
                };
                fwd.Add(norm);
                return norm == "on";
            }
        }
        return true;
    }

    private static string AddPathFlag(List<string> fwd, IReadOnlyList<string> args, ref int i, string flag) { string v = RequirePath(args, ref i, flag); fwd.Add(flag); fwd.Add(v); return v; }
    private static string RequirePath(IReadOnlyList<string> args, ref int i, string flag) { string v = RequireValue(args, ref i, flag); ValidatePathValue(v, flag); return v; }
    private static void ValidatePathValue(string v, string flag) { if (v.StartsWith("--", StringComparison.Ordinal) || v is "-h" or "/?" || v.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new ArgumentException($"Option '{flag}' requires a valid path, got '{v}'."); }
    private static string RequireValue(IReadOnlyList<string> args, ref int i, string flag) => (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1])) ? throw new ArgumentException($"Option '{flag}' requires a value.") : args[++i].Trim().Trim('"');
    private static string ValidateEnum(string val, string flag, params string[] allowed) => allowed.FirstOrDefault(a => a.Equals(val, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException($"Unsupported value '{val}' for {flag}.");
    private static string ValidateTargetFps(string val) => val.Equals("unlocked", StringComparison.OrdinalIgnoreCase) ? "unlocked" : ValidateIntRange(val, "--target-fps", 1, int.MaxValue);
    private static string ValidateIntRange(string val, string flag, int min, int max) => int.TryParse(val, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max ? val : throw new ArgumentException($"Option '{flag}' requires {min}..{max}, got '{val}'.");
    private static string ValidateFloatRange(string val, string flag, double min, double max) => double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && double.IsFinite(d) && d >= min && d <= max ? val : throw new ArgumentException($"Option '{flag}' requires {min}..{max}, got '{val}'.");
    private static string ForwardAllowed(List<string> fwd, IReadOnlyList<string> args, ref int i, string flag, params string[] allowed) { string v = ValidateEnum(RequireValue(args, ref i, flag), flag, allowed); fwd.Add(flag); fwd.Add(v); return v; }
}
