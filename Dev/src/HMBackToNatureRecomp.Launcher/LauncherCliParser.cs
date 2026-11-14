// @module: HMBackToNatureRecomp.Launcher.LauncherCliParser
// @purpose: Parses launcher command-line arguments and validates flag-value contracts.
// @depends-on: System
// @exports: LauncherCliOptions, LauncherCliParser

namespace HMBackToNatureRecomp.Launcher;

internal sealed class LauncherCliOptions
{
    public string? EngineDir { get; set; }
    public string? EnginesRootDir { get; set; }
    public string? ReEngineDir { get; set; }
    public string? ModulePath { get; set; }
    public string? DiscPath { get; set; }
    public string? PreloadMediaDir { get; set; }
    public string? DataDir { get; set; }
    public string? ConfigPath { get; set; }
    public string? LogDir { get; set; }
    public string? InputScriptPath { get; set; }
    public bool VisibleTest { get; set; }
    public bool TestMode { get; set; }
    public bool Headless { get; set; }
    public bool Verify { get; set; }
    public bool DumpUiPreview { get; set; }
    public bool InstallReEngine { get; set; }
    public bool ShowHelp { get; set; }
    public bool ShowVersion { get; set; }
    public string? PositionalTarget { get; set; }
}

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
        ["--install-reengine"] = o => o.InstallReEngine = true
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
        ["--input-script"] = (o, v) => o.InputScriptPath = v
    };

    internal static bool TryParse(IReadOnlyList<string> args, out LauncherCliOptions options, out string? error)
    {
        options = new LauncherCliOptions();
        error = null;

        for (var i = 0; i < args.Count; i++)
        {
            var token = args[i];
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            if (BoolSetters.TryGetValue(token, out var setBool))
            {
                setBool(options);
                continue;
            }

            if (token.StartsWith('-'))
            {
                if (!TryConsumeValueFlag(args, ref i, options, out error))
                {
                    return false;
                }

                continue;
            }

            if (!string.IsNullOrWhiteSpace(options.PositionalTarget))
            {
                error = $"Unexpected extra positional argument: '{token}'.";
                return false;
            }

            options.PositionalTarget = token;
        }

        ApplyPositionalTarget(options);
        return true;
    }

    private static bool TryConsumeValueFlag(IReadOnlyList<string> args, ref int index, LauncherCliOptions options, out string? error)
    {
        error = null;
        var raw = args[index];
        var eqIdx = raw.IndexOf('=');
        var flag = eqIdx >= 0 ? raw[..eqIdx] : raw;
        string? value = eqIdx >= 0 ? raw[(eqIdx + 1)..] : null;

        if (!ValueSetters.TryGetValue(flag, out var assign))
        {
            error = $"Unknown CLI flag: '{flag}'. Pass --help for usage.";
            return false;
        }

        if (value is null)
        {
            if (index + 1 >= args.Count || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Missing value for '{flag}'.";
                return false;
            }

            value = args[++index];
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            error = $"Empty value supplied for '{flag}'.";
            return false;
        }

        assign(options, value);
        return true;
    }

    private static void ApplyPositionalTarget(LauncherCliOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PositionalTarget))
        {
            return;
        }

        var ext = Path.GetExtension(options.PositionalTarget);
        if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase) || ext.Equals(".recomp", StringComparison.OrdinalIgnoreCase))
        {
            options.ModulePath ??= options.PositionalTarget;
            return;
        }

        if (DiscExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
        {
            options.DiscPath ??= options.PositionalTarget;
            return;
        }

        if (Directory.Exists(options.PositionalTarget))
        {
            options.PreloadMediaDir ??= options.PositionalTarget;
            return;
        }

        options.ModulePath ??= options.PositionalTarget;
    }
}
