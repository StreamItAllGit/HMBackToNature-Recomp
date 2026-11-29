# Operations E2E Coverage Ledger (`HMBackToNature-Recomp`)

Human-readable Manual Shelf mirror of `Dev\docs\tests\e2e_coverage.json` and `Dev\docs\tests\e2e_perf_history.json` ([Standard 02](../../../_DevBible/02_UNIT_TESTING.md), [Standard 16](../../../_DevBible/16_PROJECT_DOCUMENTATION.md)).

## Summary (`v0.4.0` Final `/e2e-qa` Sign-Off — Run `e2e-20261129-v040-optimized`)

| Total | Verified | Stale / Untested | Failed | Last Random Seed | Overdue Perf Checks | Host Load Band |
| :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `42` | `42` | `0` | `0` | `20261128` | `0` | `CLEAN` (`19–22%` CPU, `2%` GPU) |

> **Post-Optimize `/e2e-qa` Verification Summary (`0.3.4 -> 0.4.0-baseline -> 0.4.0`):**
> - **Stage 2 4-Drive Sandbox (`STAGE2_EXIT = 0`):** `12/12` sandbox checks passed in **`9.994s`** (`-48.1%` vs `19.271s` baseline), `hostDiffCount = 0`, GUI Setup Wizard (`v0.4.0`), `Portable.zip`, Missing-Media Gate (`ExitCode = 4`), `EADDRINUSE` probe (`port=64781, exit=4`), Warm restart **`2.73s`**, Release `--automation-port` fail-closed **`ExitCode = 2`**, `RETAIL_LEAK_COUNT = 0`.
> - **Live Gameplay Grand Tour (`LIVE_E2E_EXIT = 0`, 3 Launches):** `42/42` surfaces `VERIFIED`, `enableLiveSubTickExecution = true` clean across `OpenGL 3.3` (`143.1 FPS`, `8.86 ms` CPU, `-32.2%` vs baseline; `Test Q` `maxCpuMs` **`8.95 ms`**, `-42.3%` vs `15.5 ms` baseline), `ParallelCpu` (`92.65 FPS`, `12.5 ms` CPU, `-27.7%`), and `Vulkan` (`69.62 FPS`, `15.4 ms` CPU, `-28.4%`), `0` crashes, `0` `[SETTINGS_MIGRATED]` re-triggers across Session 2/3, `xaDrops = 0`, and both Session 2 & Session 3 `Diary 2` reload completed in **`2.72s`** (`< 5.0s`).

---

## Surface Inventory (`42 / 42 VERIFIED`)

### 1. Entrypoints & CLI / Installer Gates (`7 / 7 VERIFIED`)

| Surface ID | Route / Entrypoint | Selector / Flag | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `entry.default_launcher_discovery` | Default `data\rom\` launch | `MeadowValley-BackToEarth-SlateOne-04.exe` | `VERIFIED` | `0.4.0` | Cold `4.94s`, Warm `2.73s` |
| `entry.missing_media_gate` | Missing-Media Gate | `--verify` (empty `data\rom\`) | `VERIFIED` | `0.4.0` | Fails closed (`ExitCode = 4`) |
| `entry.release_automation_gate` | Release Automation Gate | `--automation-port 5199` | `VERIFIED` | `0.4.0` | Launcher & Setup `ExitCode = 2` |
| `entry.eaddrinuse_collision` | Occupied Loopback Port Probe | `Test-AutomationPortCollision` | `VERIFIED` | `0.4.0` | `port=64781 exit=4 graceful=True` |
| `entry.wizard_gui_install_uninstall` | Setup Wizard GUI | `Wizard_PrimaryButton` | `VERIFIED` | `0.4.0` | Profile switch, Details, Install, Uninstall |
| `entry.portable_zip_launch` | Portable.zip Standalone | `PortableGame\...exe` | `VERIFIED` | `0.4.0` | `.mcr` migration + runtime log clean |
| `entry.setup_full_install` | Setup Full Install | `--silent --profile full` | `VERIFIED` | `0.4.0` | `12/12` sandbox (`9.99s`), `hostDiffCount = 0` |

### 2. F1 Drawer Shell & Tabs (`7 / 7 VERIFIED`)

| Surface ID | Route / Tab | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ui.drawer.toggle_pill` | HUD Settings Pill | `Drawer_TogglePill` | `VERIFIED` | `0.4.0` | Toggles drawer cleanly |
| `ui.drawer.close_button` | Drawer Close | `Drawer_CloseButton` | `VERIFIED` | `0.4.0` | Closes drawer cleanly |
| `tab.video` | Video Tab | `Tab_Video` | `VERIFIED` | `0.4.0` | Backends, FPS, VSync, HD Packs, Aspect |
| `tab.controls` | Controls Tab | `Tab_Controls` | `VERIFIED` | `0.4.0` | All 5 module options visible & clickable |
| `tab.keybinds` | Keybinds Tab | `Controls_CustomizeKeybinds` | `VERIFIED` | `0.4.0` | Modern / Global 1:1 / Game 1:1 |
| `tab.system` | System Tab | `Tab_System` | `VERIFIED` | `0.4.0` | Fast-Forward, Cutscene Skip |
| `tab.disc_media` | Disc Tab | `Tab_DiscMedia` | `VERIFIED` | `0.4.0` | `Disc_ChangeDisc` + `Disc_ChangeModule` verified |

