# HMBackToNature-Recomp — Roadmap & Milestones

> Maintained by `@tessa` (Gate 0 `/scope` verified with `@dean`, `@pland`, `@inspecter`). Tracks the North Star goal (`v1.0.0` Going Gold + `v2.0.0` Summit), `v0.1.0` shipped `R1` scaffold baseline (`Active PATCH+1 Target: v0.1.1`), upcoming stepping stones (`v0.2.0` $\rightarrow$ `v0.4.0`), completed releases, and Icebox non-goals. `HMBackToNature-Recomp` serves as **Proving Ground / Gate #2** gating [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/ROADMAP.md) promotion to `v1.0.0`.

---

## 1. North Star Goal
Deliver the flagship clean-room **`R3`** `.recomp` native Windows (`x64`) PC port of *Harvest Moon: Back to Nature* (North American **`SLUS-01115`** only) powered cleanly by [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) (`v1.0.0`) + [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) (`v1.0.0`), with `isR4PromotionReady = true`:
- **100% Pure Simulation + Presentation Modernization (Parity with [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/ROADMAP.md)):** Never alter stamina/fatigue, clock speed, crop/animal RNG, rucksack capacity, economy prices, or co-op gameplay — layer Smart Isometric `16:9` / `21:9` presentation (outdoor camera/culling expansion with `<= 320 px` compact indoor room edge-clamping and `4:3` HUD/dialogue/portrait safe-zones), `60–240+ Hz` `ISubTickFrameHook` interpolation (dynamically respecting `sys_set_vsync_stride` and zero guest-RAM mutation), `1x`–`8x` PGXP (`"opengl"` / `"vulkan"` / `"parallelCpu"`), optional clean-room `<dataDir>\hdpacks\` (`0` bundled assets), modern inputs, DualShock analog/rumble, and quick-saves cleanly on top.
- **Turnkey Zero-Daemon Packaging:** Branded thin launcher (`HMBackToNatureRecomp.exe` + [`HMBackToNature-Recomp.ico`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.ico)) + slim `module.recomp.json` inside a signed 4-pillar installer (`AllowAutoStart = false`, canonical `--engine-dir` `Sandbox\` isolation) that bootstraps `reEngine` + `reStation` without clobbering `data\rom\`, `saves\`, or shared engines, and supports `uStation --open --wait`.
- **`v2.0.0` Multi-Platform & First-Party Achievements Horizon:** Scale across all `10` `hostRid` targets via `reEngine`/`reStation v2.0.0`, ship a **First-Party `.recomp` Achievement & Mastery System** (`IRecompAchievementProvider`, `manifestType: "recomp-achievements"`, evaluated strictly at committed simulation tick-end with `InSubTickRender == false`; zero RetroAchievements.org / `[redacted-external-decomp]` calls), and keep optional standalone `R4`/`R5` zero-emulation graduation clean.

---

## 2. Active In-Dev Milestone (`v0.1.0` `R1` Scaffold Baseline $\rightarrow$ Next Target: `v0.1.1+` `0.1.x` Playable Catch-Up)
- **Current Baseline:** `v0.1.0` (`2026-11-14`, commit `7d974ac`) — `R1` Tier A 6-folder scaffold, clean-room SHA-256 contracts, and `Tier R` [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4/S4`) link (`0` C# files authored yet).
- **Active `PATCH+1` Catch-Up Target (`0.1.x` on [`reStation v0.1.1`](<WORKSPACE_ROOT>/Personal/reStation/README.md) + [`reEngine v0.1.1`](<WORKSPACE_ROOT>/Personal/reEngine/README.md)):** Bring `HMBackToNature-Recomp` up to playable slim `.recomp` parity alongside `KingsFieldRecomp v0.1.3` before advancing to `v0.2.0` (`MINOR` bumps remain gated on **Explicit Stream Sign-Off** per [Standard 03](<WORKSPACE_ROOT>/Personal/_DevBible/03_VERSIONING_AND_RELEASES.md)):
  - [ ] **T1 — `.NET 8.0` ABI Alignment, `Dev\lib\` SDK Pin & `A_FILE` + Dual-Slot Loader:** Align [`Directory.Build.props`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/Directory.Build.props) from `net10.0` to **`net8.0`** (matching `SharedLibs\reStation\v0.1.1\`, reserving `.NET 10.0` for `R4`/`R5`), pin `Dev\lib\sdk-manifest.json` (`Foundation v0.3.1`, `reEngine v0.1.1`, `reStation v0.1.1`), sync [`module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) (`engineVersion: "0.1.1"`, `entryAssembly: "HMBackToNatureRecomp.recomp.dll"`, `moduleTypeName: "HMBackToNatureRecomp.Module.HMBackToNatureGameModule"`), enforce the `9`-file `SLUS-01115` SHA-256 BYO disc gate + `data\rom\.keep`, parse `A_FILE.HDT`/`A_FILE.BIN` (`32` partitions), and wire Dual-Slot `IOverlayRecompModule` dispatch (`Slot A` `0x800B7E20` incl. Part 11 `.text 0x800BBC34..0x80121780` + co-resident `Slot B` `0x8012DDE8` Parts 15 & 30) keyed strictly to `.text` sub-spans (avoiding mutable `.bss` and the `56`-byte `0x8012DDE8..0x8012DE20` overlap). *(Track additive `reStation` `DiscExeLoader` / GL `StoreImage` / `MoveImage` / `GP0(E6h)` / SPU fade reports cleanly in `reStation\Dev\docs\reports\` or verified `PATCH+1` drops.)*
  - [ ] **T2 — `2,575`-Fn Lift (`14` Executables in `<= 270 LOC` Slices):** Lift `SLUS_011.15` + all `13` overlays (`3,828` total / `2,575` named game functions) into `HMBackToNatureRecomp.Generated` partitioned by binary folder (`<= 400 LOC` cap, `IReStationCpu` / `IOverlayRecompModule`).
  - [ ] **T3 — `0x0E` Sprite Pack, `.TIM` VRAM Bridge & `ISubTickFrameHook` Seam:** Implement clean-room `0x0E` 5-table sprite pack validation (`Parts 14, 18, 20, 22, 24, 26`), `.TIM` (`4/8/16bpp`) verification, `4:3` HUD-safe `IsometricAspectPatch`, and initial `ISubTickFrameHook` reading live `sys_get_vsync_stride` (`g_gfx_state_8005e274`).
  - [ ] **T4 — Part 9 `pBAV`/`pQES` & `STR/01..04.XA` Audio Bridge:** Wire `Part 9` concatenated soundbank/SEQ parity and `STR/01..04.XA` (`2,336`-byte Mode 2 Form 2) streaming checks (`XaDrops == 0`, `AudioUnderruns == 0`, noting `SLUS-01115` is `1`-track Mode 2 with `0` Redbook CD-DA tracks).
  - [ ] **T5 — Thin Launcher, `BASLUS-01115` `.mcr` Slot 1, Synthetic xUnit Suite & Signed Bootstrap Installer:** Ship branded `HMBackToNatureRecomp.exe` (`--engine-dir`, exit codes `{0, 1, 2, 3, 4, 130}`), Slot 1 `bu00:` `BASLUS-01115` `.mcr` + `"RST1"`/`"RSTX"` wiring, `100%` synthetic `Dev\tests\`, and signed 4-pillar `HMBackToNature-Recomp-Setup-v0.1.1-win-x64.exe` (`AllowAutoStart = false`, bootstrapping `reEngine`+`reStation v0.1.1`, preserving `data\rom\` & `saves\`).

---

## 3. Upcoming Milestones

```mermaid
flowchart LR
    V010["v0.1.0 (Baseline)\nR1 Scaffold & Contracts"] --> V011["v0.1.1+ (Active 0.1.x)\nA_FILE + Lift + Thin Module"]
    V011 --> V020["v0.2.0 (Next Minor)\nRyuJIT Overlays + --jit-bringup"]
    V020 --> V030["v0.3.0\nVulkan/ParallelCpu + Isometric 21:9 + hdpacks"]
    V030 --> V040["v0.4.0 (Phase 2 Swarm)\n100% Static R3 + DualShock + Year 3"]
    V040 --> V100["v1.0.0 (Going Gold win-x64)\n10-Fixture Cert + Stream Playthrough Gate"]
    V100 --> V200["v2.0.0 (North Star)\n10-HostRid + 1st-Party Achievements / R4-R5"]
```

### `v0.2.0` — Dynamic Overlay JIT, Dual-Slot Epoch Coherence & `--jit-bringup` *(Pending Stream `MINOR` Sign-Off)*
- **Upstream Track:** Consumes [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/ROADMAP.md) `v0.2.0` + [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/ROADMAP.md) `v0.2.0` (`<dataDir>\modules\hmbacktonature-recomp\` storage isolation).
- **Schema Gate (`/define` at Gate 1):** Register `bringup.profile.json` structural keys (`codeSha256Hex`, `entryPc`, `codeSizeBytes`, `overlayId`, `indirectJumpTargets`), exit codes `4..6` in Standard 18, and early `supportedEngineTracks` (`reEngine`/`reStation v0.2.0`).
- **Planned Deliverables (`<= 270 LOC` slices):**
  - [ ] Eliminate `Slot A` (`0x800B7E20`) & `Slot B` (`0x8012DDE8`) swap stalls (`hm_cd_load_overlay_sync` / `gfx_copy_prim_backup_slot`) via `reStation v0.2.0` collectible CoreCLR RyuJIT (`4 KB`/`64B` `RamPageEpochTable` coherence scoped per slot so `Part 11` swaps of `Slot B` never invalidate caller `Part 11`) + Zero-RWX fallback readiness.
  - [ ] Wire `--jit-bringup` (`ExitCode = 5` watchdog + fast-fail diagnostic on `0x800129e8` `break 0x400` assert spins with preceding `0x80039d9c` log string) capturing structural `bringup.profile.json` (`0` retail bytes).
  - [ ] Implement full dual-slot `"RSTX"` (`"BIOS"` + `"OVLY"`) trailer roundtrips preserving co-resident Slot A + Slot B overlays and enforcing zero host allocations inside `[0x800C9000..0x801F0000)`.

### `v0.3.0` — Hardware `Vulkan`, `ParallelCpu`, Smart Isometric `16:9`/`21:9`, `60–240+ Hz` & `<dataDir>\hdpacks\` *(Pending Stream `MINOR` Sign-Off)*
- **Upstream Track:** Consumes `reStation v0.3.0` + `reEngine v0.3.0` (Sub-Page Pill Navigation + Slide-Over Drawer UX).
- **Schema Gate (`/define` at Gate 1):** Lock `aspectRatioMode` (`"4:3"|"16:9"|"21:9"`, banning `widescreenMode`, with non-destructive `schemaVersion` migration from `isWidescreen16By9`), `isHdTexturePackEnabled`, `texPage`, `clutSha256Hex`, and `rectSha256Hex`.
- **Planned Deliverables (`<= 270 LOC` slices):**
  - [ ] Certify all 4 canonical GPU backends (`"opengl"`, `"vulkan"` with `--require-backend` `ExitCode = 6`, `1x` `SHA-256` bit-exact `"parallelCpu"`, and `"software"` oracle), including GL `StoreImage` (`GP0(C0h)`), `MoveImage` `_vramMirror` sync, `GP0(E6h)` mask-bit (`0xe60002`), and full `ABR` (`0..3`) transparency for weather/shadows/Clinic/Town Map UIs.
  - [ ] **Smart Isometric `16:9` / `21:9` Presentation:** Expand outdoor isometric camera/tile/sprite culling horizontally to `16:9` / `21:9`, edge-clamp/center compact indoor rooms (`<= 320 px` Farmhouse, Barn, Coop, Greenhouse, Shops, Clinic) to prevent void bleed and protect offscreen VRAM at `x >= 0x140` (`p11_animl`), and anchor HUD/rucksack/dialogue/portraits inside the centered `4:3` safe-zone.
  - [ ] **Stride-Aware `60–240+ Hz` `ISubTickFrameHook` Smoothing:** Interpolate outdoor camera, farmer, NPCs, livestock, and particles while dynamically reading `sys_get_vsync_stride` (`1|2|3`), suppressing interpolation across `320x240 <-> 640x480` interlaced UI modes (`480i`), saving/restoring any temporary OT scratch RAM (`InSubTickRender == true` write guard), and locking `60 Hz` SPU + `0x180`/`0x182`/`0x1B0`/`0x1B2`/`0x1AA` XA fade attenuation.
  - [ ] **Clean-Room `<dataDir>\hdpacks\` Hook:** Hash-matched high-res texture/portrait/tileset override support (`0` bundled assets; replacing legacy `.snowpak` terminology).

### `v0.4.0` — `100%` Pure Static `R3`, DualShock Analog/Rumble, Unified `SIO0`/Slot 1+2 `.mcr` & Year-3 Credits *(Pending Stream `MINOR` Sign-Off)*
- **Execution Topology:** **Phase 2 Swarm** (`workspace:"share"`, contract-first shared interfaces + disjoint slice ownership after `reStation v0.4.0` lands in `SharedLibs\`); consumes `reStation v0.4.0` + `reEngine v0.4.0`.
- **Schema Gate (`/define` at Gate 1):** Lock `isRumbleEnabled`, `padPort1Type`, `padPort2Type`, `cddaVolume`, `activeDiscIndex`, `discCount`, and `supportedEngineTracks` (banning `supportedTracks` / `alsoSupportsTracks`).
- **Planned Deliverables (`<= 270 LOC` slices):**
  - [ ] **100% Pure Static `R3` Certification:** Promote every `bringup.profile.json` dynamic block across `SLUS_011.15` and all `13` overlays via `reStation`'s Tier 3 $\rightarrow$ `R3` promoter until `jitDispatchCount == 0 && threadedIrDispatchCount == 0 && interpreterFallbackCount == 0` (`isR4PromotionReady = true`).
  - [ ] **DualShock (`0x42–0x4D`), Unified `.mcr` & `uStation` Bridge:** Wire `360°` analog stick scaling around `0x80` (`0x5C..0xA4` deadzone parity with `pad_calc_analog_angle`/`magnitude`) + `PadSetAct`/`PadSetActAlign` (`0x42–0x4D`) haptic rumble (`0` guest RAM writes), unified `SIO0` `0x81` + BIOS `InitCARD`/`_bu_init` (`bu00:`/`bu10:`) isolated Slot 1/2 `BASLUS-01115-FARM0..3` saves (`4`/`10` free-block & XOR checks, clean `McxCardType` non-PocketStation reply `!= 0xc`), `--save-dir`, and `uStation --open --wait`.
  - [ ] **Full Calendar, Festivals & Endgame Parity:** Certify seasonal festivals (`Parts 8, 19, 21, 23, 25, 28, 30`), greenhouse/typhoon states, and Year-3 Evaluation $\rightarrow$ Credits (`Part 27`).

### `v1.0.0` — Going Gold (`win-x64` Flagship `R3` Release & `reStation` Gate #2) *(Explicit Stream Sign-Off Required)*
- **Upstream Track:** Consumes `reStation v1.0.0` + `reEngine v1.0.0` (`compatibleEngineTrack: "1.x"`, `supportedEngineTracks: ["0.1.x", "0.2.x", "0.3.x", "0.4.x", "1.x"]`).
- **Dual Going-Gold Certification Gate (Both Mandatory Before `0.4.x` $\rightarrow$ `v1.0.0`):**
  1. **Automated 10-Fixture Multi-Overlay/Season Suite (`Sandbox\data\fixtures\`):** `boot_title`, `farm_turnip_field`, `town_dual_slot_transition`, `part9_vab_xa_audio`, `season_summer_storm_abr`, `festival_horse_dog_race`, `clinic_storeimage_mask_ui`, `diary_dual_memcard_save`, `pocket_part31_and_slotb30`, and `winter_credits_endgame` — passing `0` errors across `"opengl"`, `"vulkan"`, and `"parallelCpu"` (`jit=0, threadedIr=0, interp=0`). *(Git-tracked `Dev\tests\` stays `100%` synthetic; local `SLUS-01115` `.rss`/`.mcr`/captures live strictly gitignored inside `Sandbox\data\fixtures\`.)*
  2. **Explicit Stream Full Playthrough Sign-Off:** Complete human playthrough sign-off from **Stream** verifying playfeel, farm/town/festival flow, `Part 9` + `STR/*.XA` audio, Smart Isometric `16:9`/`21:9`, `60+ Hz` interpolation, diary saves, and clean install/upgrade/uninstall — simultaneously certifying `reStation v1.0.0` Gate #2 alongside `KingsFieldRecomp` Gate #1.

### `v1.1.0`–`v2.0.0` — 10-Platform Parity, First-Party `.recomp` Achievements & Optional `R4`/`R5` Track
- **10-Platform `hostRid` Compatibility (`v1.1.0–v2.0.0`):** Roll out seamlessly via `reEngine`/`reStation` across `win-x64`, `linux-x64`, `osx-arm64` (`MoltenVK`), `steamos-deck`, `linux-bionic-arm64`, `ios-arm64` (`Zero-RWX`), `browser-wasm` (OPFS + `StepSingleVBlank`), `switch`, `xbox`, and `playstation` with binary-portable `.mcr` / `"RST1"`+`"RSTX"` saves.
- **First-Party `.recomp` Achievement & Mastery System (`v2.0.0` North Star):**
  - *Policy Reality:* RetroAchievements (`[redacted-external-decomp]`) prohibits whitelisting static recompilations and native PC ports — `HMBackToNature-Recomp`, `reStation`, and `reEngine` perform **zero** RetroAchievements network calls.
  - Define a clean-room first-party achievement manifest (`manifestType: "recomp-achievements"`) evaluated strictly at committed simulation tick-end (`InSubTickRender == false`) so `60–240+ Hz` smoothing never double-fires triggers, rendered via `reEngine`'s toast overlay and synced with `uStation`'s local mastery vault (`/define` gated at `v2.0.0` Gate 1).
- **Optional Post-`1.0` `R4`/`R5` Graduation:** Ships `isR4PromotionReady = true`, preserving a clean path if an independent zero-emulation `.NET 10.0` `R4`/`R5` native port is ever spun out outside `reEngine`.

### Core Failure Modes & Guardrails Tracked (`FM-HMB-01` – `FM-HMB-08`)
| ID | Failure Mode | Mitigation & Gate |
| :--- | :--- | :--- |
| `FM-HMB-01` | `A_FILE.BIN` overlays invisible to `DiscExeLoader`, mutable `.bss` hash misses, or `56` B `Slot A`/`B` (`0x8012DDE8..0x8012DE20`) overlap falls back to interpreter | Add clean-room `A_FILE.HDT` split ingestion; scope `IOverlayRecompModule` hashes strictly to `.text` sub-spans (`Part 11`, `Part 15`, `Part 30`); verify `jit=0, threadedIr=0, interp=0` (`v0.4.0`+) |
| `FM-HMB-02` | `Part 11` (`0x800e3cb8`) swapping `Slot B` invalidates caller, `hm_cd_load_overlay_sync` / `gfx_copy_prim_backup_slot` leaves stale blocks, or `"OVLY"` save-states omit slots | Trigger per-slot (`Slot A` vs `Slot B`) epoch invalidation; capture/restore multi-slot `(LoadRamAddress, TextSha256)` in `"RSTX"` `"OVLY"` trailer; zero host writes inside `[0x800C9000..0x801F0000)` |
| `FM-HMB-03` | `60–240+ Hz` stutter, 1-tick snap, or speed drift across `sys_set_vsync_stride(1\|2)` & `320x240 <-> 640x480` mode switches | Read live `0($gp)` stride in `ISubTickFrameHook`; suppress interpolation in `480i` menus & reset history on transitions; restore OT scratch RAM & lock `60 Hz` SPU + `InSubTickRender` guard |
| `FM-HMB-04` | OpenGL `GP0(C0h)` `StoreImage` pause/Town Map blackouts, `MoveImage` stale `_vramMirror` icon caches, or Clinic `GP0(E6h)` / `ABR` artifacts | Implement GL FBO readback + `_vramMirror` sync on `CopyVramRect`, pass `GP0(E6h)` mask bits & full `ABR` (`0..3`) parity vs `software` oracle |
| `FM-HMB-05` | `16:9`/`21:9` exposes black void around `<= 320 px` indoor rooms, clobbers `p11_animl` offscreen VRAM (`x >= 0x140`), or stretches `4:3` UI | Expand wide frustum only on scrolling maps with map clamp span `> 320 px`; clamp/pillarbox compact interiors; keep VRAM display origin safe & HUD/portraits in `4:3` safe-zone |
| `FM-HMB-06` | `STR/01..04.XA` blasts at 100% during `spu_start_master_fade` (`0x8001fe00`) | Wire `PsxSpu` `0x180`/`0x182` Main Vol, `0x1B0`/`0x1B2` CD Vol, and `0x1AA` CD-enable scaling (`reStation` additive drop); skip Redbook checks on `1`-track Mode 2 media |
| `FM-HMB-07` | `bu10:` Slot 2 overwrites Slot 1 `.mcr`, `McxCardType` hangs/triggers PocketStation (`0xc`), or DualShock `0x42–0x4D` mutates RAM / drifts | Isolate `slot1.mcr` (`bu00:`) vs `slot2.mcr` (`bu10:`); handle `SIO0` `0x81` + `McxCardType` standard-card exit; scale analog outside `0x5C..0xA4` around `0x80` & keep rumble hardware-only |
| `FM-HMB-08` | Retail assert stub `0x800129e8` (`break 0x400`) hangs watchdog, `.rss`/`.mcr` leaks to Git, or `net10.0` / installer clobbers `reStation` | Fast-fail `break 0x400` with preceding `printf` string in `--test-mode`/`--jit-bringup` (`Exit 1`/`5`); align `.NET 8.0` for `R1–R3`; keep `Dev\tests\` 100% synthetic & installer non-clobbering (`data\rom\` + `saves\` preserved) |

---

## 4. Completed Milestones

| Version | Date | Headline Achievement | Plan / Evidence Reference |
| :--- | :--- | :--- | :--- |
| **`v0.1.0`** | `2026-11-14` | Clean-room `Tier A` 6-folder scaffold (`Archive\`, `Builds\`, `Dev\`, `Installers\`, `Releases\`, `Sandbox\` + `Sandbox\data\rom\`), bidirectional `R1` link (`20/20 PASS`) to `D4/S4` [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`513/513` ELF32 MIPS, `8/8` LP32 host parity), `Dev\module.recomp.json` (`9` `SLUS-01115` SHA-256 digests + `4` baseline `SaveStateFixtureSpec`s), original `.svg`/`.png`/`.ico` branding, 5-root `.code-workspace`, Root Quartet, `AGENTS.md`, and 4-Doc Manual Shelf. | [`module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) \| [`FINDINGS.md`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/Dev/docs/FINDINGS.md) |

---

## 5. Icebox & Cutting-Room Floor
- **Locked Non-Goals (Anti-Feature-Creep Boundary for `v1.0.0`):**
  1. **Zero Gameplay Alterations:** No stamina/fatigue tweaks, slowed/paused clock hacks, crop/forage price edits, rucksack expansion mods, RNG overrides, or co-op farmer hacks (`100%` authentic simulation parity).
  2. **Zero Bundled Copyrighted Assets, External Decomps, or BIOS:** Never include Natsume/Victor/Marvelous/Sony disc files, `A_FILE.BIN`, `.TIM`/`.VAB`/`.XA` assets, replacement textures, or BIOS ROMs in Git, `Builds\`, `Installers\`, or `Releases\`; `[redacted-external-decomp]/[redacted-external-decomp]` and `HMBTN-[redacted-external-decomp]` remain strictly off-limits.
  3. **Zero RetroAchievements.org Integration:** Never link `[redacted-external-decomp]` or query RetroAchievements servers (first-party `.recomp` achievements land cleanly in `v2.0.0`).
- **Deferred Region Overlays (Post-`1.0` Icebox):** Japanese *Bokujou Monogatari: Harvest Moon* (`SLPS-02489`) and European `50 Hz` *Harvest Moon: Back to Nature* (`SLES-02997`) per-region overlays. *(Note: *Harvest Moon for Girl* `SLPS-03059` is a separate title tracked outside this repository.)*
