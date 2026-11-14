# HMBackToNature-Recomp — Operations Runbook (`v0.1.1`)

**Version:** `0.1.1` (`2026-11-14` · `R2` Title Screen Verified) | **Target Stack:** `.NET 8.0` (`net8.0`) · `reStation v0.1.5` (`0.1.x`) · `reEngine v0.1.3` · `Foundation v0.3.1`

## 1. Local Build, Test & Release Operations

Run all repository commands from PowerShell (`<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp`):

```powershell
# 1. Clean-room zero-warning xUnit regression suite (67 synthetic tests, 0 assets)
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build + Signed 4-Pillar Installer + Releases\ + Archive\.7z + audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass `
  -File "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\scripts\build_release.ps1" -Version 0.1.1

# 3. Re-lift all 14 SLUS-01115 executables via reStation.Compiler (output <= 320 LOC .g.cs slices)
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
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Archive\HMBackToNature-Recomp-v0.1.1-src.7z" `
  "<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\*" `
  "-xr!Archive\*" "-xr!Archive" "-xr!Builds\*" "-xr!Builds" `
  "-xr!Installers\*" "-xr!Installers" "-xr!Releases\*" "-xr!Releases" `
  "-xr!Sandbox\*" "-xr!Sandbox" "-xr!.git\*" "-xr!.git" `
  "-xr!Dev\assets\bootstrap\*.exe" "-xr!data\rom\*" "-xr!bin\*" "-xr!obj\*" "-xr!__pycache__\*"
```

## 2. Canonical CLI Contract & Exit Code Taxonomy

### Launcher (`HMBackToNatureRecomp.exe`) & Installer (`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`)
- **Launcher Flags:** `--engine-dir`, `--engines-root`, `--reengine-dir`, `--install-reengine`, `--module`, `--disc`, `--preload-media`, `--verify`, `--data-dir`, `--config`, `--log-dir`, `--input-script`, `--fixture`, `--dump-screenshot`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--visible-test`, `--test-mode`, `--headless`, `--open-settings`, `--dump-ui-preview`, `--enable-logs`, `--show-fps`, `-h|--help`, `--version`.
- **Installer Flags (`AllowAutoStart = false`, embeds `reEngine v0.1.3` + `reStation v0.1.5`):** `--install-dir`/`--dir`, `--silent`, `--verify`, `--uninstall`, `--purge-data`, `--test-mode`, `--visible-test`, `--headless`, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--reengine-dir`, `--screenshot-out`, `--skip-bootstrap`, `--dump-ui-preview`, `-h|--help`, `-v|--version`.

### Exit Code Map (Synchronized with [`INTERFACES.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/INTERFACES.md#L41-L43))

| Exit Code | Meaning | Trigger |
| :---: | :--- | :--- |
| `0` | Pass / Clean Exit | `--verify` pass, `--help`, `--version`, or normal termination |
| `1` | Fatal Runtime Fault | Execution fault, unhandled exception, or fixture failure |
| `2` | Bad CLI Usage | Unknown flag or missing required flag argument (`0` crash bundles) |
| `3` | Sandbox Containment Fault | Fail-closed `SandboxEnvironment` / host path escape attempt |
| `4` | Missing Asset / Runtime | Missing `reStation` / `reEngine` / module assembly or missing/invalid `SLUS-01115` disc |
| `5` | *(Reserved `v0.2.0`)* | `--jit-bringup` spin watchdog trip |
| `6` | *(Reserved `v0.3.0`)* | `--require-backend` GPU backend unavailable |
| `130` | Cancelled | Clean termination on `Ctrl+C` / `SIGINT` (`CancellationToken`) |

## 3. 3-Tier Log Roots & Live `Sandbox\` Verification Protocol (`T8`)

- **3 Log Roots:** Inspect all three roots before diagnosing failures:
  1. Installed production: `<INSTALL_ROOT>\HMBackToNature-Recomp\logs\`
  2. Development logs: `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Dev\logs\`
  3. Isolated sandbox: `<WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox\logs\`
- **`v0.1.1` (`T8`) Verification Baseline ([`0.1.1.20261114_165859.-.sandbox-verification-pass.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/reports/archive/0.1.1.20261114_165859.-.sandbox-verification-pass.md)):**
  - Always launch GUI/installer test runs centered and always-on-top via `--visible-test` (sequential `--input-script` for `F1 -> Keybinds`) inside `Sandbox\app\` with `--data-dir .\Sandbox\data --log-dir .\Sandbox\logs`, inspecting captured PNGs in `Sandbox\logs\screenshots\` via `read_file`.
  - **Mandatory Post-Test Retail Purge:** Immediately delete any staged `SLUS-01115` `.cue`/`.bin`/`.iso` files from `Sandbox\data\rom\` after `T8` / fixture verification and confirm `RETAIL_LEAK_COUNT = 0` inside `Builds\`, `Installers\`, `Releases\`, and Git tracking.
  - **Non-Blocking Follow-Ups Tracked for `v0.1.2`:**
    - `P2-4`: High MIPS interpreter CPU time across `1,200`-frame cold Title Screen boots (`No VBlank within 2s` burst warnings; add interactive post-title `0x8005E874` RAM assertion).
    - `P3-1`: `1`-char helper label clip (`"Click row + Key/Mous"`) inside the `F1 -> Keybinds` drawer at `1280x720`.

## 4. Cross-Repository Boundaries & Promotion Rules

- **Read-Only `Tier R` Oracle:** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/AGENTS.md) (`D4/S4`) holds `Corpus\` (`513` C files, `3,828` funcs). Never copy `Corpus\` artifacts or retail assets into `HMBackToNature-Recomp\Dev\`.
- **Read-Only `Foundation` & Dev Bible:** Never edit `<WORKSPACE_ROOT>\Personal\Foundation\`, `<WORKSPACE_ROOT>\SharedLibs\Foundation\`, or `<WORKSPACE_ROOT>\Personal\_DevBible\` during app builds. Use `sync_foundation_sdk.py --sync-consumer` to sync SDK updates.
- **`reStation` Shared Engine Rule:** Small, strictly additive non-breaking fixes required by `HMBackToNature-Recomp` may ship as immutable `PATCH+1` (`v0.1.(Z+1)`) drops in `reStation` (after Gate 2 + `<WORKSPACE_ROOT>\SharedLibs\reStation\vX.Y.(Z+1)\` + `Archive\*.7z`); larger features or breaking changes must be filed in `reStation\Dev\docs\reports\`.
- **Deployment & Gold Promotion Gates:** Never deploy `-nightly` builds into `<INSTALL_ROOT>\HMBackToNature-Recomp\`, never overwrite `<INSTALL_ROOT>\` runtime data without explicit operator confirmation, and never promote to `v1.0.0` without `10/10` tri-backend fixture passes (`opengl`, `vulkan`, `parallelCpu`) plus explicit Stream playthrough approval.
