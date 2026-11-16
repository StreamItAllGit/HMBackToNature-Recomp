# `HMBackToNature-Recomp v0.2.0-hf.1` — Master Working Tasklist

- **Status:** `Complete — v0.2.0-hf.1 Verified & Synced`
- **Target Version:** `0.2.0-hf.1` (`R3` Playable Loop, `<dataDir>\cache\` AOT/RyuJIT, `Schema B` Controls & `HM-12` Suite Fix)
- **Detail Level:** `3` *(Verbose Multi-Slice / Active Plan Aligned)*
- **Last Synced:** `2026-11-15`
- **Locked Blueprint:** [`0.2.0.2026-11-15.md`](0.2.0.2026-11-15.md) *(Tier A 5-Folder + `APP_ISOLATED_TEST=1` containment amendment)*
- **Diagnostic Inputs:** [`0.1.0_0938`](../reports/archive/0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md) | [`0.1.1_2115`](../reports/archive/0.1.1.2026-11-14_2115.-.recomp-leak-aot-runtime-and-public-readiness.md) | [`0.1.1_0325`](../reports/archive/0.1.1.2026-11-15_0325.-.playtest-gl-stall-joypad-aspect-and-schema-b-controls.md) | [`0.2.0_04`](../reports/archive/0.2.0.2026-11-15_04.-.isolated-verification-fail.md) | [`0.2.0_05`](../reports/archive/0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md)

---

## Active `v0.2.0` Execution Queue (`HM-201` – `HM-205`)

- [x] **HM-201 (`T1`, Wave 1 `devv-contracts` — SDK Sync, Clean-Room `.decomp` & `"OVLY"` Freeze):**
  - Synced `Foundation v0.4.1-hf.1` + `reEngine v0.2.1-hf.1` + `reStation v0.2.7` SDKs under `Dev\lib\` (`Foundation\` & `<WORKSPACE_ROOT>\Research\*` strictly read-only).
  - Froze [`module.recomp.json`](../../module.recomp.json) + [`decomp.manifest.json`](../../decomp.manifest.json) (`compatibleEngineTrack: "0.2.x"`, `platformId: "ps1"`, `decompSchemaVersion: "1.0.0"`, `goalDecompTier: "D5"`, `targetDecompTier: "D4"`, `executionTierMode: "aotWithJitFallback"`, BYO ROM SHA-256 gate, `<dataDir>\modules\hmbacktonature-recomp\` isolation, and `IRecompQuickSaveProvider` `"OVLY"` chunk contract for Slot A `0x800B7E20` / Slot B `0x8012DDE8`).

- [x] **HM-202 (`T2`, Wave 2 `devv-aot` — On-Demand `<dataDir>\cache\` AOT, PsyQ SDK Lifting & RyuJIT):**
  - Removed all `869` tracked `*.g.cs` files (`HMBackToNatureRecomp.Generated`) and the loose `2.92 MB` `HMBackToNatureRecomp.Generated.dll`, replacing them with clean-room `aot-recipe.json` (`14` modules) compiling locally into gitignored `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll`.
  - Covered resident `SLUS-01115` + PsyQ SDK `.text` (`0x80010000`–`0x8005E800`, `0x4E800` bytes / `1,682` entries `0x80011270..0x80048AE4`, incl. `0x80026CF0`; enclosing hot-loop functions `0x80032CFC`, `0x800334AC`, `0x8003B9D4`) alongside collectible `AssemblyLoadContext` overlay unloading (`0` byte leaks), `--jit-bringup` (`ExitCode = 5` fail-fast telemetry at `0x800129E8` & spin watchdog), `Slus01115SubTickHook` `maxBudget` clamp (`0x02U`/`0x06U`), and VBlank pacing fixes (`P2-4`, `HM-06`).

- [x] **HM-203 (`T3` + `T4`, Wave 2 `devv-input-video` — `Schema B` Native Controls, `"PRESS START"` Bridge & `4:3` Default):**
  - Upgraded [`Slus01115InputProfile.cs`](../../src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs), [`Slus01115NativeActionHook.cs`](../../src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs), and `HMBackToNatureGameModule.cs` to `Schema B` (`15` rows / `21` atomic `actionId`s, `int[<=3]` KBM + `modernControllerBindings`), `INativeGameActionHook` routing (`SplashOverlayId = 0x01U`, `TitleOverlayId = 0x0DU`, phase `0x1D`, `0x800B8698`, `0x800C401C`, `0x800C8BA8`, `0x800C9424`, `0x80071A00`), `controllerDpadMode` (`"quickActions"` default), and `isometricMoveMode` (`"cropGrid"` default).
  - Updated [`SettingsMigrator.cs`](../../src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs) (`schemaVersion: 2`) to default `isWidescreen16By9 = false` (`4:3` pillarbox) and `frameRateMode = "original"` + registered `controllerDpadMode`, `isometricMoveMode`, `modernControllerBindings`, and `1001..1007` normalization; implemented `IRecompWidescreenProvider` returning `false` in `v0.2.0` (`HM-10`).

- [x] **HM-204 (`T5`, Wave 2 `devv-pkg` — `4`-Pillar `Standard 09` Installer, Launcher Preload & `APP_ISOLATED_TEST=1`):**
  - Updated [`HMBackToNatureRecomp.Installer`](../../src/HMBackToNatureRecomp.Installer/Program.cs) + [`HMBackToNatureRecomp.Launcher`](../../src/HMBackToNatureRecomp.Launcher/Program.cs) onto `Foundation v0.4.1-hf.1` (`AppEnvironment`, `InstallerRuntimeContext`, `APP_ISOLATED_TEST=1` fail-closed containment, `--profile` normalization, `--tray-only` / `--verify`, `wizard.DrawToBitmap` UI preview) + `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\`, dark `4`-pillar chrome, BYO SHA-256 bootstrap & `data\rom\` preservation, and `F1 -> Keybinds` copy alignment.

- [x] **HM-205 (`T6` + `T7`, Wave 3–5 `devv-tests` + `@dean` Gate 2 + `@inspecter` + `@tessa`):**
  - `[x]` Extended [`HMBackToNatureRecomp.Tests`](../../tests/HMBackToNatureRecomp.Tests/HMBackToNatureRecomp.Tests.csproj) (`72/72` passing, `0` warnings) covering `<dataDir>\cache\` AOT/RyuJIT/host ABI/collectible unload (`0` byte leaks), `IRecompQuickSaveProvider` `"OVLY"` round-trip, `Schema B` + `0x0DU`/`0x01U`/`0x1D` Title bridge, `Slus01115SubTickHook` `0x02U`/`0x06U` & bounded pacing, `"original"` timing default, `APP_ISOLATED_TEST=1` (`<suite>\games\<game>\data` boundary + `HM-12` suite/settings discovery) & `--profile` containment, Tier A 5-Folder layout, Zero-PII across tracked files, and `RETAIL_LEAK_COUNT = 0`.
  - `[x]` Cleared `@dean` Gate 2 #6 (`e0ba1b6`), built single-pass `v0.2.0-hf.1` `Installers\` & `Releases\` (`audit_installer.ps1` `Passed: True`), passed `@inspecter` isolated OS-temp `APP_ISOLATED_TEST=1` QA #5 ([`0.2.0_05`](../reports/archive/0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md): `HM-12` bare & suite `--verify` `ExitCode = 0` without `--reengine-dir`, Cold/Warm AOT, `OpenGL` `4:3`, Enhanced `120 FPS`, `--jit-bringup` `ExitCode = 5`, `TEMP_EXISTS_AFTER_PURGE=False`, `RETAIL_ROM_COUNT=0`), archived `Archive\pre-scrub-v0.2.0.7z`, deleted `4` stale `swarm-devv-*` branches, finalized [`v0.2.0-aot-and-schema-b.md`](../architecture/v0.2.0-aot-and-schema-b.md), and synced Root Quartet, Manual Shelf & Notion via `@tessa` (ready for final Step 5 `git-filter-repo` history scrub + GitHub Release `v0.2.0-hf.1`).
