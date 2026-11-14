# HMBackToNature-Recomp

**Version:** `0.1.1` (`2026-11-14` · `R2` Title Screen Boot Verified) | **Engine Stack:** `reStation v0.1.5` (`0.1.x`) · `reEngine v0.1.3` · `Foundation v0.3.1` | **Platform:** Windows `x64` (`.NET 8.0`)

Clean-room static PlayStation 1 recompilation module for the North American retail release of *Harvest Moon: Back to Nature* (`SLUS-01115`). Built as the second lockstep proving ground (**Gate #2**, alongside [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/README.md)) on [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) and [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md), consuming the read-only [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4/S4`) research oracle without bundling any retail assets.

> [!NOTE]
> **100% Pure Simulation + Presentation Modernization:** Stamina, game clock, rucksack limits, shipping prices, RNG, and unshipped co-op remain completely authentic to retail `SLUS-01115`. `v0.1.1` achieves verified `R2` `OpenGL 3.3 Core` Title Screen execution (`1,200` frames, `67/67` unit tests, zero warnings, `RETAIL_LEAK_COUNT = 0`).

---

## 1. Key Capabilities (`v0.1.1`)

- **Complete Static Lift (`2,575` Game Functions / `14` Modules):** [`HMBackToNatureModuleCatalog`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Generated/HMBackToNatureModuleCatalog.cs) registers primary `SLUS_011.15` (`0x80010000`, `pc0 = 0x80011278`) plus `13` co-resident `A_FILE` overlays (`Parts 8, 10, 11, 15, 17, 19, 21, 23, 25, 27, 28, 30, 31`) across `869` generated `.g.cs` files (`<= 320 LOC` each).
- **Virtual Disc, Dual-Slot Overlay & Guard Subsystems:**
  - `32`-partition `A_FILE.HDT`/`A_FILE.BIN` (`133,935,104` B) reader ([`AFilePartitionTable.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs)) and `.text`-scoped Dual-Slot tracker (`Slot A` `0x800B7E20` Part 11 + `Slot B` `0x8012DDE8` Parts 15/30) with `56`-byte `.bss` overlap exclusion + `"HMOV"` v1 `"OVLY"` chunk serialization ([`DualSlotOverlayTracker.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs)).
  - `0x0E` 5-table sprite & `480i` VRAM guard ([`IsometricVramGuard.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs)), `Part 9` `pBAV`/`pQES` + Mode 2 Form 2 `STR/01..04.XA` audio validator ([`Part9SoundbankInspector.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs)), and read-only `ISubTickFrameHook` RAM guard ([`Slus01115SubTickHook.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickHook.cs)).
- **3-Tier Controls (`"Harvest Moon Modern PC"`):** `16` rebindable actions (`Tool / Action` `LClick` switching `Square` Free-Roam / `Cross` Menu via live guest RAM predicate), `F1` slide-over Keybinds drawer, `useGlobalFormatRules = true` settings migration ([`Slus01115InputProfile.cs`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs)), and `F5`/`F9` `"RST1"`+`"RSTX"` quick saves.
- **Clean-Root Launcher, Recursive BYO Discovery & Signed Installer:**
  - `< 2 MB` `HMBackToNatureRecomp.exe` ([`Builds\v0.1.1\`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Builds/v0.1.1/)) auto-discovers nested `data\rom\<subDir>\` `.cue`/`.chd`/`.iso`/`.bin` images and validates `8` required ISO entries + optional `license_data.dat` via SHA-256.
  - Signed 4-pillar [`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Installers/HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe) embeds `reEngine v0.1.3` + `reStation v0.1.5` bootstrap packages (`AllowAutoStart = false`, zero background daemons) while preserving `data\rom\` and `saves\`.

---

## 2. Quick Start & Prerequisites

### End-User Setup
1. Install using [`Installers\HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Installers/HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe) (default install directory: `<INSTALL_ROOT>\HMBackToNature-Recomp`, zero background startup entries).
2. Drop your own Redump-verified USA `SLUS-01115` disc image into `data\rom\` (`<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\` or portable `.\data\rom\`; nested subdirectories are scanned automatically).
3. Verify your retail media and launch:
   ```powershell
   .\HMBackToNatureRecomp.exe --verify
   .\HMBackToNatureRecomp.exe
   ```

### Developer Workspace (`.NET 8.0 SDK` + Windows `x64`)
- **Solution & Workspace:** [`Dev\HMBackToNatureRecomp.slnx`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/HMBackToNatureRecomp.slnx) (`5` `net8.0` projects) · [`Dev\HMBackToNature-Recomp.code-workspace`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/HMBackToNature-Recomp.code-workspace) (`5` roots).
- **Run Synthetic Suite (`67/67` Tests, `0` Warnings, Zero Retail Assets):**
  ```powershell
  dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
  ```

---

## 3. Essential CLI Flags & Canonical Exit Codes

- **Launcher (`HMBackToNatureRecomp.exe`):** `--disc`, `--preload-media`, `--verify`, `--module`, `--engine-dir`, `--engines-root`, `--reengine-dir`, `--install-reengine`, `--data-dir`, `--config`, `--log-dir`, `--input-script`, `--fixture`, `--dump-screenshot`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--visible-test`, `--test-mode`, `--headless`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `-h|--help`, `--version`.
- **Installer (`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`):** `--install-dir`/`--dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--test-mode`, `--visible-test`, `--headless`, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--reengine-dir`, `--screenshot-out`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version`.
- **Exit Codes:** `0` Success / Help / Version · `1` Fatal runtime or `--verify` fault · `2` Bad CLI usage · `3` Fail-closed `SandboxEnvironment` containment violation · `4` Missing engine, module, or BYO `SLUS-01115` media / SHA mismatch · `130` Cancelled (`SIGINT`).

---

## 4. Architecture & Verification Artifacts

- **Root Quartet & State:** [FEATURES.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/FEATURES.md) | [ROADMAP.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/ROADMAP.md) | [CHANGELOG.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/CHANGELOG.md) | [AGENTS.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/AGENTS.md) | [active.state](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/active.state)
- **Manual Shelf (`Dev\docs\`):** [ARCHITECTURE.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/ARCHITECTURE.md) | [INTERFACES.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/INTERFACES.md) | [USER_GUIDE.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/USER_GUIDE.md) | [OPERATIONS.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/OPERATIONS.md)
- **Latest Build & Verification Receipts:** [0.1.1.2026-11-14.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/plans/0.1.1.2026-11-14.md) | [0.1.1.20261114_165859.-.sandbox-verification-pass.md](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.20261114_165859.-.sandbox-verification-pass.md) | [Releases\v0.1.1\](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Releases/v0.1.1/)

---

## 5. License & Legal

`HMBackToNature-Recomp` source code, static lift tooling, launcher, and setup scripts are licensed under the **MIT License** ([LICENSE](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/LICENSE)).

**Non-Affiliation & Clean-Room BYO-Disc Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. This project is an independent, clean-room fan preservation effort and is not affiliated with, endorsed by, or connected to Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game binaries, assets, audio, artwork, or PlayStation BIOS files are bundled or distributed** — you must supply your own legally dumped North American `SLUS-01115` disc copy.
