// @module: HMBackToNatureRecomp.Launcher.LauncherPlayerArgsBuilder
// @purpose: Constructs containment-checked CLI arguments forwarded from Launcher to reStation.Player.
// @depends-on: Foundation.Core
// @exports: LauncherPlayerArgsBuilder

using Foundation.Core;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherPlayerArgsBuilder
{
    internal static List<string> BuildPlayerArguments(
        LauncherCliOptions options, SandboxEnvironment sandbox, MediaResolutionResult media)
    {
        var args = new List<string>
        {
            "--module", media.ModulePath, "--data-dir", sandbox.DataDirectory,
            "--config", sandbox.ConfigFilePath, "--log-dir", sandbox.LogDirectory
        };
        if (!string.IsNullOrWhiteSpace(media.DiscPath)) { args.Add("--disc"); args.Add(media.DiscPath); }
        else if (!string.IsNullOrWhiteSpace(media.PreloadMediaFile)) { args.Add("--preload-media"); args.Add(media.PreloadMediaFile); }

        AddOptionalPathFlag(args, "--input-script", options.InputScriptPath);
        AddOptionalPathFlag(args, "--fixture", options.FixturePath);
        AddOptionalPathFlag(args, "--dump-screenshot", options.DumpScreenshotPath);
        AddOptionalFlag(args, "--backend", options.Backend);
        AddOptionalFlag(args, "--scale", options.Scale);
        AddOptionalFlag(args, "--fps-mode", options.FpsMode);
        AddOptionalFlag(args, "--target-fps", options.TargetFps);

        var effectiveFrames = !string.IsNullOrWhiteSpace(options.Frames)
            ? options.Frames
            : (options.DumpUiPreview ? "60" : null);
        AddOptionalFlag(args, "--frames", effectiveFrames);

        if (options.HasVsyncFlag)
        {
            args.Add("--vsync");
            if (!string.IsNullOrWhiteSpace(options.Vsync))
                args.Add(options.Vsync);
        }
        if (options.NoVsync) args.Add("--no-vsync");
        if (options.Wait) args.Add("--wait");
        if (options.VisibleTest || sandbox.VisibleTest) args.Add("--visible-test");
        if (options.TestMode || sandbox.TestMode) args.Add("--test-mode");
        if (options.Headless || sandbox.Headless) args.Add("--headless");
        if (options.Verify) args.Add("--verify");
        if (options.OpenSettings || options.DumpUiPreview) args.Add("--open-settings");
        if (options.EnableLogs) args.Add("--enable-logs");
        if (options.ShowFps) args.Add("--show-fps");
        return args;
    }

    private static void AddOptionalPathFlag(List<string> args, string flag, string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            args.Add(flag);
            args.Add(Path.GetFullPath(path));
        }
    }

    private static void AddOptionalFlag(List<string> args, string flag, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            args.Add(flag);
            args.Add(value);
        }
    }
}
