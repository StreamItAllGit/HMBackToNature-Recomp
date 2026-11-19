# Architecture Guide — MeadowValley BackToEarth (SlateOne) 04 Recomp

- **Last Updated:** `2026-11-19` *(Shipped `v0.3.0` Public Beta -> `v2.0.0` Summit)*
- **Solution & Workspace:** [`Dev/HMBackToNatureRecomp.slnx`](../HMBackToNatureRecomp.slnx) (`4` `.NET 8.0` projects, Zero Warnings) · Local workspace path remains `Personal/HMBackToNature-Recomp/`
- **Ecosystem Stack (`v0.3.0`):** `Foundation v0.5.0` · `reEngine v0.3.0` (`reEngine.Host.dll`, `SDL3.dll`) · `reSlate v0.3.0` (`reStation.{Contracts,Core}` ABI preserved, Proving Ground Gate #2)
- **Extended Chapters:** [`ARCHITECTURE.AotAndControls.md`](ARCHITECTURE.AotAndControls.md)

---

## 1. Architectural Strategy & Static Recompilation Mandate

`MeadowValley BackToEarth (SlateOne) 04 Recomp` implements **100% Pure Simulation + Presentation Modernization** for North American `SLUS-01115`:
- **Static Recompilation Non-Emulator Mandate:** `reEngine` + `reSlate` operate strictly as an **AOT-primary static recompilation stack** (native `<dataDir>\cache\<moduleId>\<cacheKey>\<moduleId>.Generated.dll` primary; Tier 3 native CoreCLR RyuJIT / pre-decoded Zero-RWX `ThreadedIrBackend` secondary for unlifted/bring-up blocks via `--jit-bringup`). The clean-room interpreter (`PsxInterpreter`) stays quarantined strictly to explicit `--execution-tier interpreterOracle` differential checks.
- **Zero-Asset Day-1 Clean-Room Split:** Zero `*.g.cs` files, `*.Generated.dll` binaries, retail disc images, extracted assets, or system ROMs are stored in Git or shipped in `Builds\`/`Releases\`. All `*.g.cs` lifting and compilation happen locally on the player's machine against user-supplied `SLUS-01115` media.
- **Separate Native Port Boundary:** Any future zero-emulation `P0–P5` native rewrite lives in a completely independent repository (`portProjectPath != recompProjectPath`); this module remains strictly a slim `.recomp` layer on `reEngine` + `reSlate`.

### Component Boundaries (`Dev/src/`)

| Layer / Project | Implemented (`v0.3.0`) Responsibilities | Primary Files |
| :--- | :--- | :--- |
| **Game Module** (`HMBackToNatureRecomp.Module`) | Clean-room `IRecompGameModule`, `IModuleInputProfileProvider` (`ControlOptions` via `metadataJson`), `INativeGameActionHook` (preserves analog axes via `PsxCpu.GetControllerAxes` + separates `Esc` pause from `menuCancel`), `IRecompWidescreenProvider`, `IRecompQuickSaveProvider` (`"OVLY"`), `aot-recipe.json` metadata (`4,334` entries incl. `0x8002C5B8`), `TextScopedOverlayModuleAdapter`, `A_FILE` partitions, Dual-Slot overlay tracker, `0x0E`/480i VRAM guard, Part 9/XA audio inspector, sub-tick guard (`0x02U`/`0x06U`), `SaveMigrationHelper`, & `SettingsMigrator` (`data\config\settings.json`). | [`HMBackToNatureGameModule.cs`](../src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs), [`Slus01115ModuleConstants.cs`](../src/HMBackToNatureRecomp.Module/Contracts/Slus01115ModuleConstants.cs), [`Slus01115MediaAndAotHelper.cs`](../src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs) |
| **Thin Launcher** (`HMBackToNatureRecomp.Launcher`) | Fail-closed `AppEnvironment` containment (`APP_ISOLATED_TEST=1`), side-by-side `reSlate` + `.ready` marker discovery (with `reStation` alias fallback), `<dataDir>\config\settings.json` + non-destructive legacy `hmbacktonature-recomp` / `SLUS-01115` `.mcr` & `.rst` remap into `data\memcards\` & `data\saves\`, recursive `data\rom\` discovery, `--require-backend`/`--save-dir`/`--fixture`/`--doctor`/`--dump-audio`/`--dump-screenshot` forwarding, `ShouldWaitForPlayerExit` waiting on `--automation-port`, & Release `--automation-port` fail-closed (`ExitCode = 2`). | [`Program.cs`](../src/HMBackToNatureRecomp.Launcher/Program.cs), [`LauncherCliAndContainment.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherCliAndContainment.cs), [`LauncherContainmentAndModule.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherContainmentAndModule.cs), [`LauncherLoggerAndRunner.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherLoggerAndRunner.cs) |
| **Setup Installer** (`HMBackToNatureRecomp.Installer`) | `Foundation.Installer` `v0.5.0` 4-pillar dark chrome (`AllowAutoStart = false`), declarative `installer.manifest.json` (`schemaVersion: 2`), `InstallerEngine` `LastInstallBaseDir`, `.ready` marker emission/cleanup, synchronous in-place `--uninstall` via `StandardInstallerHost.Run`, Debug-only `Foundation.Automation` loopback hook (`0` Release automation refs / `ExitCode = 2`), `reEngine v0.3.0` + `reSlate v0.3.0` bootstrap payloads, preserving `data\rom\`, `data\config\`, `data\memcards\`, and legacy `data\saves\`. | [`Program.cs`](../src/HMBackToNatureRecomp.Installer/Program.cs), [`InstallerArgsAndContainment.cs`](../src/HMBackToNatureRecomp.Installer/InstallerArgsAndContainment.cs), [`InstallerBootstrapHelper.cs`](../src/HMBackToNatureRecomp.Installer/InstallerBootstrapHelper.cs) |
| **Automated Verification** (`HMBackToNatureRecomp.Tests`) | Synthetic xUnit verification (`78/78` passing in Release and Debug with `/warnaserror`, `0` warnings, `0` retail assets) covering coded-identity contracts, byte-identical root/manifest `module.recomp.json` sync, `.text`-scoped overlay adapters, `ControlOptions` + legacy `.mcr`/settings migration, 7-file `Portable.zip` + binary purity checks, and Stage 2 4-drive Sandbox E2E (`12/12` Foundation checks + GUI Wizard + Setup/`Portable.zip` + Release `ExitCode = 2`). | [`AotRecipeAndCacheTests.cs`](../tests/HMBackToNatureRecomp.Tests/AotRecipeAndCacheTests.cs), [`NativeActionHookAndSchemaBTests.cs`](../tests/HMBackToNatureRecomp.Tests/NativeActionHookAndSchemaBTests.cs), [`ArchitectureAndHygieneTests.cs`](../tests/HMBackToNatureRecomp.Tests/ArchitectureAndHygieneTests.cs) |

---

## 2. SLUS-01115 Guest Memory, Overlay Slots & `v0.3.0` AOT Optimizations

- **Resident Executable (`SLUS_011.15`, `ExeId = 0`):** `loadAddress = 0x80010000`, `textSizeBytes = 0x4E800` (`0x80010000`–`0x8005E800`), `pc0 = 0x80011278`.
  - **`0x8002C5B8` Boot Fallback Fix (`v0.3.0`):** `aot-recipe.json` (`14` EXEs, `4,334` unique sorted entries) merges upstream `MeadowValley-BackToEarth-SlateOne-04.decomp` (`v0.2.1`, `52` D4a modules) and explicitly seeds resident entry `0x8002C5B8` (`2147665336`), eliminating live-boot fallbacks.
  - **`0x800129E8` Assert Stub:** `0x800129E8` executes `break 0x400` on non-zero `$a0`; guarded via static handling and `--jit-bringup` (`ExitCode = 5`).
- **Dual-Slot Overlay Residency & `.text`-Scoped Adapter (`v0.3.0` Hot-Path Optimization):**
  - `Slot A` (`0x800B7E20`, `11` overlays anchored by gameplay `OvlPart11Id06` & title `OvlPart27Id0c`) + co-resident `Slot B` (`0x8012DDE8`, `OvlPart15Id10` & `OvlPart30Id0f`).
  - **`.data`/`.bss` Thrash Bottleneck:** `aot-recipe.json` registers full partition sizes (`483,328` B for Part 11; `57,344` B for Part 27), spanning mutable `.data`/`.bss` (`0x80126FE0`, `0x8012D52C`, `0x800C4A24`, and the `56`-B Part 11 `.bss` overlap `0x8012DDE8..0x8012DE20`). Any guest write bumps `CurrentGeneration` in `PsxCpu` and triggers full-partition SHA-256 re-hashing that fails to match `ContentSha256Hex`, kicking Part 11/27 out of AOT into Tier 3 JIT.
  - **Module Fix (`TextScopedOverlayModuleAdapter`):** Wraps each compiled `IOverlayRecompModule` in `Slus01115MediaAndAotHelper` to expose immutable **`.text`-only** `LoadRamAddress`, `ContentSizeBytes`, and `ContentSha256Hex` from `Slus01115ModuleConstants.Binaries` while forwarding dispatch cleanly (`Part 11` `.text 0x800BBC34`, `416,588` B; `Part 27` `.text 0x800B7EEC`, `11,636` B).
- **Upstream `.decomp` Consumption (`MeadowValley-BackToEarth-SlateOne-04.decomp` `v0.2.1`):**
  - Clean-room `68`-entry archive (`1.29 MB`) containing `module.decomp.json`, `52` cohesive `D4a` warning-free C modules (`Dev/schemas/d4_rewrites/*.json`), `functions_catalog.json` (`2,575` game funcs), `clusters.json` (`3,828` funcs / `23` domains), `globals_map.json`, `standalone_integrity.json`, and `d4_build_report.json` (`12/12` Q12 GTE/sim parity). Consumed read-only in `relift_slus01115.ps1 -DecompBundle` without ever copying `Corpus\` downstream.
  - *Open Upstream Optimization Proposal (filed to `reStation\Dev\docs\reports\`):* Optional `ContainerOffsetBytes` (converting `PlayerMediaResolver` warm/cold `133.9 MB` `A_FILE.BIN` brute-force sector scans from O(N) multi-GB hashing to O(1) `< 20 ms`), per-EXE `EntryAddresses` preservation for overlapping `Slot A`/`Slot B` seeds, and `reSlate.Compiler.runtimeconfig.json` framework-dependent fix.

---

## 3. Tracked Failure Mode Matrix (`FM-HMB-01` – `FM-HMB-14`)

| ID | Failure Mode & Empirical Anchor | Target Gate | Mitigation |
| :--- | :--- | :---: | :--- |
| **`FM-HMB-01`** | Retail media / historical `v0.1.1` `*.g.cs` commits (`869` files) / `Builds\v0.1.1\*.Generated.dll` leak | `v0.3.0` | Purge `Builds\v0.1.1\`, `Archive\pre-scrub-v0.3.0.7z` + `git-filter-repo`, `Assert-CleanRoomTree` (`RETAIL_LEAK_COUNT = 0`) |
| **`FM-HMB-02`** | `Part 11` `.bss` (`0x8012DDE8..0x8012DE20`, `56 B`) + mutable `.data` writes thrash AOT overlay SHA-256 | `v0.3.0` | `TextScopedOverlayModuleAdapter` (`.text`-only hash bounds) + `"HMOV"` v1 `"OVLY"` QuickSave tests |
| **`FM-HMB-03`** | `0x0E` sprite / `480i` VRAM collisions or `<= 320 px` compact indoor room void bleed in widescreen | `v0.4.0` | Keep `4:3` default in `v0.3.0`; edge-clamp `<= 320 px` rooms, pin `4:3` HUD, shield `p11_animl` (`x >= 0x140`) |
| **`FM-HMB-04`** | `Part 9` `pBAV`/`pQES` or M2F2 `STR/01..04.XA` underruns / fade desync (`0` Redbook tracks on `SLUS-01115`) | `v0.3.0` / `v0.4.0` | `reSlate v0.3.0` `60 Hz` SPU lock (`735` samples/VBlank) + `0x180..0x1AA` XA fade checks (`xaDrops == 0`) |
| **`FM-HMB-05`** | Sub-tick RAM mutation, OT scratch overwrite, `ReStationHost.ForwardSubTickHook` double-entry, or `480i` shimmer | `v0.3.0` / `v0.4.0` | `Slus01115SubTickRamGuard` (`0` violations), OT restore, `480i` suppress |
| **`FM-HMB-06`** | Unlifted `0x8002C5B8` (`5` boot hits) / `48` bringup hits prevent `staticAotOnly` | `v0.3.0` / `v0.5.0` | `v0.3.0`: lift `0x8002C5B8` (`0` boot fallbacks); `v0.5.0`: `jit=0, threadedIr=0, interp=0` (`isPureStaticReady = true`) |
| **`FM-HMB-07`** | `HM-13` `Continue` memcard loop + `moduleId` cutover orphaning `memcard_{hmbacktonature-recomp,SLUS-01115}_slot*.mcr` | `v0.3.0` | `reSlate v0.3.0` `SIO0 0x81`/`_new_card` + non-destructive legacy `.mcr`/`.rst` rename migration into `data\memcards\` |
| **`FM-HMB-08`** | `HM-14` `Original` mode + `targetFps=30` runs 60 Hz in `reSlate v0.3.0`; `363 ms` hot-swap CPU spike | `v0.3.0` | Report additive `reSlate v0.3.1` `Original`+`targetFps=30` decimation fix; assert `VSync(2)` cadence & `p99Ms <= 20 ms` on hot-swap |
| **`FM-HMB-09`** | `HM-15` doubled menu inputs, `Esc` dual `Start+Circle` bind, & per-frame `0x80` analog axis clobber | `v0.3.0` / `v0.4.0` | Single-edge `reSlate v0.3.0` + fix `Esc` conflict & preserve `GetControllerAxes` in `Slus01115NativeActionHook` |
| **`FM-HMB-10`** | Cold (`71–81s`) / Warm (`23–39s`) AOT startup stalls from `134 MB` `A_FILE.BIN` brute-force SHA-256 scans | `v0.3.0` / `v0.4.0` | File upstream `ContainerOffsetBytes` O(1) hint + verify disc-hash cache key instead of wrapper `.7z` hash |
| **`FM-HMB-11`** | Launcher/Installer fail to detect `reSlate.exe` / `.ready` or diverge on flat `data\settings.json` vs `data\config\settings.json` | `v0.3.0` | Probe `reSlate` + `.ready` first (`reStation` fallback); migrate atomically to `data\config\settings.json` |
| **`FM-HMB-12`** | Trademark leaks (`Standard 22 §4`), `Builds\v<Ver>\AGENTS.md`, or outer `Installers\` directory in `v0.3.0` Public Beta | `v0.3.0` | Full `MeadowValley-BackToEarth-SlateOne-04` cutover, stop `Builds\*\AGENTS.md` & `Installers\`, human-gated `git-filter-repo` |
| **`FM-HMB-13`** | Release `Foundation.Automation` / WinForms PE leak or missing 7-file `Portable.zip` & 4-drive Sandbox E2E | `v0.3.0` | Conditional Debug-only `Foundation.Automation` (`Release` `ExitCode = 2`), `Assert-BinaryPurity`, NTFS-hardlinked `Portable.zip`, 4-drive E2E |
| **`FM-HMB-14`** | `D4a` vs `D4b` trace gap & multi-backend (`opengl`, `vulkan`, `parallelCpu`) divergence through Year-3 credits | `v0.5.0` / `v1.0.0` | Upstream `D4b` `d4b_lockstep_report.json` cross-check + `10/10` tri-backend fixtures + human playtest sign-off |

---

## 4. Coded Identity Cutover Architecture (`v0.3.0` — Low-Churn Seam)

While keeping local workspace folder `Personal/HMBackToNature-Recomp/`, `HMBackToNatureRecomp.slnx`, and internal `HMBackToNatureRecomp.*` C# namespaces stable to avoid unnecessary Git churn, all public, contract, assembly-output, and installer identities cut over cleanly per `SeriesMap.json`:
- **Package / Module ID:** `meadowvalley-backtoearth-slateone-04` (`LegacyModuleIds = ["hmbacktonature-recomp"]`)
- **Output Assemblies & Cartridges:** `MeadowValley-BackToEarth-SlateOne-04.recomp.dll`, `MeadowValley-BackToEarth-SlateOne-04.exe`, `app\MeadowValley-BackToEarth-SlateOne-04.recomp`, `MeadowValley-BackToEarth-SlateOne-04-Setup-v0.3.0-win-x64.exe`, `MeadowValley-BackToEarth-SlateOne-04-v0.3.0-win-x64-Portable.zip`
- **Engine Target:** `engineId: "reSlate"`, `engineVersion: "0.3.0"`, `compatibleEngineTrack: "0.3.x"`, `supportedEngineTracks: ["0.3.x"]` (`module.recomp.json` at root `Dev\` and `Manifests\` kept byte-identical via unit test assertion).
