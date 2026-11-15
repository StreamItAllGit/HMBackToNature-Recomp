# `HMBackToNature-Recomp v0.2.0` — Master Working Tasklist

- **Status:** `Wave 3–4 SDK Sync Complete (68/68 Tests Pending Re-Run) — Ready for @dean Gate 2 #4 & @inspecter Sandbox QA #3`
- **Target Version:** `0.2.0` (`R3` Playable Loop, `<dataDir>\cache\` AOT/RyuJIT & `Schema B` Native Controls)
- **Detail Level:** `3` *(Verbose Multi-Slice / Active Plan Aligned)*
- **Last Synced:** `2026-11-15`
- **Locked Blueprint:** [`0.2.0.2026-11-15.md`](0.2.0.2026-11-15.md) *(incl. `Foundation v0.4.1` visible-default amendment)*
- **Diagnostic Inputs:** [`0.1.0_0938`](../reports/archive/0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md) | [`0.1.1_165859`](../reports/archive/0.1.1.20261114_165859.-.sandbox-verification-pass.md) | [`0.1.1_2115`](../reports/archive/0.1.1.2026-11-14_2115.-.recomp-leak-aot-runtime-and-public-readiness.md) | [`0.1.1_0325`](../reports/archive/0.1.1.2026-11-15_0325.-.playtest-gl-stall-joypad-aspect-and-schema-b-controls.md) | [`0.1.1.2026-11-15_visible`](../reports/archive/0.1.1.2026-11-15.-.visible-test-default-and-live-walkthrough.md)

---

## Active `v0.2.0` Execution Queue (`HM-201` – `HM-205`)

- [x] **HM-201 (`T1`, Wave 1 `devv-contracts` — SDK Sync, Clean-Room `.decomp` & `"OVLY"` Freeze):**
  - Synced `Foundation v0.4.1` + `reEngine v0.2.1` + `reStation v0.2.5` SDKs under `Dev\lib\` (`Foundation\` & `<WORKSPACE_ROOT>\Research\*` strictly read-only).
  - Froze [`module.recomp.json`](../../module.recomp.json) + [`decomp.manifest.json`](../../decomp.manifest.json) (`compatibleEngineTrack: "0.2.x"`, `platformId: "ps1"`, `decompSchemaVersion: "1.0.0"`, `goalDecompTier: "D5"`, `targetDecompTier: "D4"`, `executionTierMode: "aotWithJitFallback"`, BYO ROM SHA-256 gate, `<dataDir>\modules\hmbacktonature-recomp\` isolation, and `"RSTX"` QuickSave `"OVLY"` chunk contract for Slot A `0x800B7E20` / Slot B `0x8012DDE8`).

- [x] **HM-202 (`T2`, Wave 2 `devv-aot` — On-Demand `<dataDir>\cache\` AOT, PsyQ SDK Lifting & RyuJIT):**
  - Removed all `869` tracked `*.g.cs` files (`HMBackToNatureRecomp.Generated`) and the loose `2.92 MB` `HMBackToNatureRecomp.Generated.dll`, replacing them with clean-room `aot-recipe.json` (`14` modules) compiling locally into gitignored `<dataDir>\cache\HMBackToNatureRecomp.Generated.dll`.
  - Covered resident `SLUS-01115` + PsyQ SDK `.text` (`0x80010000`–`0x8005E800`, `0x4E800` bytes / `1,682` entries `0x80011270..0x80048AE4`, incl. `0x80026CF0`; enclosing hot-loop functions `0x80032CFC`, `0x800334AC`, `0x8003B9D4`) in the AOT pipeline so boot hot loops (`0x80032D3C`, `0x800334EC`, `0x8003BA3C`, `0x8001129C`, `0x800425A4`, `0x80011270`, `0x80032D94`, `0x80032F28`) run natively alongside collectible `AssemblyLoadContext` overlay unloading (`0` byte leaks), `--jit-bringup` (`ExitCode = 5` fail-fast telemetry at `0x800129E8`), and VBlank pacing fixes (`P2-4`, `HM-06`).

- [x] **HM-203 (`T3` + `T4`, Wave 2 `devv-input-video` — `Schema B` Native Controls, `"PRESS START"` Bridge & `4:3` Default):**
  - Upgraded [`Slus01115InputProfile.cs`](../../src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs), [`Slus01115NativeActionHook.cs`](../../src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs), and `HMBackToNatureGameModule.cs` to [Standard 09 §8.4 `Schema B`](<WORKSPACE_ROOT>/Personal/_DevBible/09_UI_UX_AND_DESIGN_SYSTEM.md#L399-L420) (`15` rows / `21` atomic `actionId`s, `int[<=3]` KBM + `modernControllerBindings`), `INativeGameActionHook` routing into verified `SLUS-01115` / `OVL_part11_id06` / `OVL_part27_id0c` handlers (`0x800B8698`, `0x800C401C`, `0x800C8BA8`, `0x800C9424`, `0x80071A00`), `controllerDpadMode` (`"quickActions"` default), and `isometricMoveMode` (`"cropGrid"` default).
  - Bridged `!gameplay` Title `"PRESS START"` (`0x800B8698`, incl. `LClick` `1001`, `Space`, `Enter`, `E`) cleanly to PS1 `Start` (`0x0800`).
  - Flipped [`SettingsMigrator.cs`](../../src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs) (`schemaVersion: 2`) default `isWidescreen16By9` from `true` to `false` (`4:3` pillarbox) + registered `controllerDpadMode`, `isometricMoveMode`, `modernControllerBindings`, and `1001..1007` normalization; implemented `IRecompWidescreenProvider` returning `false` in `v0.2.0` while preserving `v0.3.0` Smart Isometric `16:9` (`HM-10`).

- [x] **HM-204 (`T5`, Wave 2 `devv-pkg` — `4`-Pillar `Standard 09` Installer, Visible-Default Launcher Preload & Icons):**
  - Updated [`HMBackToNatureRecomp.Installer`](../../src/HMBackToNatureRecomp.Installer/Program.cs) + [`HMBackToNatureRecomp.Launcher`](../../src/HMBackToNatureRecomp.Launcher/Program.cs) to `Foundation v0.4.1` (`EffectiveVisibleTest` visible-by-default `--test-mode`, `CaptureWizardPreviewBitmap()`, real `autoRunVisibleTest` installs, zero spin/timer workarounds) + `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\`, dark `4`-pillar `Standard 09` chrome ([`HMBackToNature-Recomp.ico`](../../assets/HMBackToNature-Recomp.ico) / [`HMBackToNature-Recomp.png`](../../assets/HMBackToNature-Recomp.png)), BYO `.bin/.cue` / `.chd` first-run SHA-256 bootstrap & `data\rom\` preservation, and `F1 -> Keybinds` copy alignment at `1280x720`.

- [ ] **HM-205 (`T6` + `T7`, Wave 3–5 `devv-tests` + `@dean` Gate 2 + `@inspecter` + `@tessa`):**
  - `[x]` Extended [`HMBackToNatureRecomp.Tests`](../../tests/HMBackToNatureRecomp.Tests/HMBackToNatureRecomp.Tests.csproj) (`68/68` passing, `0` warnings) covering `.decomp` AOT/RyuJIT/host ABI compatibility/collectible unload (`0` byte leaks), `"OVLY"` QuickSave round-trip, all `15` `Schema B` rows (`21` atomic `actionId`s), Title `"PRESS START"` -> `0x8005E874` bridge, `4:3` default pillarbox, visible-default sibling containment + shortcut + badge layout, Zero-PII across all tracked files, and `RETAIL_LEAK_COUNT = 0`.
  - `[ ]` Archive `Archive\pre-scrub-v0.2.0.7z`, delete `7` stale `swarm-devv-*` branches, rewrite Git history via `git-filter-repo` to purge all `*.g.cs`, PII, paths, and UUIDs across all refs, run `@dean` Gate 2 `PASS`, verify live `--test-mode` (visible by default) in `Sandbox\` via `@inspecter`, build single-pass `Installers\` & `Releases\`, finalize [`v0.2.0-aot-and-schema-b.md`](../architecture/v0.2.0-aot-and-schema-b.md), and sync Root Quartet, Manual Shelf, Notion, and GitHub Release via `@tessa`.
