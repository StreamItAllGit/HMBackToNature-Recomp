// @module: HMBackToNatureRecomp.Launcher.LauncherHelpText
// @purpose: Help and version text for the slim Harvest Moon: Back to Nature Recompiled v0.2.0 launcher.
// @depends-on: none
// @exports: LauncherHelpText

namespace HMBackToNatureRecomp.Launcher;

internal static class LauncherHelpText
{
    internal const string Usage = """
        Harvest Moon: Back to Nature Recompiled v0.2.0 (SLUS-01115 clean-room launcher for reStation 0.2.x)
        Usage: HMBackToNatureRecomp.exe [options]

        Suite & Engine Routing:
          --engine-dir <dir>                 Explicit reStation v0.2.x player directory
          --engines-root <dir>               Explicit engines root directory
          --reengine-dir <dir>               Explicit reEngine suite core directory
          --suite-dir <dir>                  Explicit StreamItAll\reEngine suite umbrella directory
          --module <path>                    Explicit .recomp package or module.recomp.json override
          --profile <lightweight|full|json>  Install profile or bringup profile JSON override
          --migrate-legacy                   Copy ROMs, saves, memcards, and settings from legacy installs
          --confirm-legacy-cleanup           Allow removing non-user files from migrated legacy folders

        Execution & Media:
          --disc <image>                     Explicit PS1 .cue/.bin/.chd/.iso disc image
          --preload-media <path>             Explicit preload media file fallback
          --execution-tier <mode>            staticAotOnly | aotWithJitFallback | aotWithThreadedIr | jitBringup | interpreterOracle
          --jit-bringup                      Enable optional JIT bringup fallback
          --force-zero-rwx                   Enforce strict zero-RWX execution
          --backend opengl|vulkan|parallelCpu|software  --scale 1|2|4|8  --fps-mode original|enhanced|lockedCap|unlocked
          --target-fps <n|unlocked>          --vsync [on|off]     --no-vsync   --frames <n>

        Testing, Sandboxing & Diagnostics:
          --data-dir <dir>  --config <path>  --log-dir <dir>
          --fixture <spec.json>  --input-script <spec.json>  --dump-screenshot <png>
          --test-mode  --headless  --visible-test  --verify  --open-settings  --dump-ui-preview
          --enable-logs  --show-fps  --wait  --version  --help
        """;
}
