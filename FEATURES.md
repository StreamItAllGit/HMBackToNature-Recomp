# HMBackToNature-Recomp — Feature Map & Code Registry

**Version:** `0.2.0` (`2026-11-15` · Clean-Room `.recomp`, Local AOT & `Schema B` Controls) | **Architecture Target:** `R2` Complete $\rightarrow$ `R3` Pure Static Parity (`1.0.0`)

---

## 1. At-a-Glance Feature Summary

| Code | Feature | Status | Version Added | Primary Location | 1-Line Summary |
| :--- | :--- | :---: | :---: | :--- | :--- |
| `HMB-01` | **Clean-Room 6-Folder Project Layout** | `Live` | `v0.1.0` | `HMBackToNatureRecomp.slnx` | 6-folder `Tier A` workspace with Root Quartet, compact `AGENTS.md`, `active.state`, `MIT` `LICENSE`, and clean `.gitignore` (`**/data/rom/`). |
| `HMB-02` | **SHA-256 BYO-Media Verification Gate** | `Live` | `v0.1.0` | [byo_media_sha256.json](Dev/assets/byo_media_sha256.json) | Zero retail assets bundled; validates `8` required ISO-9660 `SLUS-01115` entries plus optional `license_data.dat` (`28,032` B) via SHA-256 + byte counts. |
| `HMB-03` | **`reStation` / `reEngine` Module Contract** | `Live` | `v0.1.0` | [module.recomp.json](Dev/module.recomp.json) | `ReStationModuleManifest` binding `moduleId: "hmbacktonature-recomp"`, `engineId: "reStation"`, `engineVersion: "0.2.2"`, track `0.2.x`, and `preloadRomDir: "data/rom"`. |
| `HMB-04` | **Clean-Room Branded Icon Suite** | `Live` | `v0.1.0` | `HMBackToNature-Recomp.ico` | Vector `.svg`, `.png`, and multi-size `.ico` sprout + farmland emblems shared by launcher and installer. |
| `HMB-05` | **Bidirectional `Tier R` `D4/S4` Link & 5-Root Workspace** | `Live` | `v0.1.0` | [decomp.manifest.json](Dev/decomp.manifest.json) | Stage 3 link (`R1` + `R2` verified) to `HarvestMoonBackToNature-PlayStation` (`3,828` total / `2,575` game funcs, `3,497` globals) + 5-root workspace. |
| `HMB-06` | **`SLUS_011.15` Boot, `A_FILE` Container & Assert Bypass** | `Live` | `v0.1.1` | [AFilePartitionTable.cs](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs) | Parses `132`-byte `A_FILE.HDT` (`33` offsets) across `32` `A_FILE.BIN` partitions (`133,935,104` B), mounts `SLUS_011.15`, and wires `0x800129e8` assert diagnostics. |
| `HMB-07` | **Dual-Slot `IOverlayRecompModule` Mapper (`Slot A` + `Slot B`)** | `Live` | `v0.1.1` | [DualSlotOverlayTracker.cs](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs) | Coordinates `11` Slot A overlays (`0x800B7E20`, Part 11) + co-resident Slot B (`0x8012DDE8`, Parts `15`/`30`) with `.text`-only SHA-256 spans, `56`-B `.bss` exclusion, and `"HMOV"` v1 `"OVLY"` chunks. |
| `HMB-08` | **Clean-Room `aot-recipe.json` & `<dataDir>\cache\` AOT (`14` Modules)** | `Live` | `v0.2.0` | [aot-recipe.json](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) | Eliminates `869` tracked `*.g.cs` files; registers `Slus01115` (`0x80010000..0x8004FFFF`) + `13` overlays for local `<dataDir>\cache\` AOT + collectible ALC loading. |
| `HMB-09` | **`0x0E` 5-Table Sprite Pack, VRAM Guard & `ISubTickFrameHook`** | `Live` | `v0.1.1` | [IsometricVramGuard.cs](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs) | Validates `0x0E` sprite headers (`Parts 14, 18, 20, 22, 24, 26`), tracks `480i` `GPUSTAT`, reads `0($gp)` VSync stride (`0x8005E274`), and guards read-only guest RAM during sub-tick passes. |
| `HMB-10` | **Part 9 `pBAV`/`pQES` & `STR/01..04.XA` Audio Inspector** | `Live` | `v0.1.1` | [Part9SoundbankInspector.cs](Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs) | Validates Part 9 VABp/SEQ headers, `2,336`-byte Mode 2 Form 2 `STR/01..04.XA` sectors (`0` Redbook CD-DA tracks), and SPU `0x180..0x1AA` XA fade attenuation. |
| `HMB-11` | **Modern PC `Schema B` (`21` IDs / `15` Rows), Launcher & 4-Pillar Setup** | `Live` | `v0.2.0` | [Slus01115InputProfile.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs) | `"Harvest Moon Modern PC"` `21` atomic `actionId`s (`15` UI rows, `"PRESS START"` bridge, `cropGrid`/`quickActions`, `4:3` default), `< 2 MB` launcher, signed `AllowAutoStart = false` setup, and `65/65` tests. |
| `HMB-12` | **RyuJIT Dual-Slot Epoch Acceleration, `--jit-bringup` & `"OVLY"` Saves** | `Live` | `v0.2.0` | [Slus01115MediaAndAotHelper.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs) | Collectible RyuJIT/AOT local cache, `--jit-bringup` (`ExitCode = 5` on `0x800129e8`), and live `"RSTX"` `"OVLY"` round-trips. |
| `HMB-13` | **`Vulkan` / `ParallelCpu`, Smart Isometric `16:9`/`21:9` & `60–240+ Hz`** | `Planned` | `v0.3.0` | `reStation v0.3.0` + `Video/` | `"vulkan"` (`ExitCode = 6`) + `1x` bit-exact `"parallelCpu"`, GL `StoreImage`/`MoveImage`/`GP0(E6h)`/`ABR`, `<= 320 px` indoor room clamp, `4:3` HUD, `480i` smoothing inhibit, and `60 Hz` XA fades. |
| `HMB-14` | **Clean-Room `<dataDir>\hdpacks\` Override Hook** | `Planned` | `v0.3.0` | `reStation.Core/Enhancements/` | Supports `(texPage, clutSha256Hex, rectSha256Hex)` HD texture/sprite replacement packs from `<dataDir>\hdpacks\` (`0` bundled assets; protects `p11_animl` dynamic sprites). |
| `HMB-15` | **`100%` Pure Static `R3` Overlays & Year-3 Credits Parity** | `Planned` | `v0.4.0` | `reStation v0.4.0` + `Generated/` | Promotes all `SLUS-01115` overlays (`jit=0, threadedIr=0, interp=0`, `isR4PromotionReady = true`) across all festivals & `Part 27` Year-3 evaluation/credits. |
| `HMB-16` | **DualShock `0x42–0x4D` Rumble, Isolated Slot 1/2 `.mcr` & `uStation`** | `Planned` | `v0.4.0` | `reStation v0.4.0` + `Input/` | `360°` analog around `0x80` (`0x5C..0xA4` deadzone) + `0x42–0x4D` rumble (`0` RAM writes), isolated `bu00:`/`bu10:` `SIO0` `0x81` `BASLUS-01115` `.mcr`, and `uStation` launch integration. |
| `HMB-17` | **Going Gold Dual Gate #2 (`10` Fixtures + Stream Playthrough)** | `Planned` | `v1.0.0` | `Module/` + `Fixtures` | Automated `10`-fixture tri-backend certification (`opengl`, `vulkan`, `parallelCpu`) + explicit human playthrough approval unlocking `v1.0.0`. |
| `HMB-18` | **10-Platform Parity & First-Party `recomp-achievements`** | `Planned` | `v2.0.0` | `Manifests/` + `reEngine` | Portable saves across `10` `hostRid` targets + clean-room tick-end achievement triggers (`recomp-achievements`; zero external third-party clients). |

---

## 2. Live Feature Cards (`v0.1.0` & `v0.1.1` `R2` Verified)

### `HMB-01`–`HMB-05` — Tier A 6-Folder Scaffold, Module Manifest, SHA-256 Gate & `Tier R` Link (`Live` — `v0.1.0`)
- **Behavior:** Enforces a strict clean-room 6-folder layout, declares [`Dev/module.recomp.json`](Dev/module.recomp.json) (`engineId: "reStation"`, `engineVersion: "0.2.2"`, track `0.2.x`, `preloadRomDir: "data/rom"`), verifies retail `SLUS-01115` media locally via [`Dev/assets/byo_media_sha256.json`](Dev/assets/byo_media_sha256.json), ships custom vector/icon branding, and links bidirectionally to `HarvestMoonBackToNature-PlayStation` (`D4/S4`).

### `HMB-06`–`HMB-10` — Clean-Room Static Lift Recipe, `A_FILE`, Dual-Slot Overlays & Hardware Guards (`Live` — `v0.1.1` / `v0.2.0`)
- **Sources:** [HMBackToNatureGameModule.cs](Dev/src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs), [aot-recipe.json](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json), [Slus01115MediaAndAotHelper.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs), [AFilePartitionTable.cs](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs), [DualSlotOverlayTracker.cs](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs), [DualSlotOverlayChunkCodec.cs](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayChunkCodec.cs), [IsometricVramGuard.cs](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs), [Part9SoundbankInspector.cs](Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs), [Slus01115SubTickHook.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickHook.cs), [Slus01115SubTickRamGuard.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickRamGuard.cs).
- **Behavior & Verification:** Boots `SLUS_011.15` via clean-room `<dataDir>\cache\` AOT + collectible `AssemblyLoadContext`, mounts all `32` `A_FILE` partitions, isolates `.text`-only Dual-Slot hashes (`Slot A` `0x800B7E20` + `Slot B` `0x8012DDE8`, excluding `56`-B `.bss` overlap), validates `0x0E` sprite banks + `Part 9`/`STR/01..04.XA` M2F2 sectors, enforces `4:3` default (`IRecompWidescreenProvider`), and guards read-only guest RAM during `InSubTickRender == true` passes.

### `HMB-11`–`HMB-12` — `"Harvest Moon Modern PC"` `Schema B` Controls, Thin Launcher & 4-Pillar Setup (`Live` — `v0.2.0`)
- **Sources:** [Slus01115InputProfile.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs), [Slus01115NativeActionHook.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs), [SettingsMigrator.cs](Dev/src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs), [DiscManifestMigrator.cs](Dev/src/HMBackToNatureRecomp.Module/Manifests/DiscManifestMigrator.cs), [LauncherCliAndContainment.cs](Dev/src/HMBackToNatureRecomp.Launcher/LauncherCliAndContainment.cs), [LauncherContainmentAndModule.cs](Dev/src/HMBackToNatureRecomp.Launcher/LauncherContainmentAndModule.cs), [InstallerBootstrapHelper.cs](Dev/src/HMBackToNatureRecomp.Installer/InstallerBootstrapHelper.cs).
- **Behavior & Verification:** Exposes `21` atomic `Schema B` actions (`15` UI rows, `"PRESS START"` `!gameplay` bridge, `cropGrid`/`quickActions`, `schemaVersion: 2`, `isWidescreen16By9 = false`), scans nested `data\rom\<subDir>\` images recursively, enforces fail-closed containment (`Exit 3`) and visible-default `--test-mode`, ships signed `Foundation v0.4.1` 4-pillar dark chrome (`AllowAutoStart = false`, `--profile Lightweight|Full`, `--reengine-dir`), and passes `65/65` synthetic xUnit tests (`0` warnings, `RETAIL_LEAK_COUNT = 0`).

---

## 3. Planned Feature Cards (`v0.1.2` $\rightarrow$ `v2.0.0`)

### `v0.1.2` (`PATCH+1`) — Interpreter Boot-Pacing & `Keybinds` Drawer Copy Polish (`Planned` — `v0.1.2`)
- **Planned Behavior:** Reduces interpreter CPU cost / `No VBlank within 2s` burst warnings across `1,200`-frame cold boots ahead of `v0.2.0` RyuJIT, adds an automated post-title `0x8005E874` input RAM assertion, and fixes the `1`-char helper label clip (`"Click row + Key/Mous"`) inside the `F1 -> Keybinds` drawer at `1280x720`.

### `HMB-12` — Collectible Overlay RyuJIT, `--jit-bringup` & `"OVLY"` Continuity (`Planned` — `v0.2.0`)
- **Planned Behavior:** Eliminates `Slot A`/`Slot B` swap stalls via `reStation v0.2.0` Shared MIPS->IR + collectible RyuJIT (`4 KB`/`64B` per-slot epochs), wires `--jit-bringup` (`ExitCode = 5` + fast-fail `0x800129e8` `break 0x400` assert trace), isolates `<dataDir>\modules\hmbacktonature-recomp\`, and persists co-resident `Slot A` + `Slot B` state cleanly in `"RSTX"` `"OVLY"` chunks (`0` host writes in `0x800C9000..0x801F0000)`).

### `HMB-13` / `HMB-14` — `Vulkan` / `ParallelCpu`, Smart Isometric `16:9`/`21:9`, `60–240+ Hz` & `hdpacks\` (`Planned` — `v0.3.0`)
- **Planned Behavior:** Exposes `"vulkan"` (`ExitCode = 6` `--require-backend`) and `"parallelCpu"` (`1x` `SHA-256` bit-exact to `"software"`), adds GL `StoreImage`/`MoveImage`/`GP0(E6h)`/`ABR` (`0..3`) parity, widens outdoor isometric camera/culling cleanly to `16:9`/`21:9` while clamping `<= 320 px` compact indoor rooms (`x < 0x140` VRAM protection) & pinning HUD/dialogue/portraits in `4:3`, drives stride-aware `60–240+ Hz` smoothing (`480i` suppress + `60 Hz` SPU + `0x180..0x1AA` XA fade attenuation), and hooks `<dataDir>\hdpacks\` (`(texPage, clutSha256Hex, rectSha256Hex)`).

### `HMB-15`–`HMB-17` — Pure Static `R3`, DualShock, Isolated `.mcr` & Going Gold (`Planned` — `v0.4.0` $\rightarrow$ `v1.0.0`)
- **Planned Behavior:** Promotes all `SLUS-01115` resident + `13` overlays to `100%` static `R3` (`jit=0, threadedIr=0, interp=0`, `isR4PromotionReady = true`), wires `0x5C..0xA4` `360°` analog + `0x42–0x4D` rumble (`0` RAM writes), isolates Slot 1 (`bu00:`) / Slot 2 (`bu10:`) `SIO0` `0x81` + `McxCardType` (`!= 0xc`) saves + `uStation --open --wait` / `--save-dir`, certifies all `10` seasonal/overlay fixtures across `"opengl"`, `"vulkan"`, and `"parallelCpu"`, and gates `v1.0.0` on explicit playthrough approval (`reStation v1.0.0` Gate #2).

### `HMB-18` — 10-Platform Parity & First-Party `.recomp` Achievements (`Planned` — `v2.0.0`)
- **Planned Behavior:** Ships cross-platform `.mcr` / `"RST1"`+`"RSTX"` save portability across `10` `hostRid` targets alongside `manifestType: "recomp-achievements"` evaluated strictly at committed simulation tick-end (`InSubTickRender == false`), feeding `reEngine` toasts and `uStation`'s local mastery vault with zero external third-party achievement clients.

---

## 4. Ecosystem Parity Classification (Universal `UNI`, Sister `SIS`, Standalone `STD`)

| Contract Group | Status in `HMBackToNature-Recomp` | Alignment & Notes |
| :--- | :---: | :--- |
| **`UNI-01..06` (Identity, BYO SHA-256, `preloadRomDir`, Clean Paths)** | **`Live`** (`v0.1.0`/`v0.1.1`) | Matches `KingsFieldRecomp`; `8` required + `1` optional SHA-256 checks, recursive `data\rom\` discovery, and zero hardcoded workstation paths. |
| **`UNI-07..13` (Single Settings, Installer, Pill/Drawer, Docs)** | **`Live` (`v0.1.1`) / `Planned` (`v0.3.0`)** | Root Quartet, Manual Shelf, `schemaVersion: 1` `settings.json` (`useGlobalFormatRules = true`), `F1 -> Keybinds` slide-over drawer, and signed `AllowAutoStart = false` setup live at `v0.1.1`; `aspectRatioMode` + `Vulkan` drawer options arrive at `v0.3.0`. |
| **`UNI-14` (In-App Update Manager & Multi-Title Library)** | **Owned by `reEngine`** *(Delegated)* | Delegated cleanly to `reEngine v0.1.3` (`UpdateCoordinator`, `.recomp` shelf, track rollback) so `HMBackToNature-Recomp` remains a slim zero-daemon module. |
| **`SIS-01..06` (Dual-Slot, `0x0E`/`.TIM`, `Part 9`/XA, `60–240+ Hz`)** | **`Live` (`v0.1.1`) / `Planned` (`v0.2.0`–`v0.4.0`)** | `.text`-only `IOverlayRecompModule` spans, `0x0E`/`Part 9`/`STR/*.XA` validators, and `ISubTickFrameHook` RAM guard live at `v0.1.1`; collectible RyuJIT + `"OVLY"` (`v0.2.0`), Smart Isometric + `60–240+ Hz` (`v0.3.0`), and `R3` DualShock (`v0.4.0`) follow 1:1 with `reStation`. |
| **`STD-01..06` (Pure Sim, Headless CLI, Telemetry, Zero-Asset Tests)** | **`Live`** (`v0.1.1`) | Strict Pure Simulation; full `reStation` CLI flags + `{0, 1, 2, 3, 4, 130}` exit codes; `67/67` `100%`-synthetic zero-asset xUnit tests (`0` warnings) + `RETAIL_LEAK_COUNT = 0`. |
