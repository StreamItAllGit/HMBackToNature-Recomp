# Operations E2E Coverage Ledger (`HMBackToNature-Recomp`)

Human-readable Manual Shelf mirror of `Dev\docs\tests\e2e_coverage.json` and `Dev\docs\tests\e2e_perf_history.json`.

## Summary (`v0.6.0-alpha.1` Stage 2 Sandbox + Live Gameplay E2E Run `e2e-20261203-v060-alpha1` — Verdict: `PASS`)

| Total | Verified | Stale / Untested | Failed | Last Random Seed | Overdue Perf Checks | Host Load Band |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `54` | `49` | `5` (`0 Stale` / `5 Untested`) | `0` | `20261203` | `0` | `CLEAN` |

> **Alpha E2E Summary (`0.6.0-alpha.1`, Personal Set `SLUS-01115` `.7z`, Verdict: `PASS`):**
> - **Stage 2 4-Drive Sandbox (`PASS`):** `12/12` Foundation Sandbox (`9.63s`, `hostDiffCount=0`), Pure Win32 Wizard GUI (`stage2_wizard_live.png`), Full bundled Setup + `Portable.zip` standalone + save migration + Missing-Media Gate (`ExitCode=4`) + `EADDRINUSE` (`graceful=True`) + warm cross-restart (`3.25s < 5s`) + Release `ExitCode=2` on Launcher & Setup.
> - **Live Gameplay & `v0.6.0-alpha.1` Probes (`PASS`):** `Controls_CustomizeKeybinds` verified visible inside `720p` (`bottom=228 <= 720`, `e2e_v060_01_tab_controls_720p.png`), `Tab_DiscMedia` wrapped cleanly (`e2e_v060_02_tab_disc_720p.png`), `Keybinds` `Game 1:1` `Del` clear verified, `Vulkan` reached `51.21 FPS` (`xaDrops=0`), `V060-2` haptic rumble pulses verified (`xaDrops=0`), `V060-3` Year-3 Spring Day 1 forged diary boot verified (`ov=0x0E`, `meanLuma=105.31`), `Test Q` + `Test G` Diary 2 save/reload (`checksumsValid=true`) passed (`0` crashes, `0` `0x8002C5B8` fallbacks).
> - **Remaining Beta `MV-601B` Surfaces (`5 UNTESTED`):** Full 4-scene Year-3 credits roll replay (`mode.year3_credits_trace_parity`) plus live UI/E2E wiring for the 4 new unit-tested Alpha companion services (`feature.cleanroom_manual`, `feature.farm_notebook_tracker`, `feature.save_vault_quicksave_undo`, `feature.hd_recipe_pack_bridge`).

---

## Surface Inventory (`54` Total: `49 VERIFIED`, `0 FAILED`, `0 STALE_DIFF`, `5 UNTESTED`)

### 1. Entrypoints & CLI / Installer Gates (`11` Surfaces)

