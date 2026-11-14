# HMBackToNature-Recomp — End-User Guide (`v0.1.0`)

**Status:** `v0.1.0` (`R1` Pre-Playable Scaffold & Verification Contracts; `v0.1.1+` Catch-Up Next) · **Target Media:** North American *Harvest Moon: Back to Nature* (`SLUS-01115`)

> [!NOTE]
> `HMBackToNature-Recomp` is currently at **`v0.1.0` (`R1`)** — the verified clean-room Tier A scaffold, module contract, icon suite, and BYO retail SHA-256 baseline. Playable execution lands in **`0.1.x` (`v0.1.1+`)** and marches 1:1 with [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) & [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/README.md) through `v0.2.0` (`RyuJIT Overlays`) $\rightarrow$ `v0.3.0` (`Vulkan`/`ParallelCpu`/Smart Isometric `21:9`/`hdpacks\`) $\rightarrow$ `v0.4.0` (`100%` Static `R3` + DualShock + Saves) $\rightarrow$ `v1.0.0` (Going Gold Gate #2).

## 1. Clean-Room Bring-Your-Own-Disc & Pure-Simulation Policy
No copyrighted Sony or Victor/Natsume/Marvelous game files, `A_FILE.BIN` containers, music banks, replacement textures, or PS1 BIOS ROMs are included in Git, `Installers\`, or `Releases\`. Gameplay remains **100% authentic PS1 simulation** (no stamina, clock, rucksack, RNG, or co-op edits). Starting in `v0.1.1+`, you supply your own retail North American `SLUS-01115` copy (`.cue`/`.bin`, `.chd`, `.iso`, `.zip`, `.7z`, or pre-extracted files).

## 2. Canonical Preload Directory (`data\rom\`)
Place your verified retail `SLUS-01115` disc files (or launch with `--disc <path>` / `--preload-media <path>` once `v0.1.1+` ships) into **`data\rom\`** (auto-probed in `.cue > .chd > .iso > .bin > .img` priority):
- **Installed builds:** `<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\` *(preserved automatically alongside `saves\*.mcr` across upgrades/uninstalls)*
- **Sandbox testing:** `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox\data\rom\`
- **Portable builds:** `Builds\v<Version>\data\rom\`

## 3. Clean-Room Asset Verification & Planned Enhancement Packs
- All `9` required retail `SLUS-01115` files (`SYSTEM.CNF`, `SLUS_011.15`, `A_FILE.HDT`, `A_FILE.BIN`, `STR\01..04.XA`, and `license_data.dat`) are verified locally against SHA-256 digests in [`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json).
- **Optional User HD Packs (`v0.3.0+`):** Drop clean-room user-authored texture/portrait packs into `<dataDir>\hdpacks\` (`0` assets bundled; no legacy `.snowpak` files).
