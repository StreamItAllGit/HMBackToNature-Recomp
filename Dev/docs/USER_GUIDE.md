# HMBackToNature-Recomp — End-User Guide (`v0.1.0`)

**Status:** `v0.1.0` (`R1` Pre-Playable Scaffold & Verification Contracts) · **Target Media:** North American *Harvest Moon: Back to Nature* (`SLUS-01115`)

> [!NOTE]
> `HMBackToNature-Recomp` is currently at **`v0.1.0` (`R1`)** — the verified clean-room Tier A scaffold, module contract, icon suite, and BYO retail SHA-256 definition milestone. Playable runtime execution lands sequentially through `v0.2.0` (`R2`) $\rightarrow$ `v0.4.0` (`R3`) $\rightarrow$ `v1.0.0` (with [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) + [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md)).

## 1. Clean-Room Bring-Your-Own-Disc Policy
No copyrighted Sony or Victor/Natsume/Marvelous game files, `A_FILE.BIN` containers, music banks, or PS1 BIOS files are included in `Installers\` or `Releases\`. When runtime milestones ship (`v0.2.0+`), you supply your own retail North American `SLUS-01115` copy (`.bin`/`.cue`, `.iso`, `.chd`, `.zip`, `.7z`, or pre-extracted files).

## 2. Canonical Preload Directory (`data\rom\`)
Place your verified retail `SLUS-01115` disc files (or launch with `--disc <path>` once `v0.2.0` ships) into **`data\rom\`**:
- **Installed builds:** `<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\` *(preserved automatically across future upgrades)*
- **Sandbox testing:** `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox\data\rom\`
- **Portable builds:** `Builds\v<Version>\data\rom\`

## 3. Clean-Room Asset Verification
All `9` required retail `SLUS-01115` files (`SYSTEM.CNF`, `SLUS_011.15`, `A_FILE.HDT`, `A_FILE.BIN`, `STR\01..04.XA`, and `license_data.dat`) are checked against SHA-256 digests in [`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json).
