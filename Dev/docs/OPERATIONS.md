# Operations Runbook — HMBackToNature-Recomp (`MeadowValley-BackToEarth-SlateOne-04-Recomp`)

- **Last Updated:** `2026-11-19` *(Shipped Release: `v0.3.2` Public Beta; Next Active Target: `v0.4.0`)*
- **Stack:** `.NET 8.0` (`net8.0`) · `Foundation v0.5.0` · `reEngine v0.3.0` · `reSlate v0.3.0-hf.2` (`reStation.{Contracts,Core}` ABI preserved)
- **Container Layout:** Strictly **4 folders** at project root (`Archive/`, `Builds/`, `Dev/`, `Releases/`, dual-junctioned under `<WORKSPACE_ROOT>\Releases\Personal\HMBackToNature-Recomp\` and `<WORKSPACE_ROOT>\Releases\Personal\MeadowValley-BackToEarth-SlateOne-04-Recomp\`) — zero `Installers/` folder, zero `Builds\v<Ver>\AGENTS.md`.

---

## 1. Build, Test, Dossier Audit & Release Verification Commands

Run all commands from the project root (`Personal/HMBackToNature-Recomp/`) with Python `-B` so zero `__pycache__` artifacts remain:

```powershell
# 1. Synthetic unit regression suite (100/100 passing in Release and Debug with /warnaserror, 0 warnings, 0 retail assets)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
dotnet test Dev\HMBackToNatureRecomp.slnx -c Debug /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build -> Signed 4-Pillar Setup -> 7-File Portable.zip + Releases\ -> Archive\.7z -> audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\build_release.ps1" -Version 0.3.2

# 3. Verify / refresh aot-recipe.json cleanly from upstream MeadowValley-BackToEarth-SlateOne-04.decomp (v0.2.1, 52 modules)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\relift_slus01115.ps1" -DecompBundle "..\HarvestMoonBackToNature-PlayStation\MeadowValley-BackToEarth-SlateOne-04.decomp"

# 4. Stage 2 4-Drive Sandbox E2E verification (12/12 Foundation checks + GUI Wizard + Setup/Portable + Release ExitCode=2)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\run_stage2_sandbox_e2e.ps1" -Version 0.3.2

# 5. Live OpenGL Gameplay & Media E2E (Tests A-F, exebox-stream udp://@127.0.0.1:5004, manufactured .mcr, 30/120/Max FPS + SPU WAV)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\run_live_gameplay_e2e.ps1" -Version 0.3.2 -DiscSourcePath "<path-to-slus01115-disc>"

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
- **Stage 2 4-Drive Sandbox E2E (`v0.3.2` — `Dev\scripts\run_stage2_sandbox_e2e.ps1` + `Foundation\Dev\tools\run_sandbox_e2e.py`):**
  - Reports `GetThreadDesktop()` preflight honestly upfront (inside Antigravity agent sandboxes this executes under `WinSta0\exebox-*`, `IsPhysicalMonitor=False`) and verifies ephemeral 4-drive mounts (`SANDBOX_C_DRIVE`, `SANDBOX_D_DRIVE`, `SANDBOX_REMOVABLE_DRIVE`, `SANDBOX_DISC_DRIVE`, passing `12/12` in `7.4 s` with `hostDiffCount == 0`):
    1. **Foundation + Debug/Test Automation Build:** `12/12` Foundation sandbox checks, visible Setup Wizard GUI (`Lightweight` -> `Full` -> `Details` -> Wizard folder auto-sort -> `Install` -> `Finish` -> screenshot -> synchronous `--uninstall` with `5`-attempt `.ready`/empty-dir retry cleanup), `reSlate v0.3.0-hf.1 -> v0.3.0-hf.2` suite upgrade (`InstallerBootstrapHelper`), poisoned `LastInstallBaseDir` + misnested `v0.3.0` recovery, `LauncherSemVerHelper` discovery, `30 Hz` `VSync(2)` boot cadence, Title `PRESS START -> Menu` release latch (`Slus01115NativeActionHook`), and interactive automation flow (`F9` legacy `slot0.rst` load + `F1 -> Controls` persisted to `<dataDir>\config\settings.json`, `0` occurrences of `pc=0x8002C5B8`).
    2. **Release Build:** `build_release.ps1 -Version 0.3.2` (`Passed: True`, `FindingCount: 0`, `WarningCount: 0`), 7-file NTFS-hardlinked `Releases\v0.3.2\` + `Portable.zip`, Setup Full install, `Portable.zip` launch check, non-destructive `.mcr`/`.rst` migration into `data\memcards\` & `data\saves\`, and `--automation-port` fail-closed **`ExitCode = 2`** on both Launcher and Setup EXEs.
  - Mandatory immediate cleanup of `$env:TEMP\hmbtn*` (`RETAIL_LEAK_COUNT = 0`, `TEMP_EXISTS_AFTER_PURGE = False`).
- **Live OpenGL Gameplay & Media E2E (`v0.3.2` — `Dev\scripts\run_live_gameplay_e2e.ps1` + `live_e2e_helpers.ps1`):**
  - Runs `win-x64` inside `WinSta0\exebox-*` streamed via `exebox-stream` to `udp://@127.0.0.1:5004`, passing **`Tests A–F`** (`15/15` inspected PNGs, `0` crash dumps, `0` `0x8002C5B8` fallbacks, `4,267` CPU frames, `xaDrops=0`):
    - **Test A:** Title menu D-Pad Left (`0x0080`) + Left Stick (`0x0040`), `0` `PadSelect` leakage.
    - **Test B:** All-tier keybinds — `Global 1:1` `Cross=2016 (LT)` & right-click clear `0`; `Game 1:1` `Circle=2004 (North)` & `Del` clear `0`; `Modern PC` `move*` D-Pad defaults.
    - **Test C:** Live `30.01 FPS` @ `60 Hz` VBlank (`44100 Hz` stereo SPU WAV `rms=2199.89`, `peak=15076`), `120.00 FPS`, and `543.59 Max FPS` (`vbMax=60 Hz`, SPU WAV `rms=2434.25`, `peak=14926`, `xaDrops=0`).
    - **Test D:** Oracle-verified manufactured `.mcr` (`BASLUS-01115-FARM0`, `Spring`, `12500G`, `flags=0`) loaded `Diary 1` -> `ov=0x0E`, `submode=2` Farmhouse.
    - **Test E:** Free-roam Stick (`-90,541 -> 50,451`), D-Pad Walk (`-852,-451`), WASD (`9,410`), non-modal `quickActions` (`0x0100` `PadL2`), Rucksack open (`0x8006C844=0x18000000`, D-Pad Left `0x0080`), clean Circle close.
    - **Test F:** `+610` CPU frames stability burst (`xaDrops=0`).

### `v0.3.2` Gameplay Context, VBlank Guard & Presentation Diagnostics
- **Suite-First Installer Resolution & `v0.3.0-hf.2` Upgrade (`InstallerPathResolver` / `InstallerWizardAutoSort` / `InstallerBootstrapHelper`):** Priority chain checks valid existing game install -> misnested install collapse -> `HKCU\...\Uninstall\reEngine\InstallLocation` -> `REENGINE_HOME` -> `reSlate`/`reStation`/legacy game keys -> sanitized `LastInstallBaseDir` -> canonical `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04`. Duplicate `reEngine\reEngine` paths are eliminated; Wizard auto-sorts generic parents into `<chosen>\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04` and keeps `--reengine-dir` synchronized two-way while preserving standalone CLI `--install-dir` paths; `InstallerBootstrapHelper` detects `reSlate < 0.3.0-hf.2` and upgrades automatically.
- **Misnested `v0.3.0` Self-Healing & `--confirm-legacy-cleanup`:** Detects `engines\...\StreamItAll\...` installs, migrates `data\{rom,saves,memcards,config}` cleanly (stripping poisoned `suiteInstallDir`), repairs `HKCU\Software\StreamItAll\LastInstallBaseDir`, and prompts interactively (or honors `--confirm-legacy-cleanup` in `--silent` mode) before pruning legacy binaries and empty wrapper directories.
- **Hotfix SemVer, Defensive VBlank Guard & Gameplay Predicates:** `LauncherSemVerHelper` ranks `-hf.<n> > stable` so `reSlate v0.3.0-hf.2` resolves when `engineVersion == "0.3.0"`. `Slus01115VSyncHelper` guards `< 64`-cycle `NextVBlankCycle` remainders and `ArgumentException` fallbacks cleanly on `0x80032CFC` vs `0x800575D4`. `Slus01115CadenceHelper` (`MaxSubFramesPerTick = 8`, `TargetFps <= 0 -> Max`) and `Slus01115InputProfile.IsGameplayContextActive` check `0x8005E39C` (`0x02, 0x06, 0x0E, 0x0F, 0x13, 0x14`), `0x80070CC0` (`0, 2, 4`, rejecting `1`), `DialogueActiveAddr = 0x8006C904`, `CoreEngineFlags0Addr = 0x8006C844 & 0x18000000`, and HUD/Shop/Map modal addresses while excluding `PlayerStatusFlagsAddr = 0x80071A6C` (`0x20000000`, free-roam action animation substate).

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
5. `[ ]` **Maintainer Sign-Off & Release Publish (`requireHumanReviewBeforePush: true`):** Obtain **explicit Stream `ask_question` approval** before running live `git-filter-repo`, pushing `main` + `--prerelease` tag `v0.3.2`, and syncing GitHub Releases (`Setup.exe` + `*-Portable.zip` + `Latest.7z` + `SHA256SUMS.txt` — never Google Drive), Discord `/post`, and optional manual Notion web visibility (`*.notion.site`).
6. Maintain Minor-Window Retention (`current MINOR + 2 prior MINORs`): prune `0.1.x` unpacked/archived releases cleanly when advancing to `v0.4.0`, and `0.2.x` at `v0.5.0`.
