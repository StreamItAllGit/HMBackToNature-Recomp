# Changelog

All notable changes to `HMBackToNature-Recomp` are documented in this file following [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.2.0] - 2026-11-15
### Added
- Clean-room [`aot-recipe.json`](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) (`14` modules: resident `Slus01115` `.text` `0x80010000..0x8004FFFF` + `13` overlays) compiled on demand on the player's machine into gitignored `<dataDir>\cache\HMBackToNatureRecomp.Generated.dll` (`AotCacheManager`, `Slus01115MediaAndAotHelper`).
- Standard 09 §8.4 `Schema B` `21`-atomic-action (`15`-row) `"Harvest Moon Modern PC"` input profile ([`Slus01115InputProfile.cs`](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs)) and [`Slus01115NativeActionHook.cs`](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs) supporting `isometricMoveMode` (`cropGrid` / `screenSpace`), `controllerDpadMode` (`quickActions` / `dpadWalkStickRun` / `stickWalkDpadRun`), mouse/wheel codes `1001..1007`, gamepad codes `2001..2032`, and `!gameplay` Title `"PRESS START"` (`0x0800`) bridge into `OVL_part27_id0c` (`0x800B8698`).
- `IRecompWidescreenProvider` implementation on [`HMBackToNatureGameModule`](Dev/src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs) returning `false` in `v0.2.0` (`4:3` pillarbox default; `v0.3.0` Smart Isometric `16:9` preserved) and architecture deep-dive [`v0.2.0-aot-and-schema-b.md`](Dev/docs/architecture/v0.2.0-aot-and-schema-b.md).
- Synthetic verification tests [`AotRecipeAndCacheTests.cs`](Dev/tests/HMBackToNatureRecomp.Tests/AotRecipeAndCacheTests.cs), [`NativeActionHookAndSchemaBTests.cs`](Dev/tests/HMBackToNatureRecomp.Tests/NativeActionHookAndSchemaBTests.cs), and updated [`LauncherAndInstallerContractTests.cs`](Dev/tests/HMBackToNatureRecomp.Tests/LauncherAndInstallerContractTests.cs) (`65/65` tests, collectible `AssemblyLoadContext` unload verification, Zero-PII tracked tree check).

