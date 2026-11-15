# HMBackToNature-Recomp — Strategic Roadmap (`0.1.x` $\rightarrow$ `2.0.0`)

**Updated:** `2026-11-15` | **Current Shipped Version:** `0.1.1` (`R2` Title Screen Boot Verified) | **Active Track:** `0.2.0` (`R3` Playable Loop, AOT & `Schema B` Controls)

```mermaid
flowchart LR
    V010["v0.1.0 · R1 Scaffold\n(Shipped 2026-11-14)"] --> V011["v0.1.1 · R2 Title Boot\n(Shipped 2026-11-14)"]
    V011 --> V020["v0.2.0 · RyuJIT/AOT, Playtest Fixes & Schema B\n(Active)"]
    V020 --> V030["v0.3.0 · Smart Isometric Wide & 60-240+ Hz\n(Lockstep)"]
    V030 --> V040["v0.4.0 · Pure Static R3 & DualShock\n(Lockstep)"]
    V040 --> V100["v1.0.0 · Gate #2 Gold\n(10-Fixture + Playthrough)"]
    V100 --> V200["v2.0.0 · 10-Platform Summit\n(recomp-achievements)"]
```

---

## 1. North Star Goal

Deliver a **100% Pure Simulation + Presentation Modernization** clean-room PlayStation 1 static recompilation of *Harvest Moon: Back to Nature* (`SLUS-01115`) as the second lockstep proving ground (**Gate #2**, alongside [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/README.md)) on [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) and [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md).
- **`1.0.0` (Going Gold):** Native Windows `x64` playability through Year 3 evaluation and credits at `60–240+ Hz` with Smart Isometric `16:9`/`21:9` framing, DualShock analog & rumble, Dual-Slot `BASLUS-01115` `.mcr` memory cards, `<dataDir>\hdpacks\` texture support, `10/10` tri-backend fixture parity (`opengl`, `vulkan`, `parallelCpu`), and explicit Stream playthrough sign-off.
- **`2.0.0` (Cross-Platform Summit):** Portable saves and clean-room `recomp-achievements` mastery across `10` `hostRid` platforms with zero bundled retail media and zero external third-party achievement clients.

---

## 2. Active In-Dev Milestone (`v0.2.0` — Collectible RyuJIT/AOT, Playtest Fixes & `Schema B` Controls)

Combines the deferred `v0.1.2` boot pacing/UI polish ([`0.1.1.20261114_165859`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.20261114_165859.-.sandbox-verification-pass.md)), public-readiness/AOT remediation ([`0.1.1.2026-11-14_2115`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.2026-11-14_2115.-.recomp-leak-aot-runtime-and-public-readiness.md)), and the 6-point playtest report ([`0.1.1.2026-11-15_0325`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.2026-11-15_0325.-.playtest-gl-stall-joypad-aspect-and-schema-b-controls.md)) into a single locked blueprint [`0.2.0.2026-11-15.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/plans/0.2.0.2026-11-15.md):

