# HMBackToNature-Recomp — Operations, Verification & Lockstep Runbook

**Version:** `0.1.0` (`2026-11-14` `R1` Baseline) · **Tier:** `Tier A` (6-Folder) · **Goal:** `R3` / `reStation v1.0.0` Gate #2

## 1. Audit & Verification Commands (`v0.1.0`)
- **Tier A 6-Folder Scaffold Audit (`AllowInitialEmptyInstallers` during `R1`):**
```powershell
powershell -ExecutionPolicy Bypass -File '<USER_PROFILE>\.gemini\config\skills\project-scaffold\scripts\scaffold_project.ps1' -ProjectName 'HMBackToNature-Recomp' -Group 'Personal' -AllowInitialEmptyInstallers -AuditOnly
```
- **Root Quartet & Manual Shelf Dossier Audit:**
```powershell
powershell -ExecutionPolicy Bypass -File '<USER_PROFILE>\.gemini\config\skills\scope\scripts\audit_dossier.ps1' -ProjectPath '<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp'
```
- **Upstream `Tier R` & Downstream `R1` Gate Verification:**
```powershell
& 'C:\Python313\python.exe' -B '<WORKSPACE_ROOT>\Personal\R&D\Dev\tools\decomp\decomp_cli.py' verify --track '<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation' --tier R1
```

## 2. Planned CLI, Exit Code & Telemetry Contract (`v0.1.1+` $\rightarrow$ `v1.0.0`)
Aligns identically with [`reStation OPERATIONS.md`](<WORKSPACE_ROOT>/Personal/reStation/Dev/docs/OPERATIONS.md):
- **Flags:** `--module`, `--disc`, `--preload-media`, `--wait`, `--version`, `--backend` (`opengl|vulkan|parallelCpu|software`), `--scale` (`1|2|4|8`), `--fps-mode` (`original|enhanced`), `--target-fps` (`0|unlocked|30..500`), `--vsync`/`--no-vsync`, `--frames`, `--fixture`, `--dump-screenshot`, `--data-dir`, `--config`, `--log-dir`, `--test-mode`, `--headless`, `--visible-test`, `--verify`, `--open-settings`, `--enable-logs`, `--show-fps`, `--jit-bringup` (`v0.2.0`), `--require-backend` (`v0.3.0`), `--save-dir` (`v0.4.0`), `--help`.
- **Exit Codes:** `0` (pass), `1` (runtime / `--verify` / `--fixture` / assert spin), `2` (CLI syntax error, `0` crash bundles), `3` (fail-closed `--test-mode` containment violation), `4` (missing/bad-SHA256 `SLUS-01115` media), `5` (`--jit-bringup` non-VBlank spin watchdog / `0x800129e8` `break 0x400` assert trap), `6` (`--require-backend` hardware ICD unavailable), `130` (`SIGINT` clean teardown).
- **Logs & Zero-Asset Separation:** Standard 15 timestamps (`yyyy-MM-ddTHH:mm:ss.fffZ [v<Ver>] [PID:<pid>/T:<tid:D2>]`), `[HEARTBEAT]` `<= 15s` + forced frame-1 heartbeat (`--verify`/`--headless`/`--visible-test`/`--fixture`), and `CrashBundleService` (`0` PII). Keep `Dev\tests\` `100%` synthetic and `Sandbox\data\fixtures\` (`*.rss`, `*.mcr`, PNG/WAV) + `data\rom\` strictly gitignored.

## 3. Strict Cross-Repo Change Rules
- **Upstream Research (`HarvestMoonBackToNature-PlayStation`):** Keep `Corpus/` (`standalone/`, `readable/`, `work/`) strictly inside `Tier R`; never copy lifted C or retail disc artifacts into `HMBackToNature-Recomp\Dev\` unless explicitly clean-room transpiled for compilation.
- **Engine Co-Evolution (`reStation`):** Small, strictly additive, non-breaking runtime fixes discovered during Gate #2 lockstep runs may ship as `reStation` `PATCH+1` drops (with `0` warnings, `@dean` Gate 2 pass, immutable `SharedLibs\reStation\vX.Y.(Z+1)\`, and `Archive\*.7z`); breaking changes or major subsystems (`A_FILE` `DiscExeLoader`, `RamPageEpochTable`, GL `StoreImage`/`MoveImage`/`GP0(E6h)`, `PsxSpu` `0x180..0x1AA` XA fade scaling, `aspectRatioMode`, `DualShock 0x42–0x4D`, `SIO0` `0x81`, `"OVLY"` multi-slot trailer) must be filed as reports in `reStation\Dev\docs\reports\` and executed on `reStation` `v0.2.0`/`v0.3.0`/`v0.4.0`.
- **`Foundation` & `_DevBible`:** Strictly read-only during module runs.

## 4. Dual-Track Archival (`.7z` Exclusions)
Exclude `Archive/`, `Builds/`, `Installers/`, `Releases/`, `Sandbox/`, `.git/`, and any `data/rom/` preload media when creating `-mx=9` `.7z` snapshots:
```powershell
& 'C:\Program Files\7-Zip\7z.exe' a -t7z -mx=9 '<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Archive\HMBackToNature-Recomp-v0.1.0-r1-scaffold.7z' '<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\*' '-xr!Archive\*' '-xr!Builds\*' '-xr!Installers\*' '-xr!Releases\*' '-xr!Sandbox\*' '-xr!.git\*' '-xr!**/data/rom/*'
```
