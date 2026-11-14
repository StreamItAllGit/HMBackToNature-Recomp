# Features & Lockstep Checklist — HMBackToNature-Recomp

## Implemented (`v0.1.0` — `R1` Scaffold & Clean-Room Contracts)
- [x] **Tier A 6-Folder Scaffold (`<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp`):** `Archive\`, `Builds\`, `Dev\`, `Installers\`, `Releases\`, `Sandbox\` (incl. `Sandbox\data\rom\`), clean-room `.gitignore` (`**/data/rom/`, `data/rom/`, `*.bin`, `*.xa`, `*.7z`), and `active.state` (`RECOMP`, `0.1.0`).
- [x] **Bidirectional `Tier R` <-> `Tier A` Link (`R1`):** Spawned from `D4/S4`-verified [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) with synchronized [`Dev/decomp.manifest.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/decomp.manifest.json) (`currentRecompTier = "R1"`, `goalRecompTier = "R3"`).
- [x] **`reStation` / `reEngine` Module Contract (`Dev/module.recomp.json`):** `ReStationModuleManifest` DTO binding `moduleId = "hmbacktonature-recomp"`, `engineId = "reStation"`, `compatibleEngineTrack = "0.1.x"`, `preloadRomDir = "data/rom"`, `9` retail `SLUS-01115` SHA-256 entries, and `4` deterministic `SaveStateFixtureSpec` targets.
- [x] **Original Clean-Room Icon Suite (`Dev/assets/`):** Vector `.svg`, `256x256` RGBA `.png`, and multi-size `.ico` (`16, 32, 48, 256` px).
- [x] **5-Root Lockstep Workspace (`Dev/HMBackToNature-Recomp.code-workspace`):** Mounts module `Dev`, upstream `Corpus/readable` + `Dev`, `reStation\Dev`, and `reEngine\Dev` with zero-error `clangd`.

## Planned Milestones (`v0.2.0` -> `v2.0.0`)
- [ ] **`v0.2.0` (`R2` Disc Ingestion & Dual-Slot Boot Fixture):** Retail `SLUS-01115` BYO verification via `Foundation.Retro`, `A_FILE.HDT`/`A_FILE.BIN` partition mount, Slot A (`0x800B7E20`) + Slot B (`0x8012DDE8`) overlay loader, and `boot_title` headless frame parity.
- [ ] **`v0.3.0` (Full Lift & Audio Synthesis):** `2,575` named game functions lifted/wired onto `reStation`, Part 11 + Slot B co-residency (`Parts 15, 30`), `0x0E` sprite/TIM VRAM cache, and Part 9 `pBAV`/`pQES` + `STR/01..04.XA` audio parity.
- [ ] **`v0.4.0` (`R3` Playable Parity & Multi-Scene Fixtures):** Full playable farm, town, festival, and indoor transitions with `4/4` deterministic save-state fixture checksums passing.
- [ ] **`v1.0.0` (`win-x64` Gold — `reStation v1.0.0` Gate #2):** Signed `.recomp` module package launched cleanly by `reEngine` against canonical `reStation` v1.0.0 alongside `KingsFieldRecomp` Gate #1.
- [ ] **`v2.0.0` (`10`-Platform Summit & Achievements):** `10`-platform NativeAOT parity + First-Party `.recomp` Achievements (zero external RA calls).
