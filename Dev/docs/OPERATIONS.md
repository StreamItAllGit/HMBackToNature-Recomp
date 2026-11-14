# HMBackToNature-Recomp — Operations, Verification & Lockstep Runbook

**Version:** `0.1.0` (2026-11-14) · **Tier:** `Tier A` (6-Folder) · **Goal:** `R3` / `reStation v1.0.0` Gate #2

## 1. Audit & Verification Commands (`v0.1.0`)
- **Tier A 6-Folder Scaffold Audit (`AllowInitialEmptyInstallers` during `R1`):**
```powershell
powershell -ExecutionPolicy Bypass -File '<USER_PROFILE>\.gemini\config\skills\project-scaffold\scripts\scaffold_project.ps1' -ProjectName 'HMBackToNature-Recomp' -Group 'Personal' -AllowInitialEmptyInstallers -AuditOnly
```
- **Upstream `Tier R` & Downstream `R1` Gate Verification:**
```powershell
& 'C:\Python313\python.exe' -B '<WORKSPACE_ROOT>\Personal\R&D\Dev\tools\decomp\decomp_cli.py' verify --track '<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation' --tier R1
```

## 2. Strict Cross-Repo Change Rules
- **Upstream Research (`HarvestMoonBackToNature-PlayStation`):** Keep `Corpus/` (`standalone/`, `readable/`, `work/`) strictly inside `Tier R`; never copy lifted C or retail disc artifacts into `HMBackToNature-Recomp\Dev\` unless explicitly clean-room transpiled for compilation.
- **Engine Co-Evolution (`reStation`):** Small, strictly additive, non-breaking runtime fixes discovered during Gate #2 lockstep runs may ship as `reStation` `PATCH+1` drops (with `0` warnings, `@dean` Gate 2 pass, immutable `SharedLibs\reStation\vX.Y.(Z+1)\`, and `Archive\*.7z`); breaking changes or major subsystems must be filed as reports in `reStation\Dev\docs\reports\`.
- **`Foundation` & `_DevBible`:** Strictly read-only during module runs.

## 3. Dual-Track Archival (`.7z` Exclusions)
Exclude `Archive/`, `Builds/`, `Installers/`, `Releases/`, `Sandbox/`, `.git/`, and any `data/rom/` preload media when creating `-mx=9` `.7z` snapshots:
```powershell
& 'C:\Program Files\7-Zip\7z.exe' a -t7z -mx=9 '<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Archive\HMBackToNature-Recomp-v0.1.0-r1-scaffold.7z' '<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\*' '-xr!Archive\*' '-xr!Builds\*' '-xr!Installers\*' '-xr!Releases\*' '-xr!Sandbox\*' '-xr!.git\*' '-xr!**/data/rom/*'
```