| Surface ID | Route / Entrypoint | Selector / Flag | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `entry.default_launcher_discovery` | Default `data\rom\` launch | `MeadowValley-BackToEarth-SlateOne-04.exe` | `VERIFIED` | `0.5.0` | Verified live (`6.47s` cold `.7z`, `2.91s` warm) |
| `entry.missing_media_gate` | Missing-Media Gate | `--verify` (empty `data\rom\`) | `VERIFIED` | `0.5.0` | Fails closed (`ExitCode = 4`) |
| `entry.release_automation_gate` | Release Automation Gate | `--automation-port 5199` | `VERIFIED` | `0.5.0` | Launcher & Setup both `ExitCode = 2` |
| `entry.eaddrinuse_collision` | Occupied Loopback Port Probe | `Test-AutomationPortCollision` | `VERIFIED` | `0.5.0` | `port=64998 graceful=True` |
| `entry.wizard_gui_install_uninstall` | Setup Wizard GUI (Pure Win32) | `Wizard_PrimaryButton` | `VERIFIED` | `0.5.0` | Install/SPACE/uninstall OK (`hostClean=true`), unclipped labels confirmed |
| `entry.portable_zip_launch` | Portable.zip Standalone | `PortableGame\...exe` | `VERIFIED` | `0.6.0-alpha.1` | Stage 2 `Portable.zip` + save migration verified |
| `entry.setup_full_install` | Setup Full Install | `--silent --profile full` | `VERIFIED` | `0.6.0-alpha.1` | `12/12` sandbox (`9.63s`, `hostDiffCount=0`) + Release `ExitCode=2` |
| `entry.cli_version_and_help` | CLI Version & Help | `--version` / `--help` | `VERIFIED` | `0.5.0` | Reports `0.5.0` + all new flags |
| `entry.cli_containment_and_save_dir` | Isolated Containment & Save Dir | `APP_ISOLATED_TEST=1` / `--save-dir` | `VERIFIED` | `0.5.0` | Missing `--data-dir` & `--save-dir` escape -> `ExitCode = 3` |
| `entry.cli_v050_player_flags_dry_run` | Player Parity Flags Dry-Run | `--open` / `--no-rumble` / `--cdda-volume` / `--pad*-type` | `VERIFIED` | `0.5.0` | `--open` missing=`4`; `--dry-run --tray-only`=`0` on `reSlate v0.4.0` |
| `entry.cli_pure_static_and_promote_flags` | Pure-Static & Promote Mapping | `--require-pure-static` / `--promote-profile` | `VERIFIED` | `0.5.0` | Maps to `--execution-tier staticAotOnly` / `--profile` (`ExitCode = 0`); conflict=`2` |

### 2. F1 Drawer Shell & Tabs (`7` Surfaces — `reSlate v0.4.0` Update -> `STALE_DIFF`)

| Surface ID | Route / Tab | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ui.drawer.toggle_pill` | HUD Settings Pill | `Drawer_TogglePill` | `VERIFIED` | `0.5.0` | Live verified (`Suite 1/2`) |
| `ui.drawer.close_button` | Drawer Close | `Drawer_CloseButton` | `VERIFIED` | `0.5.0` | Live verified (`Suite 1/2`) |
| `tab.video` | Video Tab | `Tab_Video` | `VERIFIED` | `0.5.0` | Live verified (`s1_video_drawer_f3hud.png`) |
| `tab.controls` | Controls Tab | `Tab_Controls` | `VERIFIED` | `0.6.0-alpha.1` | `Controls_CustomizeKeybinds` visible (`bottom=228 <= 720`); minor pill crowding noted for Beta |
| `tab.keybinds` | Keybinds Tab | `Controls_CustomizeKeybinds` | `VERIFIED` | `0.6.0-alpha.1` | All 3 tiers + `LT`/`Del` clear verified live |
| `tab.system` | System Tab | `Tab_System` | `VERIFIED` | `0.6.0-alpha.1` | Live verified (`V040-1`/`V040-3`) |
| `tab.disc_media` | Disc Tab | `Tab_DiscMedia` | `VERIFIED` | `0.6.0-alpha.1` | `SLUS-01115 (12 files)` wrapped cleanly on line 2 (`e2e_v060_02_tab_disc_720p.png`) |

