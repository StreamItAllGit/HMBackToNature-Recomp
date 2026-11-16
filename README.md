# HMBackToNature-Recomp

**Version:** `0.2.0-hf.2` (`2026-11-15` · Clean-Room `.recomp`, Local AOT, `Schema B` & Suite Discovery Fix) | **Engine Stack:** `reStation v0.2.7` (`0.2.x`) · `reEngine v0.2.1-hf.1` · `Foundation v0.4.1-hf.1` | **Platform:** Windows `x64` (`.NET 8.0`)

Clean-room static PlayStation 1 recompilation module for the North American retail release of *Harvest Moon: Back to Nature* (`SLUS-01115`). Built as the lockstep proving ground (**Gate #2**, alongside `KingsFieldRecomp`) on `reStation` and `reEngine`, consuming the read-only `HarvestMoonBackToNature-PlayStation` (`D4/S4`) research oracle without bundling any retail assets or generated retail C# code.

> [!NOTE]
> **100% Pure Simulation + Presentation Modernization:** Stamina, game clock, rucksack limits, shipping prices, RNG, and unshipped co-op remain completely authentic to retail `SLUS-01115`. Building on `v0.1.1`'s verified `R2` `OpenGL 3.3 Core` Title Screen execution (`1,200` frames), `v0.2.0-hf.2` builds on `v0.2.0-hf.1`'s clean-room zero-`*.g.cs` module with local `<dataDir>\cache\` AOT, `21`-action `Schema B` controls, `4:3` default framing, offline suite discovery (`HM-12`), `72/72` zero-warning Release tests, isolated `APP_ISOLATED_TEST=1` QA #5 `PASS`, and clean historical/doc parity (`RETAIL_LEAK_COUNT = 0`).

---

## 1. Key Capabilities (`v0.2.0-hf.2`)

- **Clean-Room Zero-`*.g.cs` Package & Local `<dataDir>\cache\` AOT (`14` Modules):** [`HMBackToNatureRecomp.recomp`](Dev/module.recomp.json) ships strictly clean-room contracts and [`aot-recipe.json`](Dev/src/HMBackToNatureRecomp.Module/Manifests/aot-recipe.json) covering primary `SLUS_011.15` (`.text` `0x80010000..0x8005E800`, `0x4E800` bytes / `1,682` entries across `0x80011270..0x80048AE4`, `pc0 = 0x80011278`) plus `13` overlays (`Parts 8, 10, 11, 15, 17, 19, 21, 23, 25, 27, 28, 30, 31`). On first launch after BYO `SLUS-01115` verification, `reStation` compiles `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll` locally and loads overlays in collectible `AssemblyLoadContext`s (`aotWithJitFallback`; optional `--jit-bringup`).
- **Virtual Disc, Dual-Slot Overlay & Guard Subsystems:**
  - `32`-partition `A_FILE.HDT`/`A_FILE.BIN` (`133,935,104` B) reader ([`AFilePartitionTable.cs`](Dev/src/HMBackToNatureRecomp.Module/Partitions/AFilePartitionTable.cs)) and `.text`-scoped Dual-Slot tracker (`Slot A` `0x800B7E20` Part 11 + `Slot B` `0x8012DDE8` Parts 15/30) with `56`-byte `.bss` exclusion + `"HMOV"` v1 `"OVLY"` chunk serialization ([`DualSlotOverlayTracker.cs`](Dev/src/HMBackToNatureRecomp.Module/Overlays/DualSlotOverlayTracker.cs)).
  - `0x0E` 5-table sprite & `480i` VRAM guard ([`IsometricVramGuard.cs`](Dev/src/HMBackToNatureRecomp.Module/Video/IsometricVramGuard.cs), `4:3` pillarbox default), `Part 9` `pBAV`/`pQES` + Mode 2 Form 2 `STR/01..04.XA` audio validator ([`Part9SoundbankInspector.cs`](Dev/src/HMBackToNatureRecomp.Module/Audio/Part9SoundbankInspector.cs)), and read-only `ISubTickFrameHook` RAM guard ([`Slus01115SubTickHook.cs`](Dev/src/HMBackToNatureRecomp.Module/Hooks/Slus01115SubTickHook.cs)).
- **Modern PC `Schema B` Controls (`21` Action IDs / `15` UI Rows):** Context-aware native routing ([`Slus01115InputProfile.cs`](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs), [`Slus01115NativeActionHook.cs`](Dev/src/HMBackToNatureRecomp.Module/Input/Slus01115NativeActionHook.cs)), `isometricMoveMode` (`cropGrid` / `screenSpace`), `controllerDpadMode` (`quickActions` / `dpadWalkStickRun` / `stickWalkDpadRun`), `"PRESS START"` `!gameplay` bridge, `F1 -> Keybinds` slide-over drawer, `schemaVersion: 2` settings migration (`useGlobalFormatRules = true`, `isWidescreen16By9 = false`), and `F5`/`F9` `"RST1"`+`"RSTX"` quick saves.
- **Clean-Root Launcher, Recursive BYO Discovery & 4-Pillar Installer:**
  - `< 2 MB` `HMBackToNatureRecomp.exe` auto-discovers nested `data\rom\<subDir>\` `.cue`/`.chd`/`.iso`/`.bin` images, resolves `<suiteRoot>\reEngine\engines` and persisted `settings.json` suite paths offline, validates `8` required ISO entries + optional `license_data.dat` via SHA-256, and honors fail-closed `APP_ISOLATED_TEST=1` containment with `--data-dir` plus `--tray-only` / `--verify` diagnostics.
  - Signed 4-pillar `HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe` (`AllowAutoStart = false`, `--profile Lightweight|Full`, `--reengine-dir`) installs cleanly under `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\` while preserving `data\rom\` and `saves\`.

---

## 2. Quick Start & Prerequisites

### End-User Setup
1. Install using `Installers\HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe` (default install directory: `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp`, zero background startup entries).
2. Drop your own Redump-verified USA `SLUS-01115` disc image into `data\rom\` (`%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\data\rom\` or portable `.\data\rom\`; nested subdirectories are scanned automatically).
3. Verify your retail media and launch:
   ```powershell
   .\HMBackToNatureRecomp.exe --verify
   .\HMBackToNatureRecomp.exe
   ```

### Developer Workspace (`.NET 8.0 SDK` + Windows `x64`)
- **Solution & Workspace:** [`Dev\HMBackToNatureRecomp.slnx`](Dev/HMBackToNatureRecomp.slnx) (`4` `net8.0` projects) · [`Dev\HMBackToNature-Recomp.code-workspace`](Dev/HMBackToNature-Recomp.code-workspace) (`5` roots).
- **Run Synthetic Suite (`72/72` Tests, `0` Warnings, Zero Retail Assets):**
  ```powershell
  $env:APP_ISOLATED_TEST = "1"
  dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
  ```

---

## 3. Essential CLI Flags & Canonical Exit Codes

- **Launcher (`HMBackToNatureRecomp.exe`):** `--disc`, `--preload-media`, `--verify`, `--module`, `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--profile`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--data-dir`, `--config`, `--log-dir`, `--port`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--tray-only`, `--dry-run`, `--open-settings`, `--enable-logs`, `--show-fps`, `-h|--help`, `-v|--version`.
- **Installer (`HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe`):** `--install-dir`/`--dir`, `--profile <lightweight|full>`, `--reengine-dir`, `--suite-dir`, `--engine-dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version`.
- **Exit Codes:** `0` Success / Help / Version · `1` Fatal runtime or `--verify` fault · `2` Bad CLI usage · `3` Fail-closed `AppEnvironment` / `InstallerRuntimeContext` containment violation · `4` Missing engine, module, or BYO `SLUS-01115` media / SHA mismatch · `5` `--jit-bringup` fail-fast assert/watchdog (`0x800129E8`) · `130` Cancelled (`SIGINT`).

---

## 4. Architecture & Verification Artifacts

- **Root Quartet & State:** [FEATURES.md](FEATURES.md) | [ROADMAP.md](ROADMAP.md) | [CHANGELOG.md](CHANGELOG.md) | [AGENTS.md](AGENTS.md) | [active.state](active.state)
- **Manual Shelf (`Dev\docs\`):** [ARCHITECTURE.md](Dev/docs/ARCHITECTURE.md) | [INTERFACES.md](Dev/docs/INTERFACES.md) | [USER_GUIDE.md](Dev/docs/USER_GUIDE.md) | [OPERATIONS.md](Dev/docs/OPERATIONS.md)
- **Latest Build, Architecture & QA Docs:** [0.2.0.2026-11-15.md](Dev/docs/plans/0.2.0.2026-11-15.md) | [v0.2.0-aot-and-schema-b.md](Dev/docs/architecture/v0.2.0-aot-and-schema-b.md) | [0.2.0-hf.1 QA #5 (`PASS`)](Dev/docs/reports/archive/0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md)

---

## 5. License & Legal

`HMBackToNature-Recomp` source code, static lift tooling, launcher, and setup scripts are licensed under the **MIT License** ([LICENSE](LICENSE)).

**Non-Affiliation & Clean-Room BYO-Disc Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. This project is an independent, clean-room fan preservation effort and is not affiliated with, endorsed by, or connected to Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game binaries, assets, audio, artwork, or PlayStation BIOS files are bundled or distributed** — you must supply your own legally dumped North American `SLUS-01115` disc copy.
