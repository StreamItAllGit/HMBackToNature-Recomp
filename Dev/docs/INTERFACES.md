# Interfaces & Contracts — MeadowValley BackToEarth (SlateOne) 04 Recomp

- **Last Updated:** `2026-11-19` *(Implemented `v0.3.3` -> `v2.0.0` Summit)*
- **Primary Architecture Doc:** [`ARCHITECTURE.md`](ARCHITECTURE.md)
- **SDK Pins (`Dev/lib/sdk-manifest.json`):** `Foundation v0.5.0` · `reEngine v0.3.0` · `reSlate v0.3.0-hf.3`

---

## 1. Clean-Room Manifest & Recipe Contracts (`v0.3.3` Implemented)

| Artifact | Shipped `v0.3.3` Specification | Constraints & Validation |
| :--- | :--- | :--- |
| `Dev/module.recomp.json` & `Manifests/module.recomp.json` | `moduleId: "meadowvalley-backtoearth-slateone-04"`, `title/displayName: "MeadowValley BackToEarth (SlateOne) 04"`, `version: "0.3.3"`, `engineId: "reSlate"`, `engineVersion: "0.3.0"`, `compatibleEngineTrack: "0.3.x"`, `supportedEngineTracks: ["0.3.x"]`, `entryAssembly: "MeadowValley-BackToEarth-SlateOne-04.recomp.dll"`, `moduleTypeName: "HMBackToNatureRecomp.Module.HMBackToNatureGameModule"`, `preloadRomDir: "data/rom"` | Byte-identical across root `Dev\` and embedded `Manifests\` (enforced by unit test) |
| [`Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json`](../src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) | Derived from `MeadowValley-BackToEarth-SlateOne-04.decomp` (`v0.2.1`); `14` modules, `4,334` unique sorted entry addresses incl. `0x8002C5B8`, `moduleId: "meadowvalley-backtoearth-slateone-04"`, `generatedCacheAssemblyName: "meadowvalley-backtoearth-slateone-04.Generated.dll"`, `sleighSpecId: "MIPS:LE:32:R3000A_GTE"` | Zero retail bytes / `*.g.cs` |
| [`Dev/decomp.manifest.json`](../decomp.manifest.json) | `appId: "meadowvalley-backtoearth-slateone-04"`, `version: "0.3.3"`, `upstreamResearchPath: "HarvestMoonBackToNature-PlayStation"`, `goalRecompTier: "R5"`, `d4ParityTier: "D4a"`, `metrics.readableFiles: 52` | Read-only Tier R reference |
| [`Dev/app.manifest.json`](../app.manifest.json) | `appId: "meadowvalley-backtoearth-slateone-04"`, `version: "0.3.3"`, `activeMilestone: "0.3.3"`, `sdkVersion: "0.5.0"`, `engineId: "reSlate"`, `engineVersion: "0.3.0"`, `reEngineVersion: "0.3.0"`, `compatibleEngineTrack: "0.3.x"`, `supportedEngineTracks: ["0.3.x"]`, `umbrellaSubpath: "StreamItAll\\reEngine\\games\\MeadowValley-BackToEarth-SlateOne-04"` | Audited via `enforce_fleet.ps1` |
| [`Dev/src/HMBackToNatureRecomp.Installer/installer.manifest.json`](../src/HMBackToNatureRecomp.Installer/installer.manifest.json) | `schemaVersion: 2`, `manifestType: "installer-manifest"`, `version: "0.3.3"`, `allowAutoStart: false`, `allowLegacyMigration: true`, `layoutMode: "single-line"`, `supportedProfiles: ["lightweight", "full"]`, `secondaryPickers: ["--reengine-dir"]` (`%LOCALAPPDATA%\Programs\StreamItAll\reEngine`) | `InstallerPathResolver` suite-first + Wizard auto-sort + misnested self-heal |
| [`Dev/assets/byo_media_sha256.json`](../assets/byo_media_sha256.json) | `8` required ISO entries + optional `license_data.dat` (`28,032` B) | Matches `standalone_integrity.json` |

---

## 2. Module Entry Interfaces (`HMBackToNatureGameModule`)

Implements `IRecompGameModule`, `IModuleInputProfileProvider` (+ `ControlOptions` in `v0.3.0`), `INativeGameActionHook`, `IRecompWidescreenProvider`, `IRecompQuickSaveProvider`, and `IDisposable`:
- **Overlay QuickSave Chunk:** `"OVLY"` (`DualSlotOverlayChunkCodec`, `"HMOV"` v1) captured/restored inside `"RST1"`+`"RSTX"` save-states alongside `reSlate v0.3.0` `"MCD2"` memory-card chunks.
- **`.text`-Scoped Overlay Adapter (`v0.3.0` / `v0.3.3`):** `TextScopedOverlayModuleAdapter : ITextScopedOverlayRecompModule, IRecompCompiledEntryLookup` constrains both legacy `LoadRamAddress`/`ContentSizeBytes`/`ContentSha256Hex` and `VerifiedTextStart`/`VerifiedTextSizeBytes`/`TextSha256Hex` strictly to immutable `.text` segments so writable overlay `.data`/`.bss` never invalidates `OVL_part11` AOT residency.
- **Widescreen Provider:** Returns `false` in `v0.2.0–v0.3.x` (`4:3` default framing); `v0.4.0` enables Smart Isometric `16:9` / `21:9` (`<= 320 px` room clamp, `4:3` HUD pin).
- **Gameplay Context, VSync, Cadence & Native Action Hook:** `Slus01115InputProfile.IsGameplayContextActive(IReStationCpu)` (and `Slus01115CadenceHelper.IsNonGameplayOrTransition`) gates Free-Roam against `ActiveOverlayIdAddr = 0x8005E39C` (Part 11 gameplay overlay IDs `0x02, 0x06, 0x0E, 0x0F, 0x13, 0x14`) + `SubmodeStateAddr = 0x80070CC0` (`0, 2, 4`, rejecting `1` `"area-loading"`), and rejects modal UI via `DialogueActiveAddr = 0x8006C904` (`Read8`, `g_core_submode_state`: `0` = idle, `1..6` = dialogue window open/closing), `CoreEngineFlags0Addr = 0x8006C844 & 0x18000000` (`CoreEngineUiModalMask`, `g_core_engine_flags0` modal transition/UI bitmask), `HudInventoryStateAddr = 0x8012D52C`, `ShopMenuStateAddr = 0x8012D79C`, `Part11UiStateAddr = 0x80126FE0`, `Part11MapUiModalAddr = 0x80128420`, and `Part11UiMenuModeAddr = 0x801273DC` (noting `PlayerStatusFlagsAddr = 0x80071A6C` bit `0x20000000` is a free-roam action animation substate, NOT modal UI). `v0.3.1` adds `Slus01115VSyncHelper` (`0x80032CFC` vs `0x800575D4`) & Title phase `6 -> 7` release latch; `v0.3.2` adds `< 64`-cycle VBlank remainder guard + `ArgumentException` fallback, `Slus01115CadenceHelper` (`MaxSubFramesPerTick = 8`, `TargetFps <= 0 -> Max`), `Slus01115SubTickHook.EnableLiveSubTickExecution = false`, and `Slus01115NativeActionHook` consuming `NativeGameActionContext` masks (`GamepadButtonsMask`, `KbmMoveMask`, `ControllerDpadClaimedByNonMoveMask`); `v0.3.3` aligns `cpuEx.Pc` (`VSyncWaitPc` -> `R[31]`) inside `Slus01115VSyncHelper.TryInterceptVSyncWait` and bundles `reSlate v0.3.0-hf.3` (`CdlGetlocP` `0x11` fix, OpenGL `_vramFbo` QuickSave/hot-swap readback, `MipsLifter` loop/call `MidEntries`, `104/104` Release & Debug unit tests passing, `0` warnings).

---

## 3. Configuration (`data\config\settings.json`) & `Schema B` (`21` IDs / `15` UI Rows)

`SettingsMigrator` (upgraded to `SettingsMigrationHelper.CanonicalRelativePath` = `"config/settings.json"` in `v0.3.0`, preserving flat `<dataDir>\settings.json` non-destructively and aliasing legacy `appId: "hmbacktonature-recomp"`):

| Setting Key | Baseline Default | Notes & Future Gates |
| :--- | :--- | :--- |
| `schemaVersion` | `2` | Auto-migrated with `.bak.json` backup in `data\config_history\` |
| `useGlobalFormatRules` | `true` | Standard global keybind drawer & format sync |
| `isWidescreen16By9` | `false` | `4:3` safe default (`v0.2.0–v0.3.0`); superseded by `aspectRatioMode` in `v0.4.0` |
| `frameRateMode` | `"original"` | `"original"` (`TargetFps=30` decimation + `60 Hz` SPU) vs `"enhanced"` (`60–240+ Hz`) |
| `controllerDpadMode` | `"quickActions"` | `"quickActions"` \| `"dpadWalkStickRun"` \| `"stickWalkDpadRun"` (`ControlOptions` in `v0.3.0`) |
| `isometricMoveMode` | `"cropGrid"` | `"cropGrid"` \| `"screenSpace"` (`ControlOptions` in `v0.3.0`) |
| `modernActionBindings` / `modernControllerBindings` / `keyBindings.controllerBindings` | `21` IDs (`15` UI rows) + `1:1` Gamepad | KBM `[1st, 2nd, 3rd]` (`4..511`, mouse/wheel `1001..1007`), Modern Gamepad (`2001..2032`, `move*` defaults `DPadUp..DPadRight`, `map` `[Back, Touchpad]`, `journal` `[R3]`, `callMount`/`callCompanion` `[]`), and nested `keyBindings.controllerBindings` (`2001..2032` or `0` cleared) across `Global 1:1` and `Game 1:1` |

### Data Dictionary (`/define`) Gates Before Coding Future Milestones
*(Per `18_DATA_DICTIONARY.md` & `19_SETTINGS.md`: existing `SettingsMigrator` holds `26` keys — once `v0.4.0`/`v0.5.0` keys push total `settings.json` keys `> 30`, split domains with `>= 5` cohesive keys cleanly into `data\config\settings.<domain>.json`; never use deprecated `isR4PromotionReady` or `.snowpak`.)*
- **Before `v0.3.0` Coding:** Registered `allowLegacyMigration` (`boolean`) and `secondaryPickers` (`object[]`) in Standard 18 Data Dictionary via `/define` (`legacyModuleIds` kept internal to `Slus01115ModuleConstants`).
- **Before `v0.4.0` Coding (`reSlate v0.3.1` + Module):** Register `isHdTexturePackEnabled` (`boolean`), `clutSha256Hex` (`string`), `rectSha256Hex` (`string`), `texPage` (`integer`, if serialized), `aspectRatioMode` (`"4:3"|"16:9"|"21:9"|"auto"`), `indoorWidthClampPx` (`integer`, default `320`), `isHudPinned4By3` (`boolean`), `shouldSuppress480iSmoothing` (`boolean`), plus any Fast-Forward / Cutscene Skip configuration keys (`reEngine.Host` / `reSlate v0.3.1`).
- **Before `v0.5.0` Coding:** Register `isRumbleEnabled` (`boolean`), `rumbleIntensityPercent` (`number`), `analogDeadzonePercent` (`number`) (plus optional save/memcard paths if stored in JSON).
- **Before `v2.0.0` Coding:** Add `"recomp-achievements"` to `manifestType` enum and register `achievementId`, `achievementPoints`, `unlockedAtUtc`, `triggerCondition`, `isHiddenAchievement`.

---

## 4. Launcher, Installer CLI, Exit Codes & Certification Fixtures

### Launcher (`MeadowValley-BackToEarth-SlateOne-04.exe`, migrated from `HMBackToNatureRecomp.exe`)
- **CLI Flags:** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--module`, `--profile <lightweight|full|json>`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--disc`, `--preload-media`, `--execution-tier <staticAotOnly|aotWithJitFallback|aotWithThreadedIr|jitBringup|interpreterOracle>`, `--jit-bringup`, `--force-zero-rwx`, `--backend <opengl|vulkan|parallelCpu|software>`, `--require-backend` (`v0.3.0` forwarder), `--save-dir` (`v0.3.0` forwarder / `v0.5.0` delegation), `--scale`, `--fps-mode`, `--target-fps`, `--vsync`/`--no-vsync`, `--frames`, `--data-dir`, `--config`, `--log-dir`, `--port`, `--tray-only`, `--dry-run`, `--verify`, `--doctor` (`v0.3.0`), `--fixture` / `--dump-audio` / `--dump-screenshot` (`v0.3.0`), `--open-settings`, `--enable-logs`, `--show-fps`, `--wait`, `-v|--version`, `-h|--help`. (`--automation-port`/`--automation-token` Debug/Test only, automatically waited via `ShouldWaitForPlayerExit`; `--dump-ui-preview` retired in `v0.3.0`.)

### Installer (`*-Setup-v<Ver>-win-x64.exe`, `AllowAutoStart = false`)
- **CLI Flags:** `--install-dir`/`--dir`, `--profile <lightweight|full>`, `--reengine-dir`, `--suite-dir`, `--engine-dir`, `--silent`, `--verify`, `--uninstall` *(synchronous in-place uninstall via `StandardInstallerHost.Run` + `RemoveReadyMarkerIfPresent`)*, `--purge-data`, `--dry-run`, `--data-dir`, `--config`, `--log-dir`, `--skip-bootstrap`, `-h|--help`, `-v|--version` (`--automation-port`/`--automation-token` strictly Debug/Test-only).
- **canonical 7-File `Releases\` Bundle (`v0.3.0+`):** `*-Setup-v<Ver>-win-x64.exe`, `*-v<Ver>-win-x64-Portable.zip` (zero Setup EXE inside), `README.md` (compiled from `USER_GUIDE.md`), `FEATURES.md`, `RELEASE_NOTES.md`, `CHANGELOG.md`, and `SHA256SUMS.txt`.

### Exit Codes
`0` Success / Help / Version · `1` General runtime or `--verify` fault · `2` Bad CLI usage / disallowed `Release` `--automation-port` · `3` Fail-closed `AppEnvironment` / `InstallerRuntimeContext` containment violation · `4` Missing engine/module or `SLUS-01115` media/SHA mismatch · `5` `--jit-bringup` assert/spin watchdog · `6` Unavailable or `v0.4.0`-deferred `--require-backend` (`vulkan`/`parallelCpu`) · `130` User cancelled (`SIGINT`).

### Tri-Backend Certification Fixtures (`v0.5.0` Enhanced RC -> `v1.0.0` Confirmed Gold)

| # | Fixture ID | Empirical Target & Numeric Gate (`opengl`, `vulkan`, `parallelCpu`) |
| :---: | :--- | :--- |
| 1 | `boot_title` | `9/9` disc digest checks, `0` fallbacks at `0x8002C5B8`, `480i` smoothing inhibit, steady `30`/`60 Hz` cadence |
| 2 | `new_game_mayor_intro` | Opening dialogue, house interior (`<= 320 px` clamp, `0` void bleed), naming screen & single-edge input |
| 3 | `farm_turnip_field` | Spring Day 1 crops/stamina/hydration, `0x0E` sprites, `p11_animl` (`x >= 0x140`) protection, `D4b` parity |
| 4 | `town_dual_slot_transition` | Mineral Town `Slot A` (`Part 11`) + co-resident `Slot B` (`Part 15/30`) transitions (`< 2 ms` stall, `jit=0`) |
| 5 | `part9_vab_xa_audio` | `39` VABp / `36` SEQ + `STR/01..04.XA` stereo + `0x180..0x1AA` XA fade attenuation (`0` underruns) |
| 6 | `festival_horse_race_and_cooking` | High-entity `Slot B` swaps, timer parity, `360°` analog deadzone (`0x5C..0xA4`) & `0x42–0x4D` rumble |
| 7 | `mine_waterfall_and_hot_spring` | Isometric `16:9`/`21:9` cull widening + GPU `StoreImage`/`MoveImage`/`GP0(E6h)`/`ABR` parity |
| 8 | `memcard_dual_slot_save_load` | Multi-block `BASLUS-01115` `.mcr` save/reload + Slot-1 `bu00:` / Slot-2 `bu10:` isolation + `"MCD2"`/`"OVLY"` |
| 9 | `wedding_and_family_milestone` | Event RNG/affection parity against `D4b` oracle & locked `4:3` dialogue HUD |
| 10 | `year3_evaluation_and_credits` | Year-3 Spring evaluation score, credits roll, `Party Picture` flag, `isPureStaticReady = true`, `0` leaks |
