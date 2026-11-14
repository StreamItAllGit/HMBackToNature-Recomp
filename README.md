# HMBackToNature-Recomp (`v0.1.0`)

- **Active Version:** `v0.1.0` (`2026-11-14` — `R1` Scaffold Baseline; Active Catch-Up Target: `v0.1.1+`)
- **Lifecycle State:** `active` ([`active.state`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/active.state))
- **Tech Stack:** C# / **`.NET 8.0`** slim **`R1 -> R3`** `.recomp` module + thin launcher (`win-x64`), routed via [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) (`0.1.x`) onto [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) (`0.1.x`, `Foundation v0.3.1`) *(note: [`Directory.Build.props`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/Directory.Build.props) aligns `net10.0 -> net8.0` at `v0.1.1` T1; `.NET 10.0` NativeAOT is reserved for optional post-`1.0` `R4`/`R5` standalone builds)*
- **Ecosystem Role:** **`reStation v1.0.0` Proving Ground / Gate #2** — 2D/isometric farm simulation, `A_FILE.BIN` (`32` partitions) dual-slot co-resident overlay swapping (`Slot A 0x800B7E20` + `Slot B 0x8012DDE8`), `0x0E` VRAM sprite packs, and Part 9 `pBAV`/`pQES` + `STR/*.XA` streaming counterpart to 3D [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/README.md) (Gate #1)
- **Upstream Research Corpus (`Tier R`):** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4 / S4` verified, `513/513` ELF32 MIPS objects, `8/8` LP32 host parity)
- **Target Release:** *Harvest Moon: Back to Nature* (PlayStation, North American **`SLUS-01115`** only)
- **Logo Assets:** [`Dev\assets\HMBackToNature-Recomp.svg`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.svg) | [`HMBackToNature-Recomp.png`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.png) | [`HMBackToNature-Recomp.ico`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.ico)

---

## 1. What It Is & Core Goal
`HMBackToNature-Recomp` is the clean-room static recompilation module and native Windows PC port of *Harvest Moon: Back to Nature* (`SLUS-01115`), preserving **100% authentic PS1 simulation** underneath modern presentation (Smart Isometric `16:9`/`21:9` with compact indoor clamping and `4:3` HUD safe-zones, `60–240+ Hz` `ISubTickFrameHook` interpolation respecting `sys_set_vsync_stride`, `1x`–`8x` PGXP on `OpenGL` / `Vulkan` / `ParallelCpu`, optional `<dataDir>\hdpacks\`, DualShock analog/rumble, and quick-saves) — keeping shared engine code cleanly inside [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) + [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) and reverse-engineering corpus files inside [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md).

**Strict Clean-Room & Pure-Simulation Guarantee:** This repository bundles **zero** Natsume/Victor/Marvelous/Sony copyrighted binaries, `A_FILE.BIN`, `.TIM`/`.VAB`/`.XA` assets, replacement textures, game text literals, or PS1 BIOS ROMs, performs **zero** gameplay/stamina/clock/rucksack/co-op alterations, performs **zero** RetroAchievements (`[redacted-external-decomp]`) calls, and keeps external community codebases (`[redacted-external-decomp]/[redacted-external-decomp]` and `HMBTN-[redacted-external-decomp]`) strictly off-limits. Supply your own retail `SLUS-01115` media in gitignored **`data\rom\`** (or `--disc` / `--preload-media`) — all `9` official files are verified locally against SHA-256 digests in [`Dev\module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json).

---

## 2. Quickstart & Sandbox CLI Flags

