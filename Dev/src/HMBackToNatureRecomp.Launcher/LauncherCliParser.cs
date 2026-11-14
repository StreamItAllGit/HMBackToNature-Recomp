// @module: HMBackToNatureRecomp.Launcher.LauncherCliParser
// @purpose: Parses launcher command-line arguments and validates flag-value contracts.
// @depends-on: System
// @exports: LauncherCliOptions, LauncherCliParser

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherCliParser
{
    private static readonly string[] DiscExtensions = [".bin", ".cue", ".iso", ".chd"];

    private static readonly Dictionary<string, Action<LauncherCliOptions>> BoolSetters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["-h"] = o => o.ShowHelp = true,
        ["--help"] = o => o.ShowHelp = true,
        ["--version"] = o => o.ShowVersion = true,
        ["--visible-test"] = o => o.VisibleTest = true,
        ["--test-mode"] = o => o.TestMode = true,
        ["--headless"] = o => o.Headless = true,
        ["--verify"] = o => o.Verify = true,
        ["--dump-ui-preview"] = o => o.DumpUiPreview = true,
        ["--install-reengine"] = o => o.InstallReEngine = true,
        ["--no-vsync"] = o => o.NoVsync = true,
        ["--wait"] = o => o.Wait = true,
        ["--open-settings"] = o => o.OpenSettings = true,
        ["--enable-logs"] = o => o.EnableLogs = true,
        ["--show-fps"] = o => o.ShowFps = true
    };

    private static readonly Dictionary<string, Action<LauncherCliOptions, string>> ValueSetters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["--engine-dir"] = (o, v) => o.EngineDir = v,
        ["--engines-root"] = (o, v) => o.EnginesRootDir = v,
        ["--reengine-dir"] = (o, v) => o.ReEngineDir = v,
        ["--module"] = (o, v) => o.ModulePath = v,
        ["--disc"] = (o, v) => o.DiscPath = v,
        ["--preload-media"] = (o, v) => o.PreloadMediaDir = v,
        ["--data-dir"] = (o, v) => o.DataDir = v,
        ["--config"] = (o, v) => o.ConfigPath = v,
        ["--log-dir"] = (o, v) => o.LogDir = v,
        ["--input-script"] = (o, v) => o.InputScriptPath = v,
        ["--fixture"] = (o, v) => o.FixturePath = v,
        ["--dump-screenshot"] = (o, v) => o.DumpScreenshotPath = v,
        ["--backend"] = (o, v) => o.Backend = v,
        ["--scale"] = (o, v) => o.Scale = v,
        ["--fps-mode"] = (o, v) => o.FpsMode = v,
        ["--target-fps"] = (o, v) => o.TargetFps = v,
        ["--frames"] = (o, v) => o.Frames = v
    };

    internal static bool TryParse(IReadOnlyList<string> args, out LauncherCliOptions options, out string? error)
    {
        options = new LauncherCliOptions();
        error = null;

        for (var i = 0; i < args.Count; i++)
        {
            var token = args[i];
            if (string.IsNullOrWhiteSpace(token))
                continue;

            if (BoolSetters.TryGetValue(token, out var setBool)) { setBool(options); continue; }
            if (TryHandleVsyncToken(args, ref i, token, options, out error)) { if (error is not null) return false; continue; }
            if (token.StartsWith('-')) { if (!TryConsumeValueFlag(args, ref i, options, out error)) return false; continue; }
            if (!string.IsNullOrWhiteSpace(options.PositionalTarget)) { error = $"Unexpected extra positional argument: '{token}'."; return false; }

            options.PositionalTarget = token;
        }

        ApplyPositionalTarget(options);
        return LauncherCliOptions.TryValidate(options, out error);
    }

    private static bool TryHandleVsyncToken(
        IReadOnlyList<string> args, ref int index, string token, LauncherCliOptions options, out string? error)
    {
        error = null;
        if (token.Equals("--vsync", StringComparison.OrdinalIgnoreCase))
        {
            options.HasVsyncFlag = true;
            if (index + 1 < args.Count && (args[index + 1].Equals("on", StringComparison.OrdinalIgnoreCase) || args[index + 1].Equals("off", StringComparison.OrdinalIgnoreCase)))
                options.Vsync = args[++index].ToLowerInvariant();
            return true;
        }
        if (token.StartsWith("--vsync=", StringComparison.OrdinalIgnoreCase))
        {
            options.HasVsyncFlag = true;
            var val = token["--vsync=".Length..].Trim();
            if (string.IsNullOrWhiteSpace(val)) { error = "Empty value supplied for '--vsync'."; return true; }
            options.Vsync = val.ToLowerInvariant();
            return true;
        }
        return false;
    }

    private static bool TryConsumeValueFlag(IReadOnlyList<string> args, ref int index, LauncherCliOptions options, out string? error)
    {
        error = null;
        var raw = args[index];
        var eqIdx = raw.IndexOf('=');
        var flag = eqIdx >= 0 ? raw[..eqIdx] : raw;
        string? value = eqIdx >= 0 ? raw[(eqIdx + 1)..] : null;

        if (!ValueSetters.TryGetValue(flag, out var assign)) { error = $"Unknown CLI flag: '{flag}'. Pass --help for usage."; return false; }
        if (value is null)
        {
            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal)) { error = $"Missing value for '{flag}'."; return false; }
            value = args[++index];
        }
        if (string.IsNullOrWhiteSpace(value)) { error = $"Empty value supplied for '{flag}'."; return false; }

        assign(options, value);
        return true;
    }

    private static void ApplyPositionalTarget(LauncherCliOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PositionalTarget)) return;

        var ext = Path.GetExtension(options.PositionalTarget);
        if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase) || ext.Equals(".recomp", StringComparison.OrdinalIgnoreCase))
            options.ModulePath ??= options.PositionalTarget;
        else if (DiscExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
            options.DiscPath ??= options.PositionalTarget;
        else if (Directory.Exists(options.PositionalTarget))
            options.PreloadMediaDir ??= options.PositionalTarget;
        else
            options.ModulePath ??= options.PositionalTarget;
    }
}
