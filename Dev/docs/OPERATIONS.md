# Operations Runbook — HMBackToNature-Recomp (`MeadowValley-BackToEarth-SlateOne-04-Recomp`)

- **Last Updated:** `2026-11-18` *(Shipped Baseline: `v0.2.0-hf.2`; `/scope` Refreshed Target: `v0.3.0` Public Beta)*
- **Stack:** `.NET 8.0` (`net8.0`) · Baseline `Foundation v0.4.1-hf.1` / `reEngine v0.2.1-hf.1` / `reStation v0.2.7` -> Target `Foundation v0.5.0` / `reEngine v0.3.0` / `reSlate v0.3.0`
- **Container Layout:** Strictly **4 folders** at project root (`Archive/`, `Builds/`, `Dev/`, `Releases/`, junctioned at `D:\Projects\Releases\Personal\`) — zero `Installers/` folder, zero `Builds\v<Ver>\AGENTS.md`.

---

## 1. Build, Test, Dossier Audit & Release Verification Commands

Run all commands from the project root (`Personal/HMBackToNature-Recomp/`) with Python `-B` so zero `__pycache__` artifacts remain:

```powershell
# 1. Synthetic unit regression suite (0 retail assets required; run Debug too when touching UI/automation)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
dotnet test Dev\HMBackToNatureRecomp.slnx -c Debug /p:TreatWarningsAsErrors=true

# 2. Single-pass release packaging (Build -> Signed 4-Pillar Setup -> 7-File Portable.zip + Releases\ -> Archive\.7z -> audit_installer)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\build_release.ps1" -Version 0.3.0

# 3. Verify / refresh aot-recipe.json cleanly from upstream MeadowValley-BackToEarth-SlateOne-04.decomp (v0.2.1, 52 modules)
powershell -NoProfile -ExecutionPolicy Bypass -File "Dev\scripts\relift_slus01115.ps1" -DecompBundle "..\HarvestMoonBackToNature-PlayStation\MeadowValley-BackToEarth-SlateOne-04.decomp"

# 4. Documentation, AGENTS.md, anti-overclaim & 4-folder layout audits
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\.gemini\config\skills\scope\scripts\audit_dossier.ps1" -ProjectPath "."
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:USERPROFILE\.gemini\config\skills\graduate\scripts\scaffold_project.ps1" -ProjectName "HMBackToNature-Recomp" -Group "Personal" -AuditOnly

# 5. Offline task graph verification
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
- **Stage 2 4-Drive Sandbox E2E (`v0.3.0` Target — `Foundation\Dev\tools\run_sandbox_e2e.py`):**
  - Tests two builds in ephemeral temp mounts (`SANDBOX_C_DRIVE`, `SANDBOX_D_DRIVE`, `SANDBOX_REMOVABLE_DRIVE`, `SANDBOX_DISC_DRIVE` with `hostDiffCount == 0`):
    1. **Debug / Test Build:** Visible Setup Wizard (`Lightweight` + `Full`) + visible Launcher/Player flow verifying **non-blank** inspected screenshots (`0x8002C5B8` 0 boot fallbacks, `HM-13` Continue/Diary memcard load, `HM-14` `30 Hz` / `60 Hz` cadence, `HM-15` single-edge New Game selection, `F1 -> Controls`, `F3` telemetry, persisted `<dataDir>\config\settings.json`, and legacy `memcard_*.mcr` migration).
    2. **Release Build:** Installer `--verify`, `--uninstall` (preserving `data\rom\`, `data\config\`, `data\memcards\`), `Portable.zip` unpacked launch check, and `--automation-port` fail-closed **`ExitCode = 2`**.
  - Mandatory immediate cleanup of `$env:TEMP\hmbtn-qa-*` (`RETAIL_LEAK_COUNT = 0`, `TEMP_EXISTS_AFTER_PURGE = False`).

### Exit Code Quick Reference (`INTERFACES.md`)
`0` Pass / Clean Exit · `1` Fatal Fault · `2` Bad CLI Usage / Disallowed Release `--automation-port` · `3` Containment Fault · `4` Missing Engine/Module/Disc or SHA Mismatch · `5` `--jit-bringup` Watchdog · `6` Unavailable `--require-backend` · `130` Cancelled (`SIGINT`).

---

## 3. 2-Tier Log Roots & Production Safety Boundaries

Always sweep **both** log roots (reading the `20–50` lines preceding any warning/error) before diagnosing runtime issues:
1. **Tier 1 Installed Production (Strictly Read-Only during audits/tests):**
   - Current baseline install: `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\logs\` (plus custom install roots such as `D:\Games\Misc\StreamItAll\reEngine\games\HMBackToNatureRecomp\logs\` -> migrating to `MeadowValley-BackToEarth-SlateOne-04\logs\` at `v0.3.0`).
2. **Tier 2 Development Workspace:** `Dev\logs\` (contains only `.gitkeep` at clean baseline).

- **Read-Only Upstream Trees:** Never edit `Foundation\`, `SharedLibs\Foundation\`, `_DevBible\`, `reStation\`, `reEngine\`, or `HarvestMoonBackToNature-PlayStation\` (`Corpus\` never copied downstream) mid-app task. Small additive `reSlate` `PATCH+1` runtime fixes follow Standard 24 §2; broader host features (`ContainerOffsetBytes` fast-path for `A_FILE.BIN`, per-EXE overlay `EntryAddresses`, `Original`+`targetFps=30` decimation) are tracked via formal reports in `reStation\Dev\docs\reports\` and `reEngine\Dev\docs\reports\`.

---

## 4. `v0.3.0` Pre-Public Scrub & 4-Channel Release Checklist (`requireHumanReviewBeforePush: true`)

Before setting `isPublicRepo = true`, renaming remote `StreamItAllGit/HMBackToNature-Recomp` -> `MeadowValley-BackToEarth-SlateOne-04-Recomp`, or pushing publicly:
1. Archive a compressed full pre-scrub safety backup (`Archive\pre-scrub-v0.3.0.7z`) and prune any legacy `Builds\v0.1.1\` containing old `*.Generated.dll` artifacts.
2. Verify `0` untracked `*.g.cs`, `*.Generated.dll`, `Builds\*\AGENTS.md`, root `Installers\`, PII workstation paths, raw UUIDs, or commercial trademarks outside `README.md` `## License & Legal`.
3. Update `.gitignore` (ignore Setup EXEs, `Dev/lib/reSlate/*.exe`, `Dev/data/`, `Dev/logs/`, `**/data/rom/`, `Dev/docs/*/`) and `.gitattributes` (`*.py text eol=lf` + binary markers for `.png`, `.ico`, `.dll`, `.recomp`, `.decomp`).
4. Run `git-filter-repo` to scrub `v0.1.1` historical `*.g.cs` and trademark strings cleanly from commit history (preserve verified `StreamItAllGit` author identity).
5. Write a gitignored pre-public audit report in `Dev\docs\reports\` and obtain **explicit Stream `ask_question` sign-off** before pushing `main` + `--prerelease` tag `v0.3.0` and syncing GitHub (`Setup.exe` + `*-Portable.zip` + `Latest.7z` + `SHA256SUMS.txt`), Google Drive, Discord `/post`, and Notion web visibility (`*.notion.site`).
6. Maintain Minor-Window Retention (`current MINOR + 2 prior MINORs`): prune `0.1.x` unpacked/archived releases cleanly when advancing to `v0.4.0`, and `0.2.x` at `v0.5.0`.
