# Operations Runbook — HMBackToNature-Recomp (`MeadowValley-BackToEarth-SlateOne-04-Recomp`)

- **Last Updated:** `2026-11-28` *(Public Beta `v0.4.0`; Next Active Target: `v0.5.0`)*
- **Stack:** `.NET 8.0` (`net8.0`) · `Foundation v0.5.5` · `reEngine v0.5.0` · `reSlate v0.3.3` (`reStation.{Contracts,Core}` ABI preserved)
- **Container Layout:** Strictly **4 folders** at project root (`Archive/`, `Builds/`, `Dev/`, `Releases/`, dual-junctioned under `<WORKSPACE_ROOT>\Releases\Personal\HMBackToNature-Recomp\` and `<WORKSPACE_ROOT>\Releases\Personal\MeadowValley-BackToEarth-SlateOne-04-Recomp\`) — zero `Installers/` folder, zero `Builds\v<Ver>\AGENTS.md`.
- **Timed Input Playbook & E2E Ledger:** [`OPERATIONS.InputPlaybook.md`](OPERATIONS.InputPlaybook.md) · [`OPERATIONS.E2ECoverage.md`](OPERATIONS.E2ECoverage.md)

---

## 1. Build, Test, Dossier Audit & Release Verification Commands

Run all commands from the project root (`Personal/HMBackToNature-Recomp/`) with Python `-B` so zero `__pycache__` artifacts remain:

```powershell
# 1. Synthetic unit regression suite (113/113 passing in Release and Debug with /warnaserror, 0 warnings, 0 retail assets)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
dotnet test Dev\HMBackToNatureRecomp.slnx -c Debug /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build -> Signed 4-Pillar Setup -> Portable.zip + Releases\ -> Archive\.7z -> audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\build_release.ps1" -Version 0.4.0

# 3. Verify / refresh aot-recipe.json cleanly from upstream MeadowValley-BackToEarth-SlateOne-04.decomp (v0.2.1, 52 modules)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\relift_slus01115.ps1" -DecompBundle "..\HarvestMoonBackToNature-PlayStation\MeadowValley-BackToEarth-SlateOne-04.decomp"

# 4. Stage 2 4-Drive Sandbox E2E verification (12/12 Foundation checks + GUI Wizard + Missing-Media Gate + EADDRINUSE + Warm <5s + Setup/Portable + Release ExitCode=2)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\run_stage2_sandbox_e2e.ps1" -Version 0.4.0

# 5. Live Gameplay & Tri-Backend Media E2E (42/42 surfaces across OpenGL/ParallelCpu/Vulkan + Tests A-Q-F + Test G, exebox-stream http://127.0.0.1:5005)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\run_live_gameplay_e2e.ps1" -Version 0.4.0 -DiscSourcePath "<path-to-slus01115-disc>"

# 6. Documentation, AGENTS.md, anti-overclaim & 4-folder layout audits
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\.gemini\config\skills\scope\scripts\audit_dossier.ps1" -ProjectPath "."
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\.gemini\config\skills\graduate\scripts\scaffold_project.ps1" -ProjectName "HMBackToNature-Recomp" -Group "Personal" -AuditOnly

# 7. Offline task graph verification
python -B "..\R&D\Dev\task_graph_helper.py" --project HMBackToNature-Recomp
```

### Compiler & Tooling Note (`reSlate.Compiler` on `SharedLibs\reSlate\v0.3.0\`)
`SharedLibs\reSlate\v0.3.0\reSlate.Compiler.runtimeconfig.json` specifies self-contained `includedFrameworks`. `Dev\scripts\relift_slus01115.ps1` must resolve the runnable `reSlate.Compiler.exe` from installed `reSlate\v0.3.0\app\` (or build output / standalone app drop) rather than invoking a bare copied `.dll` under `Dev\lib\`.

---

## 2. Canonical CLI, Binary Purity & Exit Code Verification

- **Strict Release Binary Purity (`v0.3.0` Gate):**
  - `Assert-BinaryPurity`: Release Launcher (`*.exe`) & Module (`*.recomp.dll`) carry **0** PE metadata references to `Foundation.Automation` or `System.Windows.Forms`.
  - `Assert-InstallerPurity`: Release Setup executable carries **0** `Foundation.Automation` or `InstallerAutomationHook` PE metadata references; invoking Release Launcher or Installer with `--automation-port 5050` fails closed immediately with **`ExitCode = 2`**.
  - **UI Preview Retirement:** Legacy `--dump-ui-preview` is retired at `v0.3.0` in favor of Debug/Test-only `Foundation.Automation` Stage 2 Sandbox E2E.
- **Stage 2 4-Drive Sandbox E2E (`v0.4.0` — `Dev\scripts\run_stage2_sandbox_e2e.ps1` + `Foundation\Dev\tools\run_sandbox_e2e.py`):**
  - Reports `GetThreadDesktop()` preflight honestly upfront (`WinSta0\exebox-*`, `IsPhysicalMonitor=False`) and streams suite-wide over **Test Viewer** (`http://127.0.0.1:5005`), verifying ephemeral 4-drive mounts (`SANDBOX_C_DRIVE`, `SANDBOX_D_DRIVE`, `SANDBOX_REMOVABLE_DRIVE`, `SANDBOX_DISC_DRIVE` passing **`12/12` in `9.994s`** vs `19.271s` pre-optimize baseline, `hostDiffCount == 0`):
    1. **Foundation + Debug/Test Automation Build:** `12/12` Foundation sandbox checks, visible Setup Wizard GUI (`Lightweight` -> `Full` -> `Details` -> Wizard folder auto-sort -> `Install` -> `Finish` -> screenshot -> synchronous `--uninstall`), `reEngine v0.5.0 + reSlate v0.3.3` upgrade readiness, clean-room Missing-Media Gate (`empty data\rom\`, `--verify` `ExitCode = 4`), `EADDRINUSE` occupied loopback port probe (`port=64781 exit=4 graceful=True`), `F1 -> Controls` (`5` module options), and warm cross-restart responsiveness (`2.73s < 5.0s`) with persisted controls.
    2. **Release Build:** `build_release.ps1 -Version 0.4.0` (`Passed: True`, `FindingCount: 0`), NTFS-hardlinked 7-file `Releases\v0.4.0\` + `Portable.zip`, Setup Full install, `Portable.zip` launch check, non-destructive `.mcr`/`.rst` migration into `data\memcards\` & `data\saves\`, and `--automation-port` fail-closed **`ExitCode = 2`** on both Launcher and Setup EXEs.
  - Mandatory immediate cleanup of `$env:TEMP\hmbtn*` (`RETAIL_LEAK_COUNT = 0`, `TEMP_EXISTS_AFTER_PURGE = False`).
- **Live Tri-Backend Gameplay & Media E2E (`v0.4.0` — [`OPERATIONS.E2ECoverage.md`](OPERATIONS.E2ECoverage.md) & [`OPERATIONS.InputPlaybook.md`](OPERATIONS.InputPlaybook.md)):**
  - Runs `win-x64` inside `WinSta0\exebox-*` streamed via `exebox-stream` to **Test Viewer** (`http://127.0.0.1:5005`), certifying **`42/42 VERIFIED`** surfaces across `3` launches (`0` crashes, `0` `0x8002C5B8` fallbacks, `0` `[SETTINGS_MIGRATED]` re-triggers in Session 2/3, `xaDrops=0`):
    - **`v0.4.0` Sub-Tick & Multi-Backend Proof (`enableLiveSubTickExecution: true`):** `OpenGL 3.3` (`143.1 FPS`, `8.86 ms` CPU, `-32.2%` vs baseline), live hot-swap to `ParallelCpu` (`92.65 FPS`, `12.5 ms` CPU, `-27.7%`) and `Vulkan` (`69.62 FPS`, `15.4 ms` CPU, `-28.4%`), Smart Isometric `horPlus16By9` compact indoor `<= 320 px` `4:3` clamp (`105.33` luma, `98.63%` non-black), `<dataDir>\hdpacks\` load (`entries=1`), `Fast-Forward 3x` (`F6` / `Tab_System`, `cfDelta=255`, `xaDrops=0`), and `Cutscene Skip` (`F7` / `ISkipCutsceneHook`).
    - **Tests A–Q–F + Test G (`v0.3.2–v0.4.0`):** `30.02 FPS` + `121.04 FPS` + `544.87 Max FPS` (`xaDrops=0`), `Test Q` `F5`/`F9` non-black VRAM (`66.65` luma, `maxCpuMs=8.95 ms` `-42.3%`), `+608`-frame burst, and Session 2 -> Session 3 `Diary 2` (`BASLUS-01115-FARM1`) bedside save & warm cross-restart reload in **`2.72s`**.

### `v0.4.0` Optimization & Runtime Diagnostics Notes
- **Suite-First Installer & `reSlate v0.3.3` Upgrade:** `InstallerPathResolver` resolves existing suite/game installs first, eliminates duplicate `reEngine\reEngine` segments, auto-sorts Wizard parents into `<chosen>\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04`, and `InstallerBootstrapHelper` upgrades older `0.3.x` installs cleanly to `reSlate v0.3.3` + `reEngine v0.5.0`.
- **`4KB` Dirty-Page Sub-Tick Rollback & Settings Fast-Path:** `Slus01115SubTickRamGuard` tracks modified `4KB` pages via a `ulong[]` bitmask instead of copying full `2 MB` RAM per sub-frame, `Part9SoundbankInspector` caches identical steady-state snapshots (`0 B/frame`), `DualSlotOverlayTracker.RecordPhysicalRamWrite` short-circuits out-of-range writes, and `SettingsMigrator.TryCheckNeedsMigrationUtf8` evaluates canonical JSON directly in UTF-8 without DOM allocation.

### Exit Code Quick Reference (`INTERFACES.md`)
`0` Pass / Clean Exit · `1` Fatal Fault · `2` Bad CLI Usage / Disallowed Release `--automation-port` · `3` Containment Fault · `4` Missing Engine/Module/Disc or SHA Mismatch · `5` `--jit-bringup` Watchdog · `6` Unavailable `--require-backend` · `130` Cancelled (`SIGINT`).

---

## 3. 2-Tier Log Roots & Production Safety Boundaries

Always sweep **both** log roots (reading the `20–50` lines preceding any warning/error) before diagnosing runtime issues:
1. **Tier 1 Installed Production (Strictly Read-Only during audits/tests):**
   - Canonical `v0.3.0` install: `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04\logs\` (alongside any legacy `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\logs\` or custom-path pre-cutover installs).
2. **Tier 2 Development Workspace:** `Dev\logs\` (contains only `.gitkeep` at clean baseline).

- **Read-Only Upstream Trees:** Never edit `Foundation\`, `SharedLibs\Foundation\`, `_DevBible\`, `reStation\`, `reEngine\`, or `HarvestMoonBackToNature-PlayStation\` (`Corpus\` never copied downstream) mid-app task. Small additive `reSlate` `PATCH+1` runtime fixes follow Standard 24 §2; broader host features (`ContainerOffsetBytes` fast-path for `A_FILE.BIN`, per-EXE overlay `EntryAddresses`, `Original`+`targetFps=30` decimation) are tracked via formal reports in `reStation\Dev\docs\reports\` and `reEngine\Dev\docs\reports\`.

---

## 4. Pre-Public Scrub & 2-Channel Release Checklist (`requireHumanReviewBeforePush: true`)

Status of pre-public gates before setting `isPublicRepo = true`, renaming remote `StreamItAllGit/HMBackToNature-Recomp` -> `MeadowValley-BackToEarth-SlateOne-04-Recomp`, or pushing publicly:
1. `[x]` **Staged Safety Backup & Pruning:** Archived full pre-scrub snapshot (`Archive\pre-scrub-v0.3.0.7z`, `12,925,878` B, `7z t` OK) and pruned legacy `Builds\v0.1.1\` + `-hf.*` directories.
2. `[x]` **Clean-Room & Hygiene Gates:** Verified `0` untracked `*.g.cs`, `*.Generated.dll`, `Builds\*\AGENTS.md`, root `Installers\`, PII workstation paths, raw UUIDs, or commercial trademarks outside `README.md` `## License & Legal`.
3. `[x]` **Dual-Track Git Config:** Updated `.gitignore` (ignores Setup EXEs, `Dev/lib/reSlate/reSlate.{Compiler,Player}.exe`, `Dev/data/`, `Dev/logs/`, `**/data/rom/`, `Dev/docs/*/`) and `.gitattributes` (`*.py text eol=lf` + binary markers for `.png`, `.ico`, `.dll`, `.exe`, `.recomp`, `.decomp`, `.7z`).
4. `[x]` **Isolated `%TEMP%` History Scrub Dry-Run:** Verified `Dev\scripts\scrub_git_history.ps1` (`git-filter-repo`) in an isolated `%TEMP%` clone (`SCRUB_OK`, `remainingViolations=0`, `authors=StreamItAllGit` preserved).
5. `[ ]` **Maintainer Sign-Off & Release Publish (`requireHumanReviewBeforePush: true`):** Obtain **explicit maintainer approval** before running live `git-filter-repo`, pushing `main` + `--prerelease` tag `v0.4.0`, and syncing GitHub Releases (`Setup.exe` + `*-Portable.zip` + `Latest.7z` + `SHA256SUMS.txt` — never Google Drive), Discord announcements, and optional manual web hub visibility.
6. Maintain Minor-Window Retention (`current MINOR + 2 prior MINORs`): prune `0.1.x` unpacked/archived releases cleanly under `v0.4.0`, and `0.2.x` at `v0.5.0`.
