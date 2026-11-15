# HMBackToNature-Recomp — Operations Runbook (`v0.2.0`)

**Version:** `0.2.0` (`2026-11-15` · Clean-Room `.recomp`, Local `<dataDir>\cache\` AOT & `Schema B` Controls) | **Target Stack:** `.NET 8.0` (`net8.0`) · `reStation v0.2.2` (`0.2.x`) · `reEngine v0.2.0` · `Foundation v0.4.1`

## 1. Local Build, Test & Release Operations

Run all repository commands from PowerShell (`<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp`):

```powershell
# 1. Clean-room zero-warning xUnit regression suite (65 synthetic tests, 0 retail assets)
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build + Signed 4-Pillar Installer + Releases\ + Archive\.7z + audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\scripts\build_release.ps1" -Version 0.2.0

# 3. Regenerate clean-room aot-recipe.json metadata from local SLUS-01115 media (zero *.g.cs checked into Git)
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\scripts\relift_slus01115.ps1"

# 4. Layout, Root Quartet & Manual Shelf compliance checks
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "$env:USERPROFILE\.gemini\config\skills\project-scaffold\scripts\scaffold_project.ps1" `
  -ProjectName "HMBackToNature-Recomp" -Group "Personal" -AuditOnly

powershell -NoProfile -ExecutionPolicy Bypass `
  -File "$env:USERPROFILE\.gemini\config\skills\scope\scripts\audit_dossier.ps1" `
  -ProjectPath "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp"

# 5. Upstream Tier R decomp/oracle tier verification (-B prevents __pycache__)
python -B "<WORKSPACE_ROOT>\Personal\R&D\Dev\tools\decomp\decomp_cli.py" verify `
  --track "<WORKSPACE_ROOT>\Research\HarvestMoonBackToNature-PlayStation" --tier R1

# 6. Manual clean-room -mx=9 source snapshot (excludes Archive, Builds, Installers, Releases, Sandbox, .git, bootstrap EXEs, data\rom)
& "C:\Program Files\7-Zip\7z.exe" a -t7z -mx=9 `
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Archive\HMBackToNature-Recomp-v0.2.0-src.7z" `
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\*" `
  "-xr!Archive\*" "-xr!Archive" "-xr!Builds\*" "-xr!Builds" `
  "-xr!Installers\*" "-xr!Installers" "-xr!Releases\*" "-xr!Releases" `
  "-xr!Sandbox\*" "-xr!Sandbox" "-xr!.git\*" "-xr!.git" `
  "-xr!Dev\assets\bootstrap\*.exe" "-xr!data\rom\*" "-xr!bin\*" "-xr!obj\*" "-xr!__pycache__\*"
```

## 2. Canonical CLI Contract & Exit Code Taxonomy

### Launcher (`HMBackToNatureRecomp.exe`) & Installer (`HMBackToNatureRecomp-Setup-v0.2.0-win-x64.exe`)
- **Visible-by-Default `--test-mode`:** Both binaries normalize `EffectiveVisibleTest = (ExplicitVisibleTest || TestMode) && !Headless`. Pass `--test-mode` alone for centered `TopMost` visible QA; pass `--test-mode --headless` only for CI or displayless runs.
- **Launcher Flags:** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--module`, `--profile <lightweight|full|json>`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--disc`, `--preload-media`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--verify`, `--data-dir`, `--config`, `--log-dir`, `--input-script`, `--fixture`, `--dump-screenshot`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--visible-test`, `--test-mode`, `--headless`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `-h|--help`, `--version`.
- **Installer Flags (`AllowAutoStart = false`, `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNature-Recomp\`):** `--install-dir`/`--dir`, `--profile <lightweight|full>`, `--reengine-dir`, `--engines-root`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--test-mode`, `--visible-test`, `--headless`, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version`.

### Exit Code Map (Synchronized with [`INTERFACES.md`](INTERFACES.md))

| Exit Code | Meaning | Trigger |
| :---: | :--- | :--- |
| `0` | Pass / Clean Exit | `--verify` pass, `--help`, `--version`, or normal termination |
| `1` | Fatal Runtime Fault | Execution fault, unhandled exception, or fixture failure |
| `2` | Bad CLI Usage | Unknown flag or missing required flag argument (`0` crash bundles) |
| `3` | Sandbox Containment Fault | Fail-closed `SandboxEnvironment` / host path escape attempt |
| `4` | Missing Asset / Runtime | Missing `reStation` / `reEngine` / module assembly or missing/invalid `SLUS-01115` disc |
| `5` | `--jit-bringup` Fail-Fast | `--jit-bringup` assert telemetry exit at `0x800129E8` |
| `6` | *(Reserved `v0.3.0`)* | `--require-backend` GPU backend unavailable |
| `130` | Cancelled | Clean termination on `Ctrl+C` / `SIGINT` (`CancellationToken`) |

## 3. 3-Tier Log Roots & Live `Sandbox\` Verification Protocol

- **3 Log Roots:** Inspect all three roots before diagnosing failures:
  1. Installed production: `<INSTALL_ROOT>\HMBackToNature-Recomp\logs\` (or `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNature-Recomp\logs\`)
  2. Development logs: `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\logs\`
  3. Isolated sandbox: `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox\logs\`
- **Visible-by-Default `Sandbox\` Verification:**
  - Always launch GUI/installer test runs with `--test-mode` (without `--headless`, yielding centered `TopMost` visible execution at natural speed) inside `Sandbox\app\` with `--data-dir .\Sandbox\data --log-dir .\Sandbox\logs`, inspecting captured PNGs in `Sandbox\logs\screenshots\` via `read_file`.
  - **Mandatory Post-Test Retail Purge:** Immediately delete any staged `SLUS-01115` `.cue`/`.bin`/`.iso` files from `Sandbox\data\rom\` (preserving `.keep`) after verification and confirm `RETAIL_LEAK_COUNT = 0` inside `Builds\`, `Installers\`, `Releases\`, and Git tracking.

## 4. Cross-Repository Boundaries & Promotion Rules

- **Read-Only `Tier R` Oracle:** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/AGENTS.md) (`D4/S4`) holds `Corpus\` (`513` C files, `3,828` funcs). Never copy `Corpus\` artifacts or retail assets into `HMBackToNature-Recomp\Dev\`.
- **Read-Only `Foundation` & Dev Bible:** Never edit `<WORKSPACE_ROOT>\Personal\Foundation\`, `<WORKSPACE_ROOT>\SharedLibs\Foundation\`, or `<WORKSPACE_ROOT>\Personal\_DevBible\` during app builds. Use `sync_foundation_sdk.py --sync-consumer` to sync SDK updates.
- **`reStation` Shared Engine Rule:** Small, strictly additive non-breaking fixes required by `HMBackToNature-Recomp` may ship as immutable `PATCH+1` (`v0.2.(Z+1)`) drops in `reStation` (after Gate 2 + `<WORKSPACE_ROOT>\SharedLibs\reStation\vX.Y.(Z+1)\` + `Archive\*.7z`); larger features or breaking changes must be filed in `reStation\Dev\docs\reports\`.
- **Deployment & Gold Promotion Gates:** Never deploy `-nightly` builds into `<INSTALL_ROOT>\HMBackToNature-Recomp\` or `%LOCALAPPDATA%\Programs\StreamItAll\`, never overwrite runtime data without explicit operator confirmation, and never promote to `v1.0.0` without `10/10` tri-backend fixture passes (`opengl`, `vulkan`, `parallelCpu`) plus explicit Stream playthrough approval.
