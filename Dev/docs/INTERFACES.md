# HMBackToNature-Recomp — Interfaces, Manifests & BYO-Media Checksums

**Version:** `0.1.1` (`2026-11-14` `R2` Clean-Room Playable Catch-Up Module) · **Contract Assembly:** `reStation.Contracts` (`IReStationModuleManifest`, `IModuleInputProfileProvider`, `IOverlayRecompModule`, `ISubTickFrameHook`)

## 1. `Dev\module.recomp.json` Contract (`ReStationModuleManifest`)
[`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) implements `reStation.Contracts.ReStationModuleManifest` (camelCase Standard 18 JSON):
- **`moduleId`:** `"hmbacktonature-recomp"` | **`version`:** `"0.1.1"` | **`platformId`:** `"ps1"` | **`serialNumber`:** `"SLUS-01115"`
- **`engineId`:** `"reStation"` | **`engineVersion`:** `"0.1.5"` *(bootstrap `reEngine v0.1.3` + `reStation v0.1.5`)* | **`compatibleEngineTrack`:** `"0.1.x"`
- **`preloadRomDir`:** `"data/rom"` *(gitignored BYO retail disc preload folder preserved across upgrades)*
- **`entryAssembly`:** `"HMBackToNatureRecomp.recomp.dll"` | **`moduleTypeName`:** `"HMBackToNatureRecomp.Module.HMBackToNatureGameModule"` | **`defaultBootExecutable`:** `"SLUS_011.15"`
- **`defaultFramerateMode`:** `"lockedCap"` *(timing patches: `slus-01115-locked-cap` `60.0` default ON, `slus-01115-subtick-interpolation` `120.0` unlocked opt-in)*

## 2. 3-Tier Controls & `"Harvest Moon Modern PC"` Profile (`IModuleInputProfileProvider`)
Implemented by [`Slus01115InputProfile`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs) (`ProfileDisplayName = "Harvest Moon Modern PC"`):
- **Live Context Predicate (`IsGameplayContextActive(IReStationCpu)`):** Returns `true` only when `ActiveOverlayIdAddr` (`0x8005E39C`) is `2` with `SubmodeStateAddr` (`0x80070CC0`) `== 0`, OR `activeOverlayId == 6` with `submodeState` in `{0, 4}`, AND `DialogueActiveAddr` (`0x8005E4B4`), `HudInventoryStateAddr` (`0x8012D52C`), `ShopMenuStateAddr` (`0x8012D79C`), `Part11UiStateAddr` (`0x80126FE0`), `Part11MapUiModalAddr` (`0x80128420` `u16`), `Part11UiMenuModeAddr` (`0x801273DC`), and lock bit `0x20000000U` of `PlayerStatusFlagsAddr` (`0x80071A6C`) are all `0`.
- **16 Rebindable Actions (`Label.Length <= 13`, exact `reStation` wire-order `PsxPadButton` bitmasks):**

| Action ID | Label | Default Bind (SDL / Mouse) | Gameplay Mask | Menu Mask | PS1 Pad Mapping |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `toolAction` | `Tool / Action` | `1001` (`LClick`) | `0x8000` | `0x4000` | `Square` (Free-Roam) / `Cross` (Menu) |
| `interactTalk` | `Interact/Talk` | `44` (`Space`) | `0x4000` | `0x4000` | `Cross` |
| `runCancel` | `Run / Cancel` | `1002` (`RClick`) | `0x2000` | `0x2000` | `Circle` |
| `whistleHorse` | `Whistle Horse` | `21` (`R`) | `0x1000` | `0x1000` | `Triangle` |
| `toolPrev` | `Tool Prev` | `20` (`Q`) | `0x0400` | `0x0400` | `L1` |
| `toolNext` | `Tool Next` | `8` (`E`) | `0x0800` | `0x0800` | `R1` |
| `dogWhistle` | `Dog Whistle` | `29` (`Z`) | `0x0100` | `0x0100` | `L2` |
| `showMap` | `Show Map` | `6` (`C`) | `0x0200` | `0x0200` | `R2` |
| `moveUp` | `Move Up` | `26` (`W`) | `0x0010` | `0x0010` | `D-Pad Up` |
| `moveDown` | `Move Down` | `22` (`S`) | `0x0040` | `0x0040` | `D-Pad Down` |
| `moveLeft` | `Move Left` | `4` (`A`) | `0x0080` | `0x0080` | `D-Pad Left` |
| `moveRight` | `Move Right` | `7` (`D`) | `0x0020` | `0x0020` | `D-Pad Right` |
| `statusMenu` | `Status Menu` | `40` (`Enter`) | `0x0008` | `0x0008` | `Start` |
| `farmMap` | `Farm Map` | `43` (`Tab`) | `0x0001` | `0x0001` | `Select` |
| `quickSave` | `Quick Save` | `62` (`F5`) | `0x0000` | `0x0000` | Host Quick Save (`RST1+RSTX`) |
| `quickLoad` | `Quick Load` | `66` (`F9`) | `0x0000` | `0x0000` | Host Quick Load (`RST1+RSTX`) |

## 3. `"OVLY"` (`"HMOV"` v1) Save-State Chunk & `SettingsMigrator` Schema
- **`DualSlotOverlayChunkCodec` (`24` bytes, LE):** `0..3` magic `0x564F4D48` (`"HMOV"`), `4..5` version (`1`), `6` `ActiveGameOverlayId`, `7` slot flags (`0x01` Slot A, `0x02` Slot B), `8..11` Slot A `ExeId` (`-1` if unloaded), `12` Slot A `OverlayId`, `13..15` reserved (`0`), `16..19` Slot B `ExeId` (`-1` if unloaded), `20` Slot B `OverlayId`, `21..23` reserved (`0`). Fails closed on truncated payloads, bad magic, mismatched slot role (`"A"`/`"Slot A"`, `"B"`/`"Slot B"`), or mismatched overlay ID.
- **`SettingsMigrator` (`schemaVersion: 1`):** Enforces `useGlobalFormatRules = true`, upgrades legacy aliases (`widescreen16By9`, `pgxpEnabled`, `fullscreen`, `controlMode` string/int, `frameRateMode` string/int) with timestamped `.bak.json` backups under `config_history\`, and preserves `inputProfileMode` (`globalController`, `perGameController`, `perGameModern`) and `modernActionBindings`.

## 4. Launcher & Installer CLI Contract (`{0, 1, 2, 3, 4, 130}`)
- **Launcher (`HMBackToNatureRecomp.exe`):** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--install-reengine`, `--module`, `--disc`, `--preload-media`, `--verify`, `--data-dir`, `--config`, `--log-dir`, `--input-script`, `--fixture`, `--dump-screenshot`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--visible-test`, `--test-mode`, `--headless`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `-h|--help`, `--version`. Exit codes: `0` success/help/version, `1` fatal error, `2` bad CLI usage, `3` `SandboxEnvironment` containment violation, `4` missing module/engine/BYO media, `130` cancelled (`SIGINT` / `CancellationToken`).
- **Installer (`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`):** `--install-dir`/`--dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--test-mode`, `--visible-test`, `--headless`, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--reengine-dir`, `--screenshot-out`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version` (`AllowAutoStart = false`; preserves `data\rom\` and `saves\`).

## 5. Verified Retail `SLUS-01115` `requiredDiscChecksums` & Certification Fixtures
Zero copyrighted bytes ship with this repository. `reStation` + `Foundation.Retro` enforce these `8` required ISO-9660 entries plus `1` optional PS1 System Area entry (`license_data.dat`, `isRequired: false` for `.cue`/`.bin`/`.iso` extraction; SHA-256 + byte size verified whenever present) against [`Dev/assets/byo_media_sha256.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/byo_media_sha256.json):

