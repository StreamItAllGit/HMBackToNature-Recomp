# Features — MeadowValley BackToEarth (SlateOne) 04 Recomp

Overview of live capabilities and upcoming feature tracks for the North American `SLUS-01115` clean-room static recompilation module (`MeadowValley-BackToEarth-SlateOne-04.recomp`). For milestone scheduling, see [ROADMAP.md](ROADMAP.md).

---

## Feature Summary

| Feature | Status | Since | Primary Code | What It Does |
| :--- | :---: | :---: | :--- | :--- |
| **Clean-Room 4-Folder Workspace & SHA-256 Gate** | `Live` | `v0.1.0` | [byo_media_sha256.json](Dev/assets/byo_media_sha256.json) | Enforces zero bundled assets and validates `8` required ISO-9660 `SLUS-01115` files plus optional `license_data.dat` via SHA-256. |
| **Module Manifest & `.decomp` Archive Link** | `Live` | `v0.1.0` | [module.recomp.json](Dev/module.recomp.json) | Declares runtime metadata, preload `data\rom\` discovery, and clean link to `MeadowValley-BackToEarth-SlateOne-04-Decomp`. |
| **`A_FILE` Container & Dual-Slot Overlay Tracker** | `Live` | `v0.1.1` | [AFilePartitionTable.cs](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs) | Mounts `32` `A_FILE.BIN` partitions and coordinates `Slot A` (`0x800B7E20`) + `Slot B` (`0x8012DDE8`) with `56`-B `.bss` exclusion and `"OVLY"` chunks. |
| **Local AOT Cache & Clean-Room Lift Recipe** | `Live` | `v0.2.0` | [aot-recipe.json](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) | Replaces generated C# in Git with on-demand player-PC compilation inside `<dataDir>\cache\` and collectible overlay loading (`14` modules). |
| **Sprite, VRAM & Audio Inspectors (`0x0E` / `Part 9` / `XA`)** | `Live` | `v0.2.0` | [IsometricVramGuard.cs](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs) | Validates `0x0E` sprite banks, `480i` state, read-only sub-tick RAM guards, `Part 9` `pBAV`/`pQES` banks, and `STR/01..04.XA` streams. |
| **Modern PC Controls (`21` Actions), Launcher & Setup** | `Live` | `v0.2.0-hf.2` | [Slus01115InputProfile.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs) | Provides `Schema B` keybinds, crop-grid movement, `"PRESS START"` bridge, `4:3` default framing, offline discovery, and `78/78` unit tests. |
| **`reSlate v0.3.0` Cutover & Coded Identity (`MeadowValley`)** | `Live` | `v0.3.0` | `Module/` · `Launcher/` · `Installer/` | Migrates runtime to `reSlate v0.3.0` / `reEngine v0.3.0` / `Foundation v0.5.0`, canonical `data\config\settings.json`, `data\memcards\`, and coded naming. |
| **`.decomp` Recipe Ingestion & AOT Optimization** | `Live` | `v0.3.0` | [Slus01115MediaAndAotHelper.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs) | Consumes `MeadowValley-BackToEarth-SlateOne-04.decomp` (`52` modules), lifts `0x8002C5B8`, and scopes overlay hashes to `.text` via `TextScopedOverlayModuleAdapter`. |
| **Continue Loop, `30 Hz` Cadence & Menu Input Fixes** | `Live` | `v0.3.0` | [Slus01115NativeActionHook.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs) | Remaps legacy saves non-destructively (`SaveMigrationHelper`), exposes live `ControlOptions` in `F1`, resolves `Esc`/analog conflicts, and ships on `reSlate v0.3.0`. |
| **Modernized Installer, 7-File `Portable.zip` & 4-Drive Sandbox E2E** | `Live` | `v0.3.0` | `Dev/scripts/` · `Installer/` | Adds declarative `installer.manifest.json`, `LastInstallBaseDir`, `.ready` discovery, Debug-only automation (`ExitCode = 2` in Release), `Portable.zip`, and isolated scrub staging. |
| **Shared `Vulkan` / `ParallelCpu`, Smart Isometric `16:9`/`21:9` & `60–240+ Hz`** | `Planned` | `v0.4.0` | `reSlate` + `Video/` + `Hooks/` | Enables `reEngine.Host` `Vulkan`/`ParallelCpu`, widens outdoor views (`<= 320 px` room clamp, `4:3` HUD lock), and drives `60–240+ Hz` smoothing. |
| **Clean-Room `<dataDir>\hdpacks\` Texture Override Hook** | `Planned` | `v0.4.0` | `reEngine.Host` + `Video/` | Loads optional user-supplied HD packs keyed by `(texPage, clutSha256Hex, rectSha256Hex)` while shielding `p11_animl` dynamic sprites. |
| **100% Pure Static Overlays, Dual-Slot `.mcr`, Analog Rumble & 10-Fixture RC** | `Planned` | `v0.5.0` | `Module/` + `Input/` + `Dev/tests/` | Eliminates all runtime JIT/interpreter dispatch, cross-checks upstream multi-scene traces, adds `0x42–0x4D` rumble, isolated `.mcr`, `uStation` launch, and Year-3 parity. |
| **Confirmed Gold Playthrough Sign-Off (`win-x64`)** | `Planned` | `v1.0.0` | Full `Releases\` Suite | Completes human playthrough certification through Year-3 evaluation and credits on North American `SLUS-01115`. |
| **10-Platform Save Portability & First-Party `recomp-achievements`** | `Planned` | `v2.0.0` | `Manifests/` + `reEngine` | Scales saves across `10` host architectures with clean-room tick-end achievement triggers and zero third-party network clients. |

---

## Capability Details

### Clean-Room Scaffolding, Verification Gate & Local AOT (`Live` — `v0.1.0`–`v0.2.0`)
- **What it does:** Keeps tracked source files and packages 100% free of retail media, system ROMs, and pre-lifted C#. Validates local `SLUS-01115` disc images with SHA-256 digests and compiles native `.NET 8.0` assemblies locally inside `<dataDir>\cache\`.
- **Entry Points:** [HMBackToNatureGameModule.cs](Dev/src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs), [Slus01115MediaAndAotHelper.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs), [aot-recipe.json](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json), [byo_media_sha256.json](Dev/assets/byo_media_sha256.json)
- **Tests:** [AotRecipeAndCacheTests.cs](Dev/tests/HMBackToNatureRecomp.Tests/AotRecipeAndCacheTests.cs), [ArchitectureAndHygieneTests.cs](Dev/tests/HMBackToNatureRecomp.Tests/ArchitectureAndHygieneTests.cs)

### Virtual `A_FILE`, Dual-Slot Overlays & Hardware Guards (`Live` — `v0.1.1`–`v0.2.0`)
- **What it does:** Indexes `32` virtual partitions inside `A_FILE.HDT`/`A_FILE.BIN`, maintains co-resident `Slot A` and `Slot B` overlay state inside `"OVLY"` quick-save chunks while excluding `56`-byte `.bss` overlap, and enforces `4:3` safe framing plus read-only guest RAM during sub-tick passes.
- **Entry Points:** [AFilePartitionTable.cs](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs), [DualSlotOverlayTracker.cs](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs), [DualSlotOverlayChunkCodec.cs](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayChunkCodec.cs), [IsometricVramGuard.cs](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs), [Part9SoundbankInspector.cs](Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs), [Slus01115SubTickHook.cs](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickHook.cs)
- **Tests:** `Dev/tests/HMBackToNatureRecomp.Tests/` (`78/78` synthetic checks pass cleanly)

### Modern PC Input, Launcher & 4-Pillar Setup (`Live` — `v0.2.0-hf.2`)
- **What it does:** Routes context-aware `Schema B` mouse, keyboard, and gamepad bindings (`cropGrid`/`screenSpace` movement, `"PRESS START"` title confirm, `F1 -> Keybinds`), discovers nested `data\rom\` media and offline suite paths, and packages a zero-autostart Setup executable.
- **Entry Points:** [Slus01115InputProfile.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs), [Slus01115NativeActionHook.cs](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs), [SettingsMigrator.cs](Dev/src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs), [Program.cs](Dev/src/HMBackToNatureRecomp.Launcher/Program.cs), [Program.cs](Dev/src/HMBackToNatureRecomp.Installer/Program.cs)
- **Tests:** [NativeActionHookAndSchemaBTests.cs](Dev/tests/HMBackToNatureRecomp.Tests/NativeActionHookAndSchemaBTests.cs), [LauncherAndInstallerContractTests.cs](Dev/tests/HMBackToNatureRecomp.Tests/LauncherAndInstallerContractTests.cs)

### Public Beta Cutover, `.decomp` AOT Optimization & Playtest Fixes (`Live` — `v0.3.0`)
- **What it does:** Cuts public package/manifest identities to `MeadowValley-BackToEarth-SlateOne-04` (`reSlate v0.3.0`, `reEngine v0.3.0`, `Foundation v0.5.0`), ingests `MeadowValley-BackToEarth-SlateOne-04.decomp` (`52` modules, `4,334` entries), lifts `0x8002C5B8`, scopes overlay SHA-256 verification to immutable `.text` bounds via `TextScopedOverlayModuleAdapter`, migrates legacy `.mcr`/`.rst`/settings cleanly into `data\config\settings.json` and `data\memcards\`, exposes `ControlOptions` in `F1`, separates `Esc` (`pause`) from `menuCancel`, preserves analog axes, adds declarative `installer.manifest.json` + synchronous in-place `--uninstall` + 7-file `Portable.zip` + 4-drive sandbox E2E verification, and stages an isolated `git-filter-repo` history scrub prior to public release.
- **Extension Points:** `Slus01115MediaAndAotHelper`, `Slus01115InputProfile`, `SettingsMigrator`, `LauncherContainmentAndModule`, `InstallerBootstrapHelper`, `Dev/scripts/relift_slus01115.ps1`, `Dev/scripts/build_release.ps1`

### Shared Host Presentation, Pure Static Parity, Gold & Summit (`Planned` — `v0.4.0` -> `v2.0.0`)
- **What it does:** `v0.4.0` adopts shared `reEngine.Host` `Vulkan`/`ParallelCpu`, Smart Isometric `16:9`/`21:9` (`<= 320 px` room clamp, `4:3` HUD pin), `60–240+ Hz` smoothing, and `<dataDir>\hdpacks\`; `v0.5.0` completes 100% pure static overlay parity with upstream trace cross-checks, `360°` analog rumble, isolated Slot 1/2 `.mcr` + `uStation` launch, Year-3 credits, and `10`-fixture certification; `v1.0.0` completes full human playthrough sign-off; `v2.0.0` expands across `10` platforms with first-party clean-room achievements.
