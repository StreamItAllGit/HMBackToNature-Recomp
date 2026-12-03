// @module: HMBackToNatureRecomp.Launcher.LauncherHelpText
// @purpose: Help and version text for the slim MeadowValley BackToEarth (SlateOne) 04 Recomp v0.6.0-alpha.1 launcher.
// @depends-on: none
// @exports: LauncherHelpText

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherHelpText
{
    internal const string Usage = """
        MeadowValley BackToEarth (SlateOne) 04 Recomp v0.6.0-alpha.1 (SLUS-01115 clean-room launcher for reSlate 0.4.x)
        Usage: MeadowValley-BackToEarth-SlateOne-04.exe [options]

        Suite & Engine Routing:
          --engine-dir <dir>                 Explicit reSlate v0.4.x player directory
          --engines-root <dir>               Explicit engines root directory
          --reengine-dir <dir>               Explicit reEngine suite core directory
          --suite-dir <dir>                  Explicit StreamItAll\reEngine suite umbrella directory
          --module <path>                    Explicit .recomp package or module.recomp.json override
          --profile <lightweight|full|json>  Install profile or bringup profile JSON override
          --migrate-legacy                   Copy ROMs, saves, memcards, and settings from legacy installs
          --confirm-legacy-cleanup           Allow removing non-user files from migrated legacy folders

        Execution & Media:
          --disc <image> | --open <image>    Explicit PS1/SlateOne .m3u/.cue/.bin/.chd/.iso disc image
          --preload-media <path>             Explicit preload media file fallback
          --execution-tier <mode>            staticAotOnly | aotWithJitFallback | aotWithThreadedIr | jitBringup | interpreterOracle
          --jit-bringup  --force-zero-rwx    Enable JIT fallback / strict zero-RWX execution
          --promote-profile <json> --require-pure-static  Promote static overlays / fail if fallbacks occur
          --backend opengl|vulkan|parallelCpu|software  --require-backend <id>  --audio-driver auto|sdl3|null
          --aspect-mode <nativePar|fourByThree|squareInteger|nativeFit|horPlus16By9|horPlus21By9>  --overscan <l,t,r,b>
          --scale 1|2|4|8  --fps-mode original|enhanced|lockedCap|unlocked  --target-fps <n|unlocked>
          --vsync [on|off]  --no-vsync  --fullscreen  --window  --fast-forward [on|off]  --hd-packs [on|off]
          --rumble [on|off]  --no-rumble  --cdda-volume <0..1>  --pad1-type <type>  --pad2-type <type>  --frames <n>

        Testing, Isolation & Diagnostics (APP_ISOLATED_TEST=1 requires explicit --data-dir):
          --data-dir <dir>  --config <path>  --log-dir <dir>  --save-dir <dir>  --fixture <path>
          --port <n>  --dump-screenshot <png>  --dump-audio <wav>  --doctor
          --tray-only  --dry-run  --verify  --open-settings  --enable-logs  --show-fps  --wait
          --automation-port <n>  --automation-token <tok>  (Debug/Test builds only; Release returns ExitCode = 2)
          --version  --help
        Exit codes: 0 ok, 1 error, 2 invalid CLI / Release automation gate, 3 containment, 4 missing engine/media, 5 bringup spin, 6 DeferredBackendExitCode (--require-backend unavailable), 130 canceled.
        """;
}
