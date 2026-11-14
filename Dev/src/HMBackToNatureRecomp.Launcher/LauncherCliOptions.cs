// @module: HMBackToNatureRecomp.Launcher.LauncherCliOptions
// @purpose: Holds parsed launcher flags and validates reStation-compatible graphics/pacing/timing options.
// @depends-on: System
// @exports: LauncherCliOptions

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
    public string? FixturePath { get; set; }
    public string? DumpScreenshotPath { get; set; }
    public string? Backend { get; set; }
    public string? Scale { get; set; }
    public string? FpsMode { get; set; }
    public string? TargetFps { get; set; }
    public string? Frames { get; set; }
    public string? Vsync { get; set; }
    public bool HasVsyncFlag { get; set; }
    public bool NoVsync { get; set; }
    public bool Wait { get; set; }
    public bool OpenSettings { get; set; }
    public bool EnableLogs { get; set; }
    public bool ShowFps { get; set; }
    public bool VisibleTest { get; set; }
    public bool TestMode { get; set; }
    public bool Headless { get; set; }
    public bool Verify { get; set; }
    public bool DumpUiPreview { get; set; }
    public bool InstallReEngine { get; set; }
    public bool ShowHelp { get; set; }
    public bool ShowVersion { get; set; }
    public string? PositionalTarget { get; set; }

    internal static bool TryValidate(LauncherCliOptions opts, out string? error)
    {
        error = null;
        if (opts.Backend is not null)
        {
            var b = opts.Backend.ToLowerInvariant();
            if (b is not ("opengl" or "gl" or "software")) { error = "--backend must be 'opengl' or 'software'."; return false; }
            opts.Backend = b == "gl" ? "opengl" : b;
        }
        if (opts.Scale is not null && (!int.TryParse(opts.Scale, out var s) || s is not (1 or 2 or 4 or 8)))
        { error = "--scale must be 1, 2, 4, or 8."; return false; }
        if (opts.FpsMode is not null && !opts.FpsMode.Equals("original", StringComparison.OrdinalIgnoreCase) &&
            !opts.FpsMode.Equals("enhanced", StringComparison.OrdinalIgnoreCase))
        { error = "--fps-mode must be 'original' or 'enhanced'."; return false; }
        if (opts.TargetFps is not null && !opts.TargetFps.Equals("unlocked", StringComparison.OrdinalIgnoreCase) &&
            (!int.TryParse(opts.TargetFps, out var fps) || (fps != 0 && fps is < 30 or > 500)))
        { error = "--target-fps must be 0/'unlocked' or 30..500."; return false; }
        if (opts.Frames is not null && (!int.TryParse(opts.Frames, out var f) || f < 1))
        { error = "--frames must be a positive integer."; return false; }
        if (opts.Vsync is not null && !opts.Vsync.Equals("on", StringComparison.OrdinalIgnoreCase) &&
            !opts.Vsync.Equals("off", StringComparison.OrdinalIgnoreCase))
        { error = "--vsync value must be 'on' or 'off'."; return false; }
        return true;
    }
}
