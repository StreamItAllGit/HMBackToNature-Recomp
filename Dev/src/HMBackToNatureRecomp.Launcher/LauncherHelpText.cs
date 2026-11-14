// @module: HMBackToNatureRecomp.Launcher.LauncherHelpText
// @purpose: Renders CLI banner, usage help, and version output for the clean-room launcher.
// @depends-on: System
// @exports: LauncherHelpText

using System.Reflection;

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherHelpText
{
    internal const string AppId = "hmbacktonature-recomp";
    internal const string DisplayTitle = "Harvest Moon: Back to Nature";
    internal const string SerialNumber = "SLUS-01115";
    internal const string ExpectedEngineId = "reStation";
    internal const string MinimumEngineVersion = "0.1.5";
    internal const string CompatibleEngineTrack = "0.1.x";

    internal static string GetProductVersion()
    {
        var assembly = typeof(LauncherHelpText).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plusIndex = info.IndexOf('+');
            return plusIndex > 0 ? info[..plusIndex] : info;
        }

        return assembly.GetName().Version?.ToString(3) ?? "0.1.1";
    }

    internal static string BuildHelpText()
    {
        var version = GetProductVersion();
        return string.Join(Environment.NewLine, new[]
        {
            $"{DisplayTitle} ({SerialNumber}) -- reStation Clean-Room Launcher v{version}",
            "",
            "Usage:",
            "  HMBackToNatureRecomp.exe [options] [<module.recomp.json|disc-image>]",
            "",
            "Engine & Media Options:",
            "  --engine-dir <dir>        Override resolved reStation v0.1.5+ engine directory",
            "  --engines-root <dir>      Override side-by-side engines root directory",
            "  --reengine-dir <dir>      Override reEngine router installation directory",
            "  --install-reengine        Ensure reEngine router bootstrap is installed",
            "  --module <path>           Path to module.recomp.json (or .recomp) package",
            "  --disc <path>             Path to user-supplied SLUS-01115 .bin/.cue/.iso/.chd",
            "  --preload-media <dir>     Preload directory containing user disc media (data\\rom)",
            "  --verify                  Verify module manifest and preload media integrity",
            "",
            "Sandbox, Video, Input & UI Verification Options:",
            "  --data-dir <dir>          Override mutable user data directory (data\\rom, saves)",
            "  --config <path>           Override settings JSON path",
            "  --log-dir <dir>           Override log output directory",
            "  --backend opengl|software Select rendering backend",
            "  --scale 1|2|4|8           Select internal resolution scale factor",
            "  --fps-mode original|enhanced  Select original 30/60 Hz or enhanced sub-tick pacing",
            "  --target-fps <n|unlocked> Override target frame rate",
            "  --vsync [on|off] / --no-vsync  Toggle display vertical sync",
            "  --frames <n>              Exit after N emulated frames",
            "  --fixture <spec.json>     Execute deterministic headless/visible fixture spec",
            "  --input-script <path>     Deterministic input script passed to reStation.Player",
            "  --dump-screenshot <png>   Capture visible-test/frame screenshot to path inside Sandbox",
            "  --visible-test            Always-on-top centered auto-exit visual test mode",
            "  --test-mode               Strict fail-closed Sandbox containment mode",
            "  --headless                Headless execution mode (no interactive window)",
            "  --open-settings           Open Settings / 3-tier Keybinds drawer on launch",
            "  --dump-ui-preview         Launch with Settings drawer preview (--open-settings --frames 60)",
            "  --enable-logs / --show-fps / --wait  Runtime telemetry, HUD FPS, or sync wait",
            "  -h, --help                Show this help text and exit (code 0)",
            "  --version                 Print launcher version and exit (code 0)",
            "",
            "Exit Codes:",
            "  0    Success / clean exit",
            "  1    Unexpected runtime error",
            "  2    Invalid CLI usage or malformed flag arguments",
            "  3    Sandbox containment violation (host path escape blocked)",
            "  4    Missing module manifest, missing engine, or missing BYO disc media",
            "  130  Interrupted by SIGINT / Ctrl+C"
        });
    }

    internal static void PrintHelp() => Console.Out.WriteLine(BuildHelpText());

    internal static void PrintVersion() =>
        Console.Out.WriteLine($"HMBackToNatureRecomp {GetProductVersion()} ({SerialNumber} / {ExpectedEngineId} {MinimumEngineVersion})");
}