### Changed
- Upgraded ecosystem SDK baseline to `Foundation v0.4.1`, `reEngine v0.2.0`, and `reStation v0.2.2` (`compatibleEngineTrack: "0.2.x"`, `decompSchemaVersion: "1.0.0"`, `goalDecompTier: "D5"`, `targetDecompTier: "D4"`, `executionTierMode: "aotWithJitFallback"`).
- Updated [`SettingsMigrator.cs`](Dev/src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs) to `schemaVersion: 2`, flipping `isWidescreen16By9` fallback default from `true` to `false` (`4:3`) and initializing `controllerDpadMode` + `isometricMoveMode`.
- Overhauled [`HMBackToNatureRecomp.Installer`](Dev/src/HMBackToNatureRecomp.Installer/Program.cs) and [`HMBackToNatureRecomp.Launcher`](Dev/src/HMBackToNatureRecomp.Launcher/Program.cs) onto `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNature-Recomp\` (`AllowAutoStart = false`, `--profile Lightweight|Full`, `--reengine-dir`, deduplicated bootstrap/uninstaller preserving `data\rom\` & `saves\`).
- Normalized `--test-mode` to visible foreground execution by default (`EffectiveVisibleTest = (ExplicitVisibleTest || TestMode) && !Headless`) across both Launcher and `Foundation.Installer v0.4.1` (`CaptureWizardPreviewBitmap()` + real `autoRunVisibleTest` installs).

### Fixed
- Eliminated `HM-03` cold-boot VBlank stalls (`No VBlank within 2s`) via resident PsyQ SDK `.text` (`0x80010000..0x8004FFFF`) AOT recipe coverage and `reStation v0.2.2` lockstep timing/joypad fixes.
- Removed consumer `600ms` spin loops, `2400ms` dry-preview timers, and `DrawToBitmap` child-control workarounds from installer test runs.
- Scrubbed workstation paths, usernames, raw UUIDs, and local `file:` URI links across tracked manifests, code-workspace, docs, plans, and archived reports.

### Removed
- Removed all `869` tracked `*.g.cs` files and the `HMBackToNatureRecomp.Generated` project / loose `HMBackToNatureRecomp.Generated.dll` from Git and release bundles.

## [0.1.1] - 2026-11-14
### Added
- Generated clean-room MIPS static lift across all `14` `SLUS-01115` executables (`SLUS_011.15` resident + `13` `A_FILE` overlays; `2,575` named functions across `869` `<= 320 LOC` `.g.cs` files) via [`Dev/scripts/relift_slus01115.ps1`](Dev/scripts/relift_slus01115.ps1) and `HMBackToNatureModuleCatalog`.
- Implemented [`HMBackToNatureGameModule`](Dev/src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs) (`IRecompGameModule`, `IModuleInputProfileProvider`), [`AFilePartitionTable`](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs), [`DualSlotOverlayTracker`](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs) + [`DualSlotOverlayChunkCodec`](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayChunkCodec.cs) (`"OVLY"` `"HMOV"` v1 24-byte RSTX save-state chunk + `56`-byte Part 11 `.bss` overlap exclusion), [`IsometricVramGuard`](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs) (`0x0E` 5-table sprite banks & `480i` detection), [`Part9SoundbankInspector`](Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs) (`pBAV`/`pQES`, `2,336`-byte M2F2 XA framing, `0x180..0x1AA` fade window), and [`Slus01115SubTickHook`](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickHook.cs) + [`Slus01115SubTickRamGuard`](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickRamGuard.cs) (`0($gp)` stride polling + fail-closed `InSubTickRender` write unwind).
- Added 3-tier rebindable controls via [`Slus01115InputProfile`](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs) (`"Harvest Moon Modern PC"`, `16` actions with `<= 13`-char labels, contextual Free-Roam vs. Menu `IsGameplayContextActive`), [`SettingsMigrator`](Dev/src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs) (`useGlobalFormatRules = true`, `inputProfileMode`, `modernActionBindings`), and [`DiscManifestMigrator`](Dev/src/HMBackToNatureRecomp.Module/Manifests/DiscManifestMigrator.cs) (`data/rom` preload path normalization).
- Authored modular clean-root `< 2 MB` `HMBackToNatureRecomp.exe` launcher, 4-pillar signed `HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe` installer (`AllowAutoStart = false`, preserving `data\rom\` & `saves\`), single-pass packaging scripts ([`build_release.ps1`](Dev/scripts/build_release.ps1), [`sanitize_release_docs.ps1`](Dev/scripts/sanitize_release_docs.ps1)), and `67` `100%`-synthetic xUnit verification tests (`0` warnings, `100%` pass).

### Changed
- Aligned [`Dev/Directory.Build.props`](Dev/Directory.Build.props) to `.NET 8.0` (`net8.0`), synced `reStation v0.1.5`, `reEngine v0.1.3`, and `Foundation v0.3.1` SDK assemblies in `Dev\lib\`, and updated [`Dev/module.recomp.json`](Dev/module.recomp.json) to `v0.1.1` / `HMBackToNatureRecomp.recomp.dll`.
- Scrubbed workstation PII paths and external prohibited token names across repository documentation while preserving clean-room prohibitions and Gate 0 `/scope` alignment (`FM-HMB-01`..`FM-HMB-08`).

### Fixed
- Normalized `"Slot A"` / `"A"` and `"Slot B"` / `"B"` overlay tags in `DualSlotOverlayTracker` and `DualSlotOverlayChunkCodec`, handled numeric `controlMode` / `frameRateMode` values in `SettingsMigrator`, supported ISO leading slashes in legacy `disc_manifest.json` migration, and enforced early `CancellationToken` checks (`Exit 130`) in `Launcher\Program.cs`.
- Enabled recursive `data\rom\<subDir>\` `.cue`/`.chd`/`.iso`/`.bin`/`.img` preload auto-discovery (`LauncherPreloadDiscovery`), embedded `reEngine v0.1.3` + `reStation v0.1.5` bootstrap packages inside setup (`AllowAutoStart = false`), verified `1,200`-frame `4x OpenGL 3.3 Core` `SLUS-01115` Title Screen boot + `F1 -> Keybinds` drawer (`xaDrops = 0`, `RETAIL_LEAK_COUNT = 0`, `R2.passed = true`), and synchronized the Root Quartet, `AGENTS.md`, `USER_GUIDE.md` (with `## License & Legal` BYO-disc non-affiliation notice), and `OPERATIONS.md`.
- Remediated live `Sandbox\` end-to-end verification issues: corrected `SYSTEM.CNF` Redump SHA-256 digest (`...9a55...`) and marked raw System Area `license_data.dat` optional across `module.recomp.json` and `byo_media_sha256.json`; fixed embedded installer `--install-dir` bootstrap arguments, sibling `Sandbox\data` containment alignment, temp bootstrap directory cleanup, WinForms `DockStyle.None` preview capture Z-order, and filename-safe `DisplayName` shortcuts; added recursive `data\rom\` `.cue`/optical file discovery and mapped `--dump-ui-preview` cleanly to `--open-settings` (`--frames 60`), passing live `1200`-frame `4x OpenGL 3.3 Core` boot (`SLUS_011.15`) and `"Harvest Moon Modern PC"` UI drawer checks with `RETAIL_LEAK_COUNT = 0`.

## [0.1.0] - 2026-11-14
### Added
- Scaffolded `HMBackToNature-Recomp` under `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\` (`Tier A` 6-folder layout + `Sandbox\data\rom\`) and linked bidirectionally (`R1 -> R3`) to [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4 / S4`).
- Added clean-room [`Dev/module.recomp.json`](Dev/module.recomp.json) conforming to `reStation.Contracts.ReStationModuleManifest` with SHA-256 verification descriptors for retail `SLUS-01115` media and `4` planned deterministic save-state fixtures.
- Populated [`Dev/assets/byo_media_sha256.json`](Dev/assets/byo_media_sha256.json), original clean-room icons (`HMBackToNature-Recomp.{svg,png,ico}`), `Dev/Directory.Build.props` (`net10.0`), `Dev/version.txt`, `Dev/app.manifest.json`, and 5-root `Dev/HMBackToNature-Recomp.code-workspace`.
- Authored Root Quartet, compact `AGENTS.md`, `active.state` (`RECOMP`), clean-room `.gitignore` (`**/data/rom/`, `data/rom/`), and `Tier A` 4-Doc Manual Shelf (`ARCHITECTURE.md`, `INTERFACES.md`, `USER_GUIDE.md`, `OPERATIONS.md`).
