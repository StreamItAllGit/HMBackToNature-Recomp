# HMBackToNature-Recomp — Strategic Roadmap (`0.1.x` $\rightarrow$ `2.0.0`)

**Updated:** `2026-11-15` | **Current Shipped Version:** `0.2.0-hf.2` (`R2 -> R3` Local AOT, `Schema B` & `HM-12` Verified) | **Next Active Track:** `0.3.0` (Smart Isometric Widescreen, `60–240+ Hz`, `Vulkan`/`ParallelCpu` & `hdpacks\`)

```mermaid
flowchart LR
    V010["v0.1.0 · R1 Scaffold\n(Shipped 2026-11-14)"] --> V011["v0.1.1 · R2 Title Boot\n(Shipped 2026-11-14)"]
    V011 --> V020["v0.2.0-hf.2 · Local AOT, Schema B & HM-12\n(Shipped 2026-11-15)"]
    V020 --> V030["v0.3.0 · Smart Isometric Wide & 60-240+ Hz\n(Next Lockstep)"]
    V030 --> V040["v0.4.0 · Pure Static R3 & DualShock\n(Lockstep)"]
    V040 --> V100["v1.0.0 · Gate #2 Gold\n(10-Fixture + Playthrough)"]
    V100 --> V200["v2.0.0 · 10-Platform Summit\n(recomp-achievements)"]
```

---

## 1. North Star Goal

Deliver a **100% Pure Simulation + Presentation Modernization** clean-room PlayStation 1 static recompilation of *Harvest Moon: Back to Nature* (`SLUS-01115`) as the second lockstep proving ground (**Gate #2**, alongside `KingsFieldRecomp`) on `reStation` and `reEngine`.
- **`1.0.0` (Going Gold):** Native Windows `x64` playability through Year 3 evaluation and credits at `60–240+ Hz` with Smart Isometric `16:9`/`21:9` framing, DualShock analog & rumble, Dual-Slot `BASLUS-01115` `.mcr` memory cards, `<dataDir>\hdpacks\` texture support, `10/10` tri-backend fixture parity (`opengl`, `vulkan`, `parallelCpu`), and explicit Stream playthrough sign-off.
- **`2.0.0` (Cross-Platform Summit):** Portable saves and clean-room `recomp-achievements` mastery across `10` `hostRid` platforms with zero bundled retail media and zero external third-party achievement clients.

---

## 2. Active In-Dev Milestone (`v0.2.0-hf.2` Shipped -> Next: `v0.3.0` Lockstep)

`v0.2.0-hf.2` (`T1`–`T7` + doc/history parity on top of `v0.2.0-hf.1`) shipped on `2026-11-15` (`@dean` Gate 2 `PASS`, `72/72` Release `/warnaserror` tests, and `@inspecter` Isolated OS-Temp QA #5 `PASS`; moved into `## 4. Completed Milestones`). Next active sprint awaits upstream `reStation v0.3.0` Wave 0 SDKs and `/plan` Gate 1 approval:

- [ ] **Pre-Sprint Gate (`v0.3.0` Intake):** Freeze `<dataDir>\hdpacks\` (no `.snowpak`) + `IsometricViewportProfile` schemas under `Standard 18` (`/define`) and lock the `v0.3.0` blueprint in `Dev\docs\plans\` once `reStation v0.3.0` SDKs land.

> [!IMPORTANT]
> Pre-1.0 versions advance by `PATCH+1` by default (`Standard 03`); promoting `0.1.1 -> 0.2.0` (`MINOR`) was explicitly approved by Stream on `2026-11-15` via `/grill-me`, `v0.2.0-hf.1` shipped the verified `HM-12` offline suite discovery fix, and `v0.2.0-hf.2` completed historical doc/report retired-harness scrubbing and lockstep release alignment.

---

## 3. Upcoming Horizons (`v0.3.0` $\rightarrow$ `v0.4.0` $\rightarrow$ `v1.0.0` $\rightarrow$ `v2.0.0`)

### `v0.3.0` — Smart Isometric `16:9`/`21:9`, `60–240+ Hz`, `Vulkan` / `ParallelCpu` & `hdpacks\`
- Schema freeze for `<dataDir>\hdpacks\` (explicitly banning `.snowpak`) + `IsometricViewportProfile` camera/cull settings.
- Adopt `reStation v0.3.0`: `"vulkan"` (`ExitCode = 6`) & bit-exact `"parallelCpu"`, OpenGL `StoreImage`/`MoveImage`/`GP0(E6h)`/`ABR` parity, outdoor isometric `16:9`/`21:9` widening with `<= 320 px` indoor room clamping & `4:3` HUD lock, `p11_animl` (`x >= 0x140`) VRAM protection, stride-aware `60–240+ Hz` interpolation (`480i` suppress + `0x180..0x1AA` XA fade attenuation), and `<dataDir>\hdpacks\` runtime hooks.

### `v0.4.0` — `100%` Pure Static `R3` Parity, DualShock & Memory Cards
- Schema freeze for `DualShockActuatorConfig` + `BASLUS-01115` `MemCardSlotProfile`.
- Promote all `SLUS-01115` images (`jit=0, threadedIr=0, interp=0`, `isR4PromotionReady = true`), add `360°` DualShock analog (`0x5C..0xA4` deadzone) + rumble (`0x42–0x4D`), isolate Slot 1 (`bu00:`) / Slot 2 (`bu10:`) `.mcr` saves (`--save-dir`, `uStation --open --wait`), certify all `4` core oracle fixtures (`boot_title`, `farm_turnip_field`, `town_dual_slot_transition`, `part9_vab_xa_audio`), and verify Year-3 credits parity.

### `v1.0.0` — Going Gold (`reStation` Gate #2)
- Dual certification gate: automated `10/10` multi-overlay/seasonal tri-backend fixture pass (`opengl`, `vulkan`, `parallelCpu`) plus explicit human playthrough sign-off across North American `SLUS-01115`.

### `v2.0.0` — Cross-Platform Summit & First-Party `recomp-achievements`
- Portable saves and `recomp-achievements` triggers evaluated cleanly at simulation tick-end (`InSubTickRender == false`) across `10` `hostRid` platforms (`reEngine` toast + `uStation` mastery vault; zero external third-party achievement clients).

---

## 4. Completed Milestones

- [x] **`v0.2.0-hf.2`, `v0.2.0-hf.1` & `v0.2.0` (`R2 -> R3` Local AOT, `Schema B` Controls, `HM-12` Fix & Hygiene, 2026-11-15):**
  - Plan Receipt: [`0.2.0.2026-11-15.md`](Dev/docs/plans/0.2.0.2026-11-15.md) | Isolated QA #5 Receipt: [`0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md`](Dev/docs/reports/archive/0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md)
  - [x] **T1 — Clean-Room Distribution & `v0.2.0-hf.2` Upstream Foundation/Engine Contracts (`HM-01`, `HM-04`):** Eliminated `869` tracked `*.g.cs` files and loose `2.92 MB` DLL; locked `reEngine v0.2.1-hf.1` / `reStation v0.2.7` (`compatibleEngineTrack: "0.2.x"`) / `Foundation v0.4.1-hf.1` contracts and `<dataDir>\modules\hmbacktonature-recomp\` isolation.
  - [x] **T2 — On-Demand `<dataDir>\cache\` AOT with Resident PsyQ SDK `.text` Lifting & Collectible RyuJIT:** Lifted resident `SLUS-01115` + PsyQ SDK `.text` (`0x80010000`–`0x8005E800`, `0x4E800` B / `1,682` entries) into local `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll`, wired collectible `AssemblyLoadContext` (`0x800B7E20` / `0x8012DDE8`), `"OVLY"` QuickSaves, and `--jit-bringup` (`ExitCode = 5`, `bringup.profile.json`).
  - [x] **T3 — Standard 09 §8.4 `Schema B` Native Controls & Title `"PRESS START"` Fix (`HM-09`, `HM-11`):** Delivered `15` `Schema B` rows (`21` atomic `actionId`s), `INativeGameActionHook` (`SplashOverlayId = 0x01U`, `TitleOverlayId = 0x0DU`, phase `0x1D` `"PRESS START"` -> `Start` `0x0800`), `controllerDpadMode` (`"quickActions"`), and `isometricMoveMode` (`"cropGrid"`).
  - [x] **T4 — Default `4:3` Aspect & Live `reStation v0.2.7` Rendering Improvements (`HM-07`, `HM-08`, `HM-10`):** Defaulted `isWidescreen16By9 = false` (`4:3`) and `frameRateMode = "original"` (`schemaVersion: 2`), returned `false` on `IRecompWidescreenProvider` for `v0.2.0`, and adopted live `Software <-> OpenGL 3.3` hot-swap + pooled GL VRAM queue + GPU-composited drawer.
  - [x] **T5 — `4`-Pillar Installer Alignment, `HM-12` Discovery Fix & `APP_ISOLATED_TEST=1` Containment:** Upgraded installer/launcher to Tier A 5-Folder layout (`AppEnvironment`, `InstallerRuntimeContext`, `<suiteRoot>\reEngine\engines` + `settings.json` offline suite discovery, `--profile` normalization, `--tray-only`/`--verify`, signed `AllowAutoStart = false` setup).
  - [x] **T6–T7 — `0`-Warning Tests, Historical Doc Parity, Gate 2, Isolated `APP_ISOLATED_TEST=1` QA #5 & Release:** Passed `72/72` Release `/warnaserror` tests (`0` warnings), `@dean` Gate 2 `PASS`, single-pass `Installers\` & `Releases\` (`audit_installer.ps1` `Passed: True`), `@inspecter` isolated OS-temp QA #5 `PASS` (bare `--verify` & `--suite-dir` `ExitCode = 0` without `--reengine-dir`, Cold/Warm AOT, `OpenGL` `4:3` `360`f, Enhanced `120 FPS`, `--jit-bringup` `ExitCode = 5`, `TEMP_EXISTS_AFTER_PURGE=False`, `RETAIL_ROM_COUNT=0`, `0` host delta), scrubbed historical plans/reports/`CHANGELOG.md`/`Builds\v0.1.1\AGENTS.md`, deleted `4` stale `swarm-devv-*` branches, and synced Root Quartet, Manual Shelf & GitHub Release.
- [x] **`v0.1.1` (`R2` Playable Slim Module & Title Screen Boot, 2026-11-14):**
  - Plan Receipt: [`0.1.1.2026-11-14.md`](Dev/docs/plans/0.1.1.2026-11-14.md)
  - Aligned `Dev\Directory.Build.props` to `.NET 8.0` (`net8.0`), synced `reStation v0.1.5` + `reEngine v0.1.3` + `Foundation v0.3.1` SDKs, and set `module.recomp.json` (`HMBackToNatureRecomp.recomp.dll`).
  - Statically lifted all `14` `SLUS-01115` executables (`2,575` named game functions across `869` `<= 320 LOC` `.g.cs` files) and wired `AFilePartitionTable`, `.text`-scoped `DualSlotOverlayTracker` + `"HMOV"` v1 `"OVLY"` chunk codec (`56`-B `.bss` exclusion), `IsometricVramGuard`, `Part9SoundbankInspector`, and read-only `Slus01115SubTickHook`.
  - Delivered `"Harvest Moon Modern PC"` `16`-action 3-tier controls (`IsGameplayContextActive` + `F1 -> Keybinds` + `useGlobalFormatRules = true`), modular `< 2 MB` `HMBackToNatureRecomp.exe` with recursive `data\rom\<subDir>\` auto-discovery, and signed 4-pillar `HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe` (`AllowAutoStart = false`, embedded `reEngine v0.1.3` + `reStation v0.1.5` bootstraps, preserves `data\rom\` + `saves\`).
  - Passed `67/67` synthetic xUnit tests (`0` warnings), live `1,200`-frame `4x OpenGL 3.3 Core` Title Screen boot + `F1 -> Keybinds` script capture, fail-closed containment (`Exit 3`), immediate retail purge (`RETAIL_LEAK_COUNT = 0`), and `decomp.manifest.json` `R2.passed = true` (`2026-11-14T21:58:59.410Z`).
- [x] **`v0.1.0` (`R1` Architecture & Clean-Room Scaffold, 2026-11-14):** Scaffolded clean-room 5-folder `Tier A` layout, `module.recomp.json`, `byo_media_sha256.json`, vector/icon assets, Root Quartet, 4-Doc Manual Shelf, and 5-root `HMBackToNature-Recomp.code-workspace` linked to `HarvestMoonBackToNature-PlayStation` (`D4/S4`), clearing `R1` verification (`20/20 PASS`; [`0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md`](Dev/docs/reports/archive/0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md)).

---

## 5. Icebox & Explicit Exclusions

- **Gameplay Alterations:** Permanently excluded — *HMBackToNature-Recomp* enforces **100% Pure Simulation** (no stamina, clock, rucksack, pricing, or RNG cheats, and no unshipped co-op).
- **Non-USA Editions (`SLPS-03059` *For Girl* / `SLES` PAL):** Explicitly out of scope for `v1.0.0` (`SLUS-01115` only).
- **Bundled Retail Content or BIOS & External Achievement Clients:** Zero copyrighted ROMs, disc containers, textures, BIOS images, or external third-party achievement integrations will ever ship in this repository.