### Current `v0.1.0` (`R1` Contract & Scaffold Audit)
At `v0.1.0`, `HMBackToNature-Recomp` holds the verified Tier A layout, module contract, BYO SHA-256 table, branding, and `Tier R` oracle link (`0` compiled executables yet; playable C# module lands in `v0.1.1+`):
```powershell
powershell -ExecutionPolicy Bypass -File "<USER_PROFILE>\.gemini\config\skills\project-scaffold\scripts\scaffold_project.ps1" -ProjectName "HMBackToNature-Recomp" -Group "Personal" -AllowInitialEmptyInstallers -AuditOnly
& "C:\Python313\python.exe" -B "<WORKSPACE_ROOT>\Personal\R&D\Dev\tools\decomp\decomp_cli.py" verify --track "<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation" --tier R1
```

### Target Sandbox Execution Contract (`v0.1.1+` via `reEngine` + `reStation`)
```powershell
cd <WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox
.\app\HMBackToNatureRecomp.exe --test-mode --engine-dir .\engine --data-dir .\data --config .\data\settings.json --log-dir .\logs --headless --frames 180
```

| CLI Flag / Env Var | Default | Purpose |
| :--- | :--- | :--- |
| `--engine-dir <dir>` | `EngineVersionResolver` (`0.1.x`) | Launcher-local override pointing to side-by-side `reStation` runtime (`Sandbox\engine\`). |
| `--module <module.json>` | `app\module.recomp.json` | Explicit `.recomp` manifest path (`defaultFramerateMode: "lockedCap"`). |
| `--disc <path>` | — | Extract and SHA-256-verify all `9` retail `SLUS-01115` files from `.bin`/`.cue`/`.chd`/`.iso`/`.zip`/`.7z` into `<data-dir>\gamedata\`. |
| `--preload-media <path>` | Auto-probe `data\rom\` | Explicit media file or directory override (`.cue > .chd > .iso > .bin > .img` priority). |
| `--backend <opengl\|vulkan\|parallelCpu\|software>` | `opengl` | Select render backend (`vulkan` / `parallelCpu` ship at `v0.3.0`; `--require-backend` exits `6`). |
| `--fps-mode <original\|enhanced>` / `--target-fps` | `original` / `60` | Authentic PS1 stride vs opt-in `ISubTickFrameHook` interpolation (`0\|unlocked\|30..500`, `--vsync`/`--no-vsync`). |
| `--data-dir` / `--config` / `--log-dir` | `<install-root>\data` | Override writable data, `settings.json` (`schemaVersion: 2`), and log directories. |
| `--test-mode` / `--headless` / `--visible-test` | `false` | Fail-closed sandbox isolation (`Exit 3`), headless CI runs (`--frames`, `--fixture`, `--dump-screenshot`), or `1x` foreground showcase. |
| `--verify` / `--wait` / `--jit-bringup` | `false` | Structural/BYO-media verification, parent `JobObjectGuard` synchronous wait, or `v0.2.0` RyuJIT bring-up (`Exit 5`). |
| `--version` / `--help` | — | Print version or usage help and exit `0` (exit codes `{0, 1, 2, 3, 4, 130}` in `v0.1.1+`; `5` `v0.2.0`; `6` `v0.3.0`). |

---

## 3. Architecture At a Glance
- **Application Archetype:** Slim `R1 -> R3` Game Module (`RECOMP`, Tier A 6-folder layout) routed by [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) onto [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md).
- **On-Disk Contracts & Workspace (`v0.1.0`):** [`Dev\module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) | [`Dev\assets\byo_media_sha256.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/byo_media_sha256.json) | [`Dev\decomp.manifest.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/decomp.manifest.json) | [`Dev\HMBackToNature-Recomp.code-workspace`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/HMBackToNature-Recomp.code-workspace) (5-root lockstep workspace).
- **Memory & Storage Contract:** Resident `SLUS_011.15` (`0x80010000`) + `A_FILE.HDT`/`A_FILE.BIN` (`32` partitions) + Dual-Slot co-resident overlays (`Slot A 0x800B7E20` incl. Part 11 + `Slot B 0x8012DDE8` Parts 15/30); gitignored `data\rom\` preserved across upgrades (`<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\`, `Sandbox\data\rom\`, `Builds\v<Ver>\data\rom\`).

---

## 4. Project Navigation & Living Docs
- **Feature Inventory & Code Registry:** [`FEATURES.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/FEATURES.md)
- **Milestones & Strategic Horizon:** [`ROADMAP.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/ROADMAP.md)
- **Version History Ledger:** [`CHANGELOG.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/CHANGELOG.md)
- **Upstream `Tier R` Research Repo:** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4 / S4` verified)

---

## 5. Manual Shelf (`Dev\docs\`)
- **Architecture & Engineering:** [`ARCHITECTURE.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/ARCHITECTURE.md) — Slim `reStation` module topology, `A_FILE` + Slot A/B memory layout, and lockstep Gate #2 design
- **Interfaces & Contracts:** [`INTERFACES.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/INTERFACES.md) — `ReStationModuleManifest`, retail SHA-256 table, `byo_media_sha256.json`, and certification fixtures
- **User Guide (end users):** [`USER_GUIDE.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/USER_GUIDE.md) — source for `Releases\README.md` (`data\rom\` placement, BYO-media gate, upgrade preservation)
- **Operations Runbook:** [`OPERATIONS.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/OPERATIONS.md) — Tier A / `R1` audits, CLI/exit-code contract, `.7z` archival, and release gating