- [ ] **T1 — Clean-Room Distribution & `v0.2.0` Upstream Foundation/Engine Contracts (`HM-01`, `HM-04`):** Zero tracked `*.g.cs` retail logic (`869` files eliminated + `git-filter-repo` history scrub), `.decomp` SHA-256 ROM gating, `reEngine v0.2.0` / `reStation v0.2.0` (`compatibleEngineTrack: "0.2.x"`) lockstep, and `<dataDir>\modules\hmbacktonature-recomp\` isolation.
- [ ] **T2 — On-Demand `<dataDir>\cache\` AOT with Resident PsyQ SDK `.text` Lifting & Collectible RyuJIT:** Lift resident `SLUS-01115` + PsyQ SDK `.text` (`0x80010000`–`0x8004FFFF`) from the user's BYO ROM into gitignored `<dataDir>\cache\HMBackToNatureRecomp.Generated.dll`, run dual-slot collectible `AssemblyLoadContext` (`0x800B7E20` / `0x8012DDE8`), fix OpenGL multi-second frame stalls & VBlank boot pacing, and wire `"OVLY"` QuickSave chunks + `--jit-bringup`.
- [ ] **T3 — Standard 09 §8.4 `Schema B` Native Controls & Title `"PRESS START"` Fix (`HM-09`, `HM-11`):** Implement all `15` `Schema B` farming/life-sim rows (`21` atomic `actionId`s, `int[<=3]` + `modernControllerBindings`), `INativeGameActionHook` routing into verified `SLUS-01115` (`OVL_part27_id0c` `"PRESS START"` `0x800B8698` -> `Start` `0x0800`, `OVL_part11_id06` field handlers), `controllerDpadMode` (default `"quickActions"`), `isometricMoveMode` (default `"cropGrid"`), and `0x8005E874` -> farm gameplay transition verification.
- [ ] **T4 — Default `4:3` Aspect & Live `reStation v0.2.0` Rendering Improvements (`HM-07`, `HM-08`, `HM-10`):** Default `isWidescreen16By9 = false` (`4:3` pillarbox) + `IRecompWidescreenProvider` returning `false` in `v0.2.0` (preserving Smart Isometric `16:9` for `v0.3.0`), while consuming `reStation v0.2.0` live `Software <-> OpenGL 3.3` hot-swap, pooled GL VRAM queue, `1060x34` compact `F3` HUD strip, and GPU-composited Software drawer UI.
- [ ] **T5–T7 — `4`-Pillar Installer Alignment, `0`-Warning Tests, PII Scrub, Sandbox Sign-Off & Docs Parity:** Upgrade installer/launcher to `Foundation v0.4.0` + `Standard 09` `4`-pillar dark chrome (`RETAIL_LEAK_COUNT = 0`), run unit tests (`Release`, `0` warnings) and `Sandbox\ --visible-test` verification, and sync Root Quartet, Manual Shelf, and Notion.

> [!IMPORTANT]
> Pre-1.0 versions advance by `PATCH+1` by default (`Standard 03`); promoting `0.1.1 -> 0.2.0` (`MINOR`) was explicitly approved by Stream on `2026-11-15` via `/grill-me`.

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

- [x] **`v0.1.1` (`R2` Playable Slim Module & Title Screen Boot, 2026-11-14):**
  - Plan & Verified Pass Receipt: [`0.1.1.2026-11-14.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/plans/0.1.1.2026-11-14.md) | [`0.1.1.20261114_165859.-.sandbox-verification-pass.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.20261114_165859.-.sandbox-verification-pass.md)
  - Aligned `Dev\Directory.Build.props` to `.NET 8.0` (`net8.0`), synced `reStation v0.1.5` + `reEngine v0.1.3` + `Foundation v0.3.1` SDKs, and set `module.recomp.json` (`HMBackToNatureRecomp.recomp.dll`).
  - Statically lifted all `14` `SLUS-01115` executables (`2,575` named game functions across `869` `<= 320 LOC` `.g.cs` files) and wired `AFilePartitionTable`, `.text`-scoped `DualSlotOverlayTracker` + `"HMOV"` v1 `"OVLY"` chunk codec (`56`-B `.bss` exclusion), `IsometricVramGuard`, `Part9SoundbankInspector`, and read-only `Slus01115SubTickHook`.
  - Delivered `"Harvest Moon Modern PC"` `16`-action 3-tier controls (`IsGameplayContextActive` + `F1 -> Keybinds` + `useGlobalFormatRules = true`), modular `< 2 MB` `HMBackToNatureRecomp.exe` with recursive `data\rom\<subDir>\` auto-discovery, and signed 4-pillar `HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe` (`AllowAutoStart = false`, embedded `reEngine v0.1.3` + `reStation v0.1.5` bootstraps, preserves `data\rom\` + `saves\`).
  - Passed `67/67` synthetic xUnit tests (`0` warnings), live `1,200`-frame `4x OpenGL 3.3 Core` Title Screen boot + `F1 -> Keybinds` script capture, fail-closed containment (`Exit 3`), immediate retail purge (`RETAIL_LEAK_COUNT = 0`), and `decomp.manifest.json` `R2.passed = true` (`2026-11-14T21:58:59.410Z`).
- [x] **`v0.1.0` (`R1` Architecture & Clean-Room Scaffold, 2026-11-14):** Scaffolded clean-room 6-folder `Tier A` layout, `module.recomp.json`, `byo_media_sha256.json`, vector/icon assets, Root Quartet, 4-Doc Manual Shelf, and 5-root `HMBackToNature-Recomp.code-workspace` linked to [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/AGENTS.md) (`D4/S4`), clearing `R1` verification (`20/20 PASS`; [`0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.0.2026-11-14_0938.-.fleet-audit-remediation.md)).

---

## 5. Icebox & Explicit Exclusions

- **Gameplay Alterations:** Permanently excluded — *HMBackToNature-Recomp* enforces **100% Pure Simulation** (no stamina, clock, rucksack, pricing, or RNG cheats, and no unshipped co-op).
- **Non-USA Editions (`SLPS-03059` *For Girl* / `SLES` PAL):** Explicitly out of scope for `v1.0.0` (`SLUS-01115` only).
- **Bundled Retail Content or BIOS & External Achievement Clients:** Zero copyrighted ROMs, disc containers, textures, BIOS images, or external third-party achievement integrations will ever ship in this repository.
