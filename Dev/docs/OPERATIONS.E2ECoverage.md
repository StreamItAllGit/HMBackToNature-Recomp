# Operations E2E Coverage Ledger (`HMBackToNature-Recomp`)

Human-readable Manual Shelf mirror of `Dev\docs\tests\e2e_coverage.json` and `Dev\docs\tests\e2e_perf_history.json`.

## Summary (`v0.5.0` T5 Pre-Package `/e2e-qa` Confirmation — Run `e2e-20261129-v050-t5-prepackage`)

| Total | Verified | Stale / Untested | Failed | Last Random Seed | Overdue Perf Checks | Host Load Band |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `50` | `22` | `28` (`24 Stale` / `4 Untested`) | `0` | `20261129` | `24` *(BYO ROM + T6 pending)* | `CLEAN` (`5–32%` CPU, `12–13%` GPU) |

> **T5 Pre-Package Confirmation Summary (`0.4.0 -> 0.5.0`, Verdict: `PASS` for T5 Pre-Package Scope; `0` Open Defects):**
> - **Stage 1 Suites (`PASS`):** Release (`5.59s`) and Debug (`-p:HMBTNTestAutomation=true`, `5.87s`) both passed `131/131` with zero warnings.
> - **Stage 2 Pre-Package CLI & Pure Win32 Setup Wizard (`PASS` — Both T5 Findings Resolved & Verified):**
>   1. **CLI Pure-Static & Promote Mapping:** `--require-pure-static` (`--execution-tier staticAotOnly`) and `--promote-profile` (`--profile`) pass `ExitCode = 0` against `reSlate.Player.exe`, and `--require-pure-static --jit-bringup` fails closed (`ExitCode = 2`).
>   2. **Win32 Wizard Layout (`t5_wizard_01_confirmed.png`):** `Lightweight (Module Only)`, `Full (Bundle reEngine + reSlate)`, and subtitle render cleanly with zero clipping (`hostClean = true`).
> - **BYO Media Gate Note:** `Dev\data\rom\` contains zero disc images (`BYO_ROM_ABSENT`), so live gameplay surfaces (`24` `STALE_DIFF` + `4` `UNTESTED`) and `T6` full 12-point sandbox packaging run in `T6` / BYO media verification.

### Performance Comparison vs. Base (`0.4.0 -> 0.5.0` T5)

| Metric | Direction | Base (`0.4.0`) | Current (`0.5.0` T5) | Delta | Host Band | Verdict |
| :--- | :--- | ---: | ---: | ---: | :--- | :--- |
| Release Unit Suite (`131` tests) | lower is better | `—` | `5.59 s` | `—` | `CLEAN` | `BASELINE_T5` |
| Debug Automation Suite (`131` tests) | lower is better | `—` | `5.87 s` | `—` | `CLEAN` | `BASELINE_T5` |
| Win32 Wizard Startup -> `/v1/health` | lower is better | `—` | `1104.8 ms` | `—` | `CLEAN` | `BASELINE_T5` |
| Win32 Wizard Lightweight Install | lower is better | `—` | `227.7 ms` | `—` | `CLEAN` | `BASELINE_T5` |
| Win32 Wizard Clean Uninstall | lower is better | `—` | `610.0 ms` | `—` | `CLEAN` | `BASELINE_T5` |
| 12-Point Sandbox / Warm Restart / Live FPS | — | `9.99s` / `2.73s` / `143.1 FPS` | `PENDING_T6_AND_BYO_ROM` | `—` | `CLEAN` | `DEFERRED_T6` |

---

## Surface Inventory (`50` Total: `22 VERIFIED`, `0 FAILED`, `24 STALE_DIFF`, `4 UNTESTED`)

### 1. Entrypoints & CLI / Installer Gates (`11` Surfaces)

| Surface ID | Route / Entrypoint | Selector / Flag | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `entry.default_launcher_discovery` | Default `data\rom\` launch | `MeadowValley-BackToEarth-SlateOne-04.exe` | `STALE_DIFF` | `0.4.0` | Modified in `0.5.0`; full discovery pending BYO ROM |
| `entry.missing_media_gate` | Missing-Media Gate | `--verify` (empty `data\rom\`) | `VERIFIED` | `0.5.0` | Fails closed (`ExitCode = 4`) |
| `entry.release_automation_gate` | Release Automation Gate | `--automation-port 5199` | `VERIFIED` | `0.5.0` | Launcher & Setup both `ExitCode = 2` |
| `entry.eaddrinuse_collision` | Occupied Loopback Port Probe | `Test-AutomationPortCollision` | `VERIFIED` | `0.5.0` | `port=64998 graceful=True` |
| `entry.wizard_gui_install_uninstall` | Setup Wizard GUI (Pure Win32) | `Wizard_PrimaryButton` | `VERIFIED` | `0.5.0` | Install/SPACE/uninstall OK (`hostClean=true`), unclipped labels confirmed |
| `entry.portable_zip_launch` | Portable.zip Standalone | `PortableGame\...exe` | `VERIFIED` | `0.4.0` | Untouched in `0.5.0`; re-verifies in `T6` |
| `entry.setup_full_install` | Setup Full Install | `--silent --profile full` | `STALE_DIFF` | `0.4.0` | Pending `T6` `build_release.ps1` + sandbox |
| `entry.cli_version_and_help` | CLI Version & Help | `--version` / `--help` | `VERIFIED` | `0.5.0` | Reports `0.5.0` + all new flags |
| `entry.cli_containment_and_save_dir` | Isolated Containment & Save Dir | `APP_ISOLATED_TEST=1` / `--save-dir` | `VERIFIED` | `0.5.0` | Missing `--data-dir` & `--save-dir` escape -> `ExitCode = 3` |
| `entry.cli_v050_player_flags_dry_run` | Player Parity Flags Dry-Run | `--open` / `--no-rumble` / `--cdda-volume` / `--pad*-type` | `VERIFIED` | `0.5.0` | `--open` missing=`4`; `--dry-run --tray-only`=`0` on `reSlate v0.4.0` |
| `entry.cli_pure_static_and_promote_flags` | Pure-Static & Promote Mapping | `--require-pure-static` / `--promote-profile` | `VERIFIED` | `0.5.0` | Maps to `--execution-tier staticAotOnly` / `--profile` (`ExitCode = 0`); conflict=`2` |

### 2. F1 Drawer Shell & Tabs (`7` Surfaces — `reSlate v0.4.0` Update -> `STALE_DIFF`)

| Surface ID | Route / Tab | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ui.drawer.toggle_pill` | HUD Settings Pill | `Drawer_TogglePill` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |
| `ui.drawer.close_button` | Drawer Close | `Drawer_CloseButton` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |
| `tab.video` | Video Tab | `Tab_Video` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |
| `tab.controls` | Controls Tab | `Tab_Controls` | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `tab.keybinds` | Keybinds Tab | `Controls_CustomizeKeybinds` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |
| `tab.system` | System Tab | `Tab_System` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |
| `tab.disc_media` | Disc Tab | `Tab_DiscMedia` | `STALE_DIFF` | `0.4.0` | Pending BYO ROM live tour |