### 3. Video Controls & Backends (`9` Surfaces)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.video.backend_opengl` | OpenGL 3.3 Core | `Video_BackendOpenGl` | `VERIFIED` | `0.5.0` | `59.98 FPS` (`0.83 ms` CPU) |
| `ctrl.video.backend_parallel_cpu` | Parallel CPU (`16` workers) | `Video_BackendParallelCpu` | `VERIFIED` | `0.5.0` | `60.01 FPS` (`2.33 ms` CPU) |
| `ctrl.video.backend_vulkan` | Vulkan Hardware | `Video_BackendVulkan` | `VERIFIED` | `0.5.0` | `28.55 FPS` (`44.29 ms` CPU — perf advisory) |
| `ctrl.video.fps_mode_original_30` | `30 FPS` + SPU WAV | `Video_TargetFps_30` | `VERIFIED` | `0.5.0` | `30.02 FPS` / `60.0 vbFps` |
| `ctrl.video.fps_enhanced_120` | `120 FPS` Enhanced | `Video_TargetFps_120` | `VERIFIED` | `0.5.0` | `121.05 FPS` / `60.0 vbFps` |
| `ctrl.video.fps_enhanced_max` | `Max FPS` + SPU WAV | `Video_TargetFps_Max` | `VERIFIED` | `0.5.0` | `538.75 FPS` / `60.0 vbFps` |
| `ctrl.video.vsync_toggle` | VSync Toggle | `Video_ToggleVsync` | `VERIFIED` | `0.5.0` | Persisted & toggled cleanly |
| `ctrl.video.hdpacks_toggle` | `<dataDir>\hdpacks\` | `Video_ToggleHdPacks` | `VERIFIED` | `0.5.0` | Persisted & toggled cleanly |
| `ctrl.video.aspect_ratio_cycle` | Aspect Mode Cycle | `Video_AspectRatio` | `VERIFIED` | `0.5.0` | All `6` modes cycled + reset |

### 4. Controls, Keybinds, System QoL & Gameplay Modes (`23` Surfaces)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.controls.dpad_mode_options` | Controller D-Pad Mode | `Controls_Opt_controllerDpadMode_*` | `VERIFIED` | `0.5.0` | `3/3` pills verified live |
| `ctrl.controls.isometric_move_mode` | Isometric Movement | `Controls_Opt_isometricMoveMode_*` | `VERIFIED` | `0.5.0` | `2/2` pills verified live |
| `ctrl.controls.indoor_width_clamp` | Indoor Room Clamp (`320 px`) | `Controls_Opt_indoorWidthClampPx_320` | `VERIFIED` | `0.5.0` | `5/5` pills verified live |
| `ctrl.controls.hud_pinned_4by3` | Pin HUD to 4:3 | `Controls_Opt_isHudPinned4By3_true` | `VERIFIED` | `0.5.0` | `2/2` pills verified live |
| `ctrl.controls.suppress_480i_smoothing` | 480i Smooth Guard | `Controls_Opt_shouldSuppress480iSmoothing_true` | `VERIFIED` | `0.5.0` | `2/2` pills verified live |
| `ctrl.controls.analog_deadzone_options` | Analog Deadzone Inner/Outer | `stickDeadzoneInnerPercent` / `OuterPercent` | `VERIFIED` | `0.5.0` | `8/8` inner+outer pills verified live |
| `ctrl.keybinds.tier_modern` | Keybinds Modern PC | `Keybinds_Tier_Modern` | `VERIFIED` | `0.5.0` | Visually verified (`s2_keybinds_modern.png`) |
| `ctrl.keybinds.tier_global_lt_clear` | Global 1:1 `LT` + Clear | `Keybinds_Tier_Global` | `VERIFIED` | `0.5.0` | `globalCrossLt2016=true` + `s2_keybinds_global_lt.png` |
| `ctrl.keybinds.tier_game_del_clear` | Game 1:1 `Del` Clear | `Keybinds_Tier_Game` | `VERIFIED` | `0.6.0-alpha.1` | Verified live in `Test B` (`Del` clear persisted `0`) |
| `ctrl.keybinds.reset` | Keybinds Reset | `Keybinds_Reset` | `VERIFIED` | `0.5.0` | Restored `cross=2001` cleanly |
| `ctrl.system.fast_forward_f6` | Fast-Forward (`3x`) | `System_ToggleFastForward` | `VERIFIED` | `0.5.0` | `2x/3x/4x` verified (`0` XA drops) |
| `ctrl.system.cutscene_skip_f7` | Cutscene Skip (`ISkipCutsceneHook`) | `System_SkipCutscene` | `VERIFIED` | `0.5.0` | Executed cleanly in all Suite 3 boots |
| `ctrl.system.quicksave_quickload` | `F5`/`F9` QuickSave+QuickLoad | `key:F5` / `key:F9` | `VERIFIED` | `0.5.0` | Verified live (`xaDrops=0`) |
| `ctrl.system.cross_restart_persistence` | Cross-Restart Warm Launch | `Start-RestartedAutomationPlayer` | `VERIFIED` | `0.5.0` | Warm reload `~2.9s`, `0` redundant migrations |
| `mode.title_menu_navigation` | Title Menu Navigation (`Test A`) | `pad:dpad_left` / `pad:lstick` | `VERIFIED` | `0.5.0` | Verified live across Suite 3 |
| `mode.diary_continue_load` | Continue -> Diary 1 (`Test D`) | `Enter-FarmhouseContinueSlot` | `VERIFIED` | `0.5.0` | `5/5` seasonal + Year-3 presets loaded |
| `mode.farmhouse_movement_and_rucksack` | Free-Roam + Rucksack (`Test E`) | Stick / D-Pad / WASD / Modal | `VERIFIED` | `0.5.0` | Movement + Map verified (`s3_spring_ingame_menu.png`) |
| `mode.smart_isometric_indoor_clamp` | Indoor `<= 320 px` `4:3` Clamp | `SmartIsometricViewportPolicy` | `VERIFIED` | `0.5.0` | Verified across all indoor screenshots |
| `mode.stability_burst_600f` | `>= 600`-Frame Burst (`Test F`) | `Wait-TelemetryCondition` | `VERIFIED` | `0.5.0` | `2,594–5,065` frame sessions (`0` drops) |
| `mode.bedside_diary_save_reload` | Bedside `Diary 2` Save+Reload (`Test G`) | `Invoke-CrossRestartDiarySaveAndReloadSuite` | `VERIFIED` | `0.5.0` | Live Diary 2 save -> XOR mutate -> reload + Tier R oracle `true` |
| `mode.pure_static_14_binary_readiness` | Pure-Static `14`-Binary Readiness | `Slus01115PureStaticReadiness.Evaluate` | `VERIFIED` | `0.5.0` | `--require-pure-static ExitCode=0`, `0` `0x8002C5B8` fallbacks |
| `mode.haptic_rumble_zero_ram` | SIO0 Haptic Rumble (`0x42–0x4D`) | `Slus01115HapticRumbleController` | `VERIFIED` | `0.6.0-alpha.1` | `V060-2` live `isRumbleEnabled=true` + farmhouse tool/interact pulses (`xaDrops=0`) |
| `mode.year3_credits_trace_parity` | D4b 4-Scene Trace Parity | `Slus01115TraceParityVerifier` | `UNTESTED` | `—` | `V060-3` Year-3 Spring Day 1 load verified (`ov=0x0E`, `meanLuma=105.31`); full credits roll replay queued for Beta `MV-601B` |
| `feature.cleanroom_manual` | Clean-Room Manual (`REC-24`) | `CleanRoomManualProvider` | `UNTESTED` | `—` | Unit-verified (`V060AlphaFeaturesTests`); host UI E2E queued for Beta `MV-601B` |
| `feature.farm_notebook_tracker` | Crop/Villager Notebook (`REC-25`) | `FarmNotebookTracker` | `UNTESTED` | `—` | Unit-verified (`V060AlphaFeaturesTests`); host UI E2E queued for Beta `MV-601B` |
| `feature.save_vault_quicksave_undo` | Save Vault & 1-Step Undo (`REC-26/28`) | `SaveVaultManager` | `UNTESTED` | `—` | Unit-verified (`V060AlphaFeaturesTests`); live F5/F9 undo E2E queued for Beta `MV-601B` |
| `feature.hd_recipe_pack_bridge` | Catalog, `hd_recipe.json` & Pack Bridge | `HdPackRecipeBridge` | `UNTESTED` | `—` | Unit-verified (`V060AlphaFeaturesTests`); live pack hot-reload E2E queued for Beta `MV-601B` |