| Relative Path | Bytes | Required in ISO | Expected SHA-256 |
| :--- | ---: | :---: | :--- |
| `SYSTEM.CNF` | `69` | Yes | `a35823aeec31790d68e384429a5582300c73ec2ee822e7cf64cb29ec1c799ef2` |
| `SLUS_011.15` | `323,584` | Yes | `34e3b35dcd3fb1cd9a7d4813b8a9ef987915826e3d436f1908ecbe2d4fdf1444` |
| `A_FILE.HDT` | `132` | Yes | `0cae44d6bdb29e078a182d7cd9a780c21e35dc54f55eb94c2d9ea8deb20c82dd` |
| `A_FILE.BIN` | `133,935,104` | Yes | `612f9ac8279a364c2fdd19cb75e63df2e892a6f52b6f1d8081ea8560b18decd4` |
| `STR/01.XA` | `16,875,264` | Yes | `e4c2c8919c0aa0c47e5b996d797c5773705b2ee021b480a8de36607443a18a5a` |
| `STR/02.XA` | `915,712` | Yes | `a6ece81053877ad25a4afb567b7a8e80aafe4ca6dc4aefd77b40acc86487e58a` |
| `STR/03.XA` | `710,144` | Yes | `9b954b63b24febc935532e5051a083bd5b7d16bde0e50afc0cd47367a9fb1c58` |
| `STR/04.XA` | `2,597,632` | Yes | `292aedfb029ed7966c342144efa76cef86054a3a0cbbc67ddfbe1055675d3c84` |
| `license_data.dat` | `28,032` | Optional (System Area `0..11`) | `6f76a9947cfacfca9ccffc68953de17a1e17bc0f4e72b35b8b11938b41b174b5` |

- **Baseline `4` Fixtures (`Dev\module.recomp.json`):** `boot_title`, `farm_turnip_field`, `town_dual_slot_transition`, `part9_vab_xa_audio` (real-disc `.rss` fixtures live strictly gitignored in `Sandbox\data\fixtures\`).
- **Scheduled Standard 18 `/define` Schema Gates (`Gate 1`):** `v0.2.0` (`bringup.profile.json`, exit codes `4..6`, `supportedEngineTracks`), `v0.3.0` (`aspectRatioMode`, `hdpacks`), `v0.4.0` (`isRumbleEnabled`, dual `.mcr`), `v2.0.0` (`recomp-achievements`).