### 3. Video Controls & Backends (`9` Surfaces)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.video.backend_opengl` | OpenGL 3.3 Core | `Video_BackendOpenGl` | `STALE_DIFF` | `0.4.0` | `reSlate v0.4.0` bump |
| `ctrl.video.backend_parallel_cpu` | Parallel CPU (`16` workers) | `Video_BackendParallelCpu` | `STALE_DIFF` | `0.4.0` | `SettingsMigrator.cs` updated |
| `ctrl.video.backend_vulkan` | Vulkan Hardware | `Video_BackendVulkan` | `STALE_DIFF` | `0.4.0` | `SettingsMigrator.cs` updated |
| `ctrl.video.fps_mode_original_30` | `30 FPS` + SPU WAV | `Video_TargetFps_30` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.video.fps_enhanced_120` | `120 FPS` Enhanced | `Video_TargetFps_120` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.video.fps_enhanced_max` | `Max FPS` + SPU WAV | `Video_TargetFps_Max` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.video.vsync_toggle` | VSync Toggle | `Video_ToggleVsync` | `STALE_DIFF` | `0.4.0` | `reSlate v0.4.0` bump |
| `ctrl.video.hdpacks_toggle` | `<dataDir>\hdpacks\` | `Video_ToggleHdPacks` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.video.aspect_ratio_cycle` | Aspect Mode Cycle | `Video_AspectRatio` | `VERIFIED` | `0.4.0` | Untouched module files |

