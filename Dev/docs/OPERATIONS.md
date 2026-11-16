# HMBackToNature-Recomp — Operations Runbook (`v0.2.0-hf.2`)

**Version:** `0.2.0-hf.2` (`2026-11-15` · Clean-Room `.recomp`, Local `<dataDir>\cache\` AOT, `Schema B` & `HM-12` Fix) | **Target Stack:** `.NET 8.0` (`net8.0`) · `reStation v0.2.7` (`0.2.x`) · `reEngine v0.2.1-hf.1` · `Foundation v0.4.1-hf.1`

## 1. Local Build, Test & Release Operations

Run all repository commands from PowerShell (`<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp`):

```powershell
# 1. Clean-room zero-warning xUnit regression suite (72 synthetic tests, 0 retail assets)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build + Signed 4-Pillar Installer + Releases\ + Archive\.7z + audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\scripts\build_release.ps1" -Version 0.2.0-hf.2

# 3. Regenerate clean-room aot-recipe.json metadata from local SLUS-01115 media (zero *.g.cs checked into Git)
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\scripts\relift_slus01115.ps1"

# 4. Layout, Root Quartet & Manual Shelf compliance checks
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "$env:USERPROFILE\.gemini\config\skills\graduate\scripts\scaffold_project.ps1" `
  -ProjectName "HMBackToNature-Recomp" -Group "Personal" -AuditOnly

powershell -NoProfile -ExecutionPolicy Bypass `
  -File "$env:USERPROFILE\.gemini\config\skills\scope\scripts\audit_dossier.ps1" `
  -ProjectPath "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp"

# 5. Upstream Tier R decomp/oracle tier verification (-B prevents __pycache__)
python -B "<WORKSPACE_ROOT>\Personal\R&D\Dev\tools\decomp\decomp_cli.py" verify `
  --track "<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation" --tier R1

# 6. Manual clean-room -mx=9 source snapshot (excludes Archive, Builds, Installers, Releases, .git, bootstrap EXEs, data\rom)
& "C:\Program Files\7-Zip\7z.exe" a -t7z -mx=9 `
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Archive\HMBackToNature-Recomp-v0.2.0-hf.2-src.7z" `
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\*" `
  "-xr!Archive\*" "-xr!Archive" "-xr!Builds\*" "-xr!Builds" `
  "-xr!Installers\*" "-xr!Installers" "-xr!Releases\*" "-xr!Releases" `
  "-xr!.git\*" "-xr!.git" `
  "-xr!Dev\assets\bootstrap\*.exe" "-xr!Dev\data\*" "-xr!data\*" "-xr!data\rom\*" "-xr!bin\*" "-xr!obj\*" "-xr!__pycache__\*"
```

## 2. Canonical CLI Contract & Exit Code Taxonomy

### Launcher (`HMBackToNatureRecomp.exe`) & Installer (`HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe`)
- **Isolated Verification Mode (`APP_ISOLATED_TEST=1`):** Both binaries enforce fail-closed path containment against an ephemeral OS-temp `--data-dir` (or safe isolated `--install-dir`). Pass `--tray-only` when running offscreen verification checks.
- **Launcher Flags:** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--module`, `--profile <lightweight|full|json>`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--disc`, `--preload-media`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--verify`, `--data-dir`, `--config`, `--log-dir`, `--port`, `--tray-only`, `--dry-run`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `-h|--help`, `-v|--version`.
- **Installer Flags (`AllowAutoStart = false`, `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\`):** `--install-dir`/`--dir`, `--profile <lightweight|full>`, `--reengine-dir`, `--suite-dir`, `--engine-dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--dry-run`, `--data-dir`, `--config`, `--log-dir`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version`.

### Exit Code Map (Synchronized with [`INTERFACES.md`](INTERFACES.md))

| Exit Code | Meaning | Trigger |
| :---: | :--- | :--- |
| `0` | Pass / Clean Exit | `--verify` pass, `--help`, `--version`, or normal termination |
| `1` | Fatal Runtime Fault | Execution fault or unhandled runtime exception |
| `2` | Bad CLI Usage | Unknown flag or missing required flag argument (`0` crash bundles) |
| `3` | Containment Fault | Fail-closed `AppEnvironment` / `InstallerRuntimeContext` path escape attempt |
| `4` | Missing Asset / Runtime | Missing `reStation` / `reEngine` / module assembly or missing/invalid `SLUS-01115` disc |
| `5` | `--jit-bringup` Fail-Fast | `--jit-bringup` assert/watchdog telemetry exit (`0x800129E8` or spin threshold) |
| `6` | *(Reserved `v0.3.0`)* | `--require-backend` GPU backend unavailable |
| `130` | Cancelled | Clean termination on `Ctrl+C` / `SIGINT` (`CancellationToken`) |

## 3. 2-Tier Log Roots & Ephemeral Temp Verification Protocol

- **2 Log Roots:** Inspect both roots before diagnosing failures:
  1. Installed production: `<INSTALL_ROOT>\HMBackToNatureRecomp\logs\` (or `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\logs\`, read-only)
  2. Development logs: `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\logs\`
- **Ephemeral `APP_ISOLATED_TEST=1` Verification:**
  - Always run QA checks inside an ephemeral `$env:TEMP\hmbtn-qa-<guid>\` directory with `$env:APP_ISOLATED_TEST = "1"`, explicit `--data-dir` and `--log-dir`, and `--tray-only` when offscreen, never writing inside `%LOCALAPPDATA%` or `Dev\`.
  - **Mandatory Post-Test Purge:** Immediately delete the temporary `$env:TEMP\hmbtn-qa-*` tree (including staged BYO `SLUS-01115` media and `<dataDir>\cache\`) after verification and confirm `RETAIL_LEAK_COUNT = 0` inside `Builds\`, `Installers\`, `Releases\`, and Git tracking.
  - **Verified `v0.2.0-hf.1` -> `v0.2.0-hf.2` Receipt:** [`0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md`](reports/archive/0.2.0-hf.1.2026-11-15_05.-.isolated-verification-pass.md) (`72/72` Release tests `0` warnings, `HM-12` bare & suite `--verify` `ExitCode = 0` without `--reengine-dir`, Cold/Warm AOT, `OpenGL` `4:3` `360`f, Enhanced `120 FPS`, `--jit-bringup` `ExitCode = 5`, `TEMP_EXISTS_AFTER_PURGE=False`, `RETAIL_ROM_COUNT=0`, `0` host delta).

## 4. Cross-Repository Boundaries & Promotion Rules

- **Read-Only `Tier R` Oracle:** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/AGENTS.md) (`D4/S4`) holds `Corpus\` (`513` C files, `3,828` funcs). Never copy `Corpus\` artifacts or retail assets into `HMBackToNature-Recomp\Dev\`.
- **Read-Only `Foundation` & Dev Bible:** Never edit `<WORKSPACE_ROOT>\Personal\Foundation\`, `<WORKSPACE_ROOT>\SharedLibs\Foundation\`, or `<WORKSPACE_ROOT>\Personal\_DevBible\` during app builds. Use `sync_foundation_sdk.py --sync-consumer` to sync SDK updates.
- **`reStation` Shared Engine Rule:** Small, strictly additive non-breaking fixes required by `HMBackToNature-Recomp` may ship as immutable `PATCH+1` (`v0.2.7` on `reStation`) drops in `reStation` (after Gate 2 + `<WORKSPACE_ROOT>\SharedLibs\reStation\v0.2.7\` + `Archive\*.7z`); larger features or breaking changes must be filed in `reStation\Dev\docs\reports\`.
- **Deployment & Gold Promotion Gates:** Never deploy `-nightly` builds into `<INSTALL_ROOT>\HMBackToNatureRecomp\` or `%LOCALAPPDATA%\Programs\StreamItAll\`, never overwrite runtime data without explicit operator confirmation, and never promote to `v1.0.0` without `10/10` tri-backend fixture passes (`opengl`, `vulkan`, `parallelCpu`) plus explicit Stream playthrough approval.