### 3. Video Controls & Backends (`9 / 9 VERIFIED`)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.video.backend_opengl` | OpenGL 3.3 Core | `Video_BackendOpenGl` | `VERIFIED` | `0.4.0` | `143.1 FPS` sub-tick, `8.86 ms` CPU (`-32.2%`) |
| `ctrl.video.backend_parallel_cpu` | Parallel CPU (`16` workers) | `Video_BackendParallelCpu` | `VERIFIED` | `0.4.0` | Live hot-swap `92.65 FPS`, `12.5 ms` CPU (`-27.7%`) |
| `ctrl.video.backend_vulkan` | Vulkan Hardware | `Video_BackendVulkan` | `VERIFIED` | `0.4.0` | Live hot-swap `69.62 FPS`, `15.4 ms` CPU (`-28.4%`) |
| `ctrl.video.fps_mode_original_30` | `30 FPS` + SPU WAV | `Video_TargetFps_30` | `VERIFIED` | `0.4.0` | `30.02 FPS` + `44.1 kHz` WAV (`rms=2260.8`) |
| `ctrl.video.fps_enhanced_120` | `120 FPS` Enhanced | `Video_TargetFps_120` | `VERIFIED` | `0.4.0` | `121.04 FPS` verified |
| `ctrl.video.fps_enhanced_max` | `Max FPS` + SPU WAV | `Video_TargetFps_Max` | `VERIFIED` | `0.4.0` | `544.87 FPS`, `2.14 ms` CPU, `xaDrops = 0` |
| `ctrl.video.vsync_toggle` | VSync Toggle | `Video_ToggleVsync` | `VERIFIED` | `0.4.0` | Disables for `> 60 FPS` and restores |
| `ctrl.video.hdpacks_toggle` | `<dataDir>\hdpacks\` | `Video_ToggleHdPacks` | `VERIFIED` | `0.4.0` | Logs `HD texture packs enabled (entries=1)` |
| `ctrl.video.aspect_ratio_cycle` | Aspect Mode Cycle | `Video_AspectRatio` | `VERIFIED` | `0.4.0` | Persists `horPlus16By9` |

### 4. Controls, Keybinds, System QoL & Gameplay Modes (`19 / 19 VERIFIED`)

| Surface ID | Feature / Mode | Selector | Status | Last Verified | Notes |
| :--- | :--- | :--- | :---: | :--- | :--- |
| `ctrl.controls.dpad_mode_options` | Controller D-Pad Mode | `Controls_Opt_controllerDpadMode_*` | `VERIFIED` | `0.4.0` | `quickActions` / `dpadWalkStickRun` |
| `ctrl.controls.isometric_move_mode` | Isometric Movement | `Controls_Opt_isometricMoveMode_*` | `VERIFIED` | `0.4.0` | `cropGrid` / `screenSpace` |
| `ctrl.controls.indoor_width_clamp` | Indoor Room Clamp (`320 px`) | `Controls_Opt_indoorWidthClampPx_320` | `VERIFIED` | `0.4.0` | Visible & wired in `Tab_Controls` |
| `ctrl.controls.hud_pinned_4by3` | Pin HUD to 4:3 | `Controls_Opt_isHudPinned4By3_true` | `VERIFIED` | `0.4.0` | Visible & wired in `Tab_Controls` |
| `ctrl.controls.suppress_480i_smoothing` | 480i Smooth Guard | `Controls_Opt_shouldSuppress480iSmoothing_true` | `VERIFIED` | `0.4.0` | Visible & wired in `Tab_Controls` |
| `ctrl.keybinds.tier_modern` | Keybinds Modern PC | `Keybinds_Tier_Modern` | `VERIFIED` | `0.4.0` | `Keybinds_Modern_moveLeft_Pad` verified |
| `ctrl.keybinds.tier_global_lt_clear` | Global 1:1 `LT` + Clear | `Keybinds_Tier_Global` | `VERIFIED` | `0.4.0` | Captures `2016` (`LT`) & clears to `0` |
| `ctrl.keybinds.tier_game_del_clear` | Game 1:1 `Del` Clear | `Keybinds_Tier_Game` | `VERIFIED` | `0.4.0` | Captures `2004` (`North`) & clears via `Del` |
| `ctrl.keybinds.reset` | Keybinds Reset | `Keybinds_Reset` | `VERIFIED` | `0.4.0` | Restores defaults cleanly |
| `ctrl.system.fast_forward_f6` | Fast-Forward (`3x`) | `System_ToggleFastForward` / `System_FastForward3x` | `VERIFIED` | `0.4.0` | `[FF 3x]` (`cfDelta = 255`, `xaDrops = 0`) |
| `ctrl.system.cutscene_skip_f7` | Cutscene Skip (`ISkipCutsceneHook`) | `System_SkipCutscene` | `VERIFIED` | `0.4.0` | Skips intro; protects Title Menu & free-roam |
| `ctrl.system.quicksave_quickload` | `F5`/`F9` QuickSave+QuickLoad | `key:F5` / `key:F9` | `VERIFIED` | `0.4.0` | Non-black VRAM (`66.65` luma), `maxCpuMs = 8.95 ms`, `xaDrops = 0` |
| `ctrl.system.cross_restart_persistence` | Cross-Restart Warm Launch | `Start-RestartedAutomationPlayer` | `VERIFIED` | `0.4.0` | Session 2 `2.72s`, Session 3 `2.72s`, `0` `[SETTINGS_MIGRATED]` |
| `mode.title_menu_navigation` | Title Menu Navigation (`Test A`) | `pad:dpad_left` / `pad:lstick` | `VERIFIED` | `0.4.0` | `0` `PadSelect` leak |
| `mode.diary_continue_load` | Continue -> Diary 1 (`Test D`) | `Enter-FarmhouseContinueSlot` | `VERIFIED` | `0.4.0` | Loads cleanly into `ov = 0x0E` |
| `mode.farmhouse_movement_and_rucksack` | Free-Roam + Rucksack (`Test E`) | Stick / D-Pad / WASD / Modal | `VERIFIED` | `0.4.0` | Non-zero XZ deltas + `0x18000000` modal |
| `mode.smart_isometric_indoor_clamp` | Indoor `<= 320 px` `4:3` Clamp | `SmartIsometricViewportPolicy` | `VERIFIED` | `0.4.0` | `horPlus16By9` clamped to `4:3` (`105.33` luma, `98.63%` non-black) |
| `mode.stability_burst_600f` | `>= 600`-Frame Burst (`Test F`) | `Wait-TelemetryCondition` | `VERIFIED` | `0.4.0` | `+608` CPU frames, `0` crashes, `xaDrops = 0` |
| `mode.bedside_diary_save_reload` | Bedside `Diary 2` Save+Reload (`Test G`) | `Invoke-CrossRestartDiarySaveAndReloadSuite` | `VERIFIED` | `0.4.0` | Save (`slot_count = 2`, checksums OK) + Session 3 reload (`2.72s`, `ov = 0xE`) |
