# Interfaces & Contracts — HMBackToNature-Recomp

- **Last Updated:** `2026-11-15` (`v0.2.0-hf.1`)
- **Primary Architecture Doc:** [`ARCHITECTURE.md`](ARCHITECTURE.md)
- **SDK Pins (`Dev/lib/sdk-manifest.json`):** `Foundation v0.4.1-hf.1` · `reEngine v0.2.1-hf.1` · `reStation v0.2.7`

---

## 1. Clean-Room Manifest & Recipe Contracts

| Artifact | Purpose | Required Keys / Constraints |
| :--- | :--- | :--- |
| [`Dev/module.recomp.json`](../module.recomp.json) | `ReStationModuleManifest` entry metadata | `moduleId: "hmbacktonature-recomp"`, `version: "0.2.0-hf.1"`, `engineId: "reStation"`, `engineVersion: "0.2.7"`, `compatibleEngineTrack: "0.2.x"`, `preloadRomDir: "data/rom"`, `aotRecipe: "aot-recipe.json"` |
| [`Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json`](../src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) | Clean-room static lift recipe (`14` modules, `3,811` entry addresses) | Resident `Slus01115` (`ExeId = 0`, `loadAddress = 0x80010000`, `textSizeBytes = 0x4E800` / `0x80010000..0x8005E800`, `1,682` entry addresses across `0x80011270..0x80048AE4`, incl. `0x80026CF0`) + `13` overlays (`ExeId = 1..13`), zero retail bytes or `*.g.cs` |
| [`Dev/decomp.manifest.json`](../decomp.manifest.json) | Tier R research linkage & execution mode | `decompSchemaVersion: "1.0.0"`, `platformId: "ps1"`, `goalDecompTier: "D5"`, `targetDecompTier: "D4"`, `executionTierMode: "aotWithJitFallback"`, `aotRecipe: "src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json"` |
| [`Dev/app.manifest.json`](../app.manifest.json) | Application packaging metadata | `appId: "hmbacktonature-recomp"`, `sdkVersion: "0.4.1-hf.1"`, `version: "0.2.0-hf.1"`, `engineVersion: "0.2.7"`, `reEngineVersion: "0.2.1-hf.1"` |
| [`Dev/assets/byo_media_sha256.json`](../assets/byo_media_sha256.json) | Local retail `SLUS-01115` validation table | `8` required ISO entries + optional `license_data.dat` (`28,032` B) |

---

## 2. Module Entry Interfaces (`HMBackToNatureGameModule`)

Implements `IRecompGameModule`, `IModuleInputProfileProvider`, `INativeGameActionHook`, `IRecompWidescreenProvider`, `IRecompQuickSaveProvider`, and `IDisposable`:

- **Overlay QuickSave Chunk:** Tag `"OVLY"` (`DualSlotOverlayChunkCodec`, `"HMOV"` v1) captured/restored via `IRecompQuickSaveProvider` (`CaptureQuickSaveChunks` / `OnQuickSaveLoaded`) inside `"RST1"`+`"RSTX"` save-state containers tracking `Slot A` (`0x800B7E20`) and `Slot B` (`0x8012DDE8`).
- **Widescreen Provider:** `IsActiveTrueWidescreenSupported(IRecompCpu/IReStationCpu)` returns `false` in `v0.2.0`, preserving `4:3` pillarbox framing until `v0.3.0` Smart Isometric clamping (`<= 320 px` indoor safety).
- **Gameplay Context Predicate (`IsGameplayContextActive`):** Reads `0x8005E39C` (`activeOverlayId`), `0x80070CC0` (`submodeState`), modal registers (`0x8005E4B4`, `0x8012D52C`, `0x8012D79C`, `0x80126FE0`, `0x80128420`, `0x801273DC`), and freeze flag `(0x80071A6C & 0x20000000U) == 0`.
- **Native Action Hook (`ApplyNativeActions`):** Routes `Schema B` active/pressed actions with `NativeGameActionContext` (`isometricMoveMode`, `controllerDpadMode`, left-stick axes, `!gameplay` `"PRESS START"` `0x0800` bridge for `SplashOverlayId = 0x01U` and `TitleOverlayId = 0x0DU` phases `2`/`6`/`0x1D`).

---

## 3. `Schema B` (`21` Atomic `actionId`s / `15` UI Rows) & `settings.json` v2

`SettingsMigrator` (`Dev/src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs`) upgrades `settings.json` to `schemaVersion: 2`:

| Setting Key | `v0.2.0` Default | Allowed Values / Notes |
| :--- | :--- | :--- |
| `schemaVersion` | `2` | Auto-migrated from `schemaVersion: 1` with timestamped `.bak.json` |
| `useGlobalFormatRules` | `true` | `Standard 09` global formatting rule synchronization |
| `isWidescreen16By9` | `false` | `4:3` pillarbox default (`v0.2.0`) |
| `frameRateMode` | `"original"` | First-launch / migration default (`"original"` vs `"enhanced"`) |
| `controllerDpadMode` | `"quickActions"` | `"quickActions"` \| `"dpadWalkStickRun"` \| `"stickWalkDpadRun"` |
| `isometricMoveMode` | `"cropGrid"` | `"cropGrid"` \| `"screenSpace"` |
| `modernActionBindings` | `21` action entries (`int[<= 3]`) | Keyboard codes `4..511` + mouse/wheel `1001..1007` |
| `modernControllerBindings` | `21` action entries (`int[<= 3]`) | Gamepad codes `2001..2032` |

---

## 4. Launcher & Installer CLI / Exit Code Contracts

- **Fail-Closed Isolation (`APP_ISOLATED_TEST=1`):** When `APP_ISOLATED_TEST=1`, both Launcher (`AppEnvironment.AssertPathContained`) and Installer (`InstallerRuntimeContext.IsSafeIsolatedInstallDirectory`) require explicit `--data-dir` (or safe isolated `--install-dir`) and reject path escapes with Exit `3`.
- **Launcher Flags (`HMBackToNatureRecomp.exe`):** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--module`, `--profile <lightweight|full|json>`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--disc`, `--preload-media`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--backend opengl|vulkan|parallelCpu|software`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`/`--no-vsync`, `--frames`, `--data-dir`, `--config`, `--log-dir`, `--port`, `--tray-only`, `--dry-run`, `--verify`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `--wait`, `-v|--version`, `-h|--help`.
- **Installer Flags (`HMBackToNatureRecomp-Setup-v0.2.0-hf.1-win-x64.exe`):** `--install-dir`/`--dir`, `--profile <lightweight|full>`, `--reengine-dir`, `--suite-dir`, `--engine-dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--dry-run`, `--data-dir`, `--config`, `--log-dir`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version` (`--profile` normalized case-insensitively; `AllowAutoStart = false`; default path `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\`).
- **Exit Codes:** `0` Success / Help / Version · `1` General runtime fault · `2` Invalid CLI arguments · `3` Fail-closed `AppEnvironment` / `InstallerRuntimeContext` containment violation · `4` Missing engine, module, or BYO `SLUS-01115` media · `5` `--jit-bringup` fail-fast / watchdog exit · `130` User cancelled (`SIGINT`).