### 4. Controls, Keybinds, System QoL & Gameplay Modes (`23` Surfaces)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.controls.dpad_mode_options` | Controller D-Pad Mode | `Controls_Opt_controllerDpadMode_*` | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `ctrl.controls.isometric_move_mode` | Isometric Movement | `Controls_Opt_isometricMoveMode_*` | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `ctrl.controls.indoor_width_clamp` | Indoor Room Clamp (`320 px`) | `Controls_Opt_indoorWidthClampPx_320` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.controls.hud_pinned_4by3` | Pin HUD to 4:3 | `Controls_Opt_isHudPinned4By3_true` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.controls.suppress_480i_smoothing` | 480i Smooth Guard | `Controls_Opt_shouldSuppress480iSmoothing_true` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.controls.analog_deadzone_options` | Analog Deadzone Inner/Outer | `stickDeadzoneInnerPercent` / `OuterPercent` | `UNTESTED` | `—` | New `0.5.0`; unit tested, live UI pending BYO ROM |
| `ctrl.keybinds.tier_modern` | Keybinds Modern PC | `Keybinds_Tier_Modern` | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `ctrl.keybinds.tier_global_lt_clear` | Global 1:1 `LT` + Clear | `Keybinds_Tier_Global` | `STALE_DIFF` | `0.4.0` | `SettingsMigrator.cs` updated |
| `ctrl.keybinds.tier_game_del_clear` | Game 1:1 `Del` Clear | `Keybinds_Tier_Game` | `STALE_DIFF` | `0.4.0` | `SettingsMigrator.cs` updated |
| `ctrl.keybinds.reset` | Keybinds Reset | `Keybinds_Reset` | `STALE_DIFF` | `0.4.0` | `reSlate v0.4.0` bump |
| `ctrl.system.fast_forward_f6` | Fast-Forward (`3x`) | `System_ToggleFastForward` | `STALE_DIFF` | `0.4.0` | `LauncherCliAndContainment.cs` updated |
| `ctrl.system.cutscene_skip_f7` | Cutscene Skip (`ISkipCutsceneHook`) | `System_SkipCutscene` | `VERIFIED` | `0.4.0` | Untouched module files |
| `ctrl.system.quicksave_quickload` | `F5`/`F9` QuickSave+QuickLoad | `key:F5` / `key:F9` | `STALE_DIFF` | `0.4.0` | `HMBackToNatureGameModule.cs` updated |
| `ctrl.system.cross_restart_persistence` | Cross-Restart Warm Launch | `Start-RestartedAutomationPlayer` | `STALE_DIFF` | `0.4.0` | `SettingsMigrator.cs` updated |
| `mode.title_menu_navigation` | Title Menu Navigation (`Test A`) | `pad:dpad_left` / `pad:lstick` | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `mode.diary_continue_load` | Continue -> Diary 1 (`Test D`) | `Enter-FarmhouseContinueSlot` | `VERIFIED` | `0.4.0` | Untouched module files |
| `mode.farmhouse_movement_and_rucksack` | Free-Roam + Rucksack (`Test E`) | Stick / D-Pad / WASD / Modal | `STALE_DIFF` | `0.4.0` | `Slus01115InputProfile.cs` updated |
| `mode.smart_isometric_indoor_clamp` | Indoor `<= 320 px` `4:3` Clamp | `SmartIsometricViewportPolicy` | `VERIFIED` | `0.4.0` | Untouched module files |
| `mode.stability_burst_600f` | `>= 600`-Frame Burst (`Test F`) | `Wait-TelemetryCondition` | `VERIFIED` | `0.4.0` | Untouched module files |
| `mode.bedside_diary_save_reload` | Bedside `Diary 2` Save+Reload (`Test G`) | `Invoke-CrossRestartDiarySaveAndReloadSuite` | `VERIFIED` | `0.4.0` | Untouched module files |
| `mode.pure_static_14_binary_readiness` | Pure-Static `14`-Binary Readiness | `Slus01115PureStaticReadiness.Evaluate` | `UNTESTED` | `—` | New `0.5.0`; unit/10-fixture tested, live pending BYO ROM |
| `mode.haptic_rumble_zero_ram` | SIO0 Haptic Rumble (`0x42–0x4D`) | `Slus01115HapticRumbleController` | `UNTESTED` | `—` | New `0.5.0`; unit tested, live pending BYO ROM |
| `mode.year3_credits_trace_parity` | D4b 4-Scene Trace Parity | `Slus01115TraceParityVerifier` | `UNTESTED` | `—` | New `0.5.0`; unit/10-fixture tested, live pending BYO ROM |
