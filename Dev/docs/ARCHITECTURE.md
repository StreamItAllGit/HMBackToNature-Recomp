# Architecture Guide — HMBackToNature-Recomp

- **Last Updated:** `2026-11-15` (`v0.2.0-hf.2` — Clean-Room `.recomp`, Local `<dataDir>\cache\` AOT, `Schema B` & `HM-12` Suite Fix)
- **Solution:** [`Dev/HMBackToNatureRecomp.slnx`](../HMBackToNatureRecomp.slnx) (`4` `.NET 8.0` projects, Zero Warnings)
- **Ecosystem Stack:** `Foundation v0.4.1-hf.1` · `reEngine v0.2.1-hf.1` (`0.2.x` suite) · `reStation v0.2.7` (`0.2.x` track, Gate #2)
- **Spoke Deep-Dives:** [`architecture/v0.2.0-aot-and-schema-b.md`](architecture/v0.2.0-aot-and-schema-b.md)

---

## 1. Architectural Strategy (Slim Clean-Room Module + Local AOT)

`HMBackToNature-Recomp` is a **100% Pure Simulation + Presentation Modernization** module for North American *Harvest Moon: Back to Nature* (`SLUS-01115`). Beginning in `v0.2.0` (`v0.2.0-hf.1` / `v0.2.0-hf.2`), **zero** generated C# files (`*.g.cs`) or compiled game DLLs (`*.Generated.dll`) live in Git or installer packages. Instead, the distributed `HMBackToNatureRecomp.recomp` archive contains only clean-room contracts, subsystem guards, `module.recomp.json`, and `aot-recipe.json`. On cold launch after BYO `SLUS-01115` SHA-256 verification, `reStation` generates and compiles `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll` (and `bringup.profile.json` during `--jit-bringup`) locally on the player's machine and loads it via a collectible `AssemblyLoadContext`.

| Layer / Project | Responsibility | Primary Files |
| :--- | :--- | :--- |
| **Game Module** (`HMBackToNatureRecomp.Module`) | Clean-room `IRecompGameModule`, `IModuleInputProfileProvider`, `INativeGameActionHook`, `IRecompWidescreenProvider`, `IRecompQuickSaveProvider` (`"OVLY"`), `aot-recipe.json` metadata, `A_FILE` partitions, Slot A/B overlay tracker, `0x0E`/480i VRAM guard, Part 9/XA audio inspector, sub-tick guard (`0x02U`/`0x06U` + bounded pacing), `0x0DU`/`0x01U` native action hook & settings migration (`"original"` default). | [`HMBackToNatureGameModule.cs`](../src/HMBackToNatureRecomp.Module/HMBackToNatureGameModule.cs), [`Slus01115ModuleConstants.cs`](../src/HMBackToNatureRecomp.Module/Contracts/Slus01115ModuleConstants.cs), [`Slus01115MediaAndAotHelper.cs`](../src/HMBackToNatureRecomp.Module/Hooks/Slus01115MediaAndAotHelper.cs) |
| **Thin Launcher** (`HMBackToNatureRecomp.Launcher`) | Fail-closed `AppEnvironment` containment (`APP_ISOLATED_TEST=1`), `<suiteRoot>\reEngine\engines` + persisted `settings.json` `reEngineInstallDir`/`suiteInstallDir` resolution (`HM-12`), `--tray-only` / `--verify` / `--jit-bringup` forwarding, clean-room `.recomp` + `aot-recipe.json` checks, settings/disc migration (`schemaVersion = 2`), recursive `data\rom\` discovery, and side-by-side `reEngine`/`reStation` `0.2.x` routing. | [`Program.cs`](../src/HMBackToNatureRecomp.Launcher/Program.cs), [`LauncherCliAndContainment.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherCliAndContainment.cs), [`LauncherContainmentAndModule.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherContainmentAndModule.cs), [`LauncherLoggerAndRunner.cs`](../src/HMBackToNatureRecomp.Launcher/LauncherLoggerAndRunner.cs) |
| **Setup Installer** (`HMBackToNatureRecomp.Installer`) | `Foundation.Installer v0.4.1-hf.1` 4-pillar dark chrome (`#0E0E10`, `AllowAutoStart = false`), `InstallerRuntimeContext` (`APP_ISOLATED_TEST=1`), `--profile` normalization, `Lightweight`/`Full` install profiles under `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\`, deduplicated runtime bootstrap + uninstaller preserving `data\rom\` & `saves\`, and `wizard.DrawToBitmap` offscreen preview capture (`--dump-ui-preview`). | [`Program.cs`](../src/HMBackToNatureRecomp.Installer/Program.cs), [`InstallerArgsAndContainment.cs`](../src/HMBackToNatureRecomp.Installer/InstallerArgsAndContainment.cs), [`InstallerBootstrapHelper.cs`](../src/HMBackToNatureRecomp.Installer/InstallerBootstrapHelper.cs) |
| **Automated Verification** (`HMBackToNatureRecomp.Tests`) | Synthetic xUnit verification (`72/72` tests, zero retail assets) covering `<dataDir>\cache\` AOT + host ABI compatibility + collectible ALC unload (`WeakReference`), `"OVLY"` QuickSave & `IRecompQuickSaveProvider` round-trips, `Schema B` `21`-ID + `0x0DU`/`0x01U`/`0x1D` routing, `APP_ISOLATED_TEST=1` containment + `HM-12` suite discovery, Tier A 5-Folder layout, line caps (`<= 400` / `<= 180` / `<= 220`), and zero-PII repo hygiene. | [`AotRecipeAndCacheTests.cs`](../tests/HMBackToNatureRecomp.Tests/AotRecipeAndCacheTests.cs), [`NativeActionHookAndSchemaBTests.cs`](../tests/HMBackToNatureRecomp.Tests/NativeActionHookAndSchemaBTests.cs), [`ArchitectureAndHygieneTests.cs`](../tests/HMBackToNatureRecomp.Tests/ArchitectureAndHygieneTests.cs) |

---

## 2. SLUS-01115 Guest Memory, Overlay Slots & Sub-Tick Boundaries

- **Resident Executable (`SLUS_011.15`, `ExeId = 0`):** `loadAddress = 0x80010000`, `textSizeBytes = 0x4E800` (`0x80010000`–`0x8005E800`), `pc0 = 0x80011278`. `aot-recipe.json` covers `1,682` resident entry addresses across `0x80011270..0x80048AE4` (including `0x80026CF0` `_spu_Fw1ts` and reaching boot loop PCs `0x80032D3C`, `0x800334EC`, `0x8003BA3C` via enclosing functions `0x80032CFC`, `0x800334AC`, `0x8003B9D4` plus `0x8001129C`, `0x800425A4`, `0x80011270`, `0x80032D94`, `0x80032F28`) so cold boot runs compiled native AOT code without interpreter VBlank stalls.
- **Dual-Slot Overlay Residency (`DualSlotOverlayTracker` & `DualSlotOverlayChunkCodec`):**
  - `Slot A` (`0x800B7E20`, `11` overlays anchored by gameplay `OvlPart11Id06` & title `OvlPart27Id0c`).
  - `Slot B` (`0x8012DDE8`, co-resident interior overlays `OvlPart15Id10` & `OvlPart30Id0f`).
  - Excludes the `56`-byte `.bss` tail overlap (`0x8012DDE8..0x8012DE20`) from false tamper alerts and persists co-resident `Slot A` + `Slot B` epoch state inside `"RST1"`+`"RSTX"` QuickSave `"OVLY"` chunks.
- **Presentation & Guard Modules:**
  - `AFilePartitionTable`: validates `132`-byte `A_FILE.HDT` (`33` `uint32` sector offsets) spanning `32` `A_FILE.BIN` partitions (`133,935,104` B).
  - `IsometricVramGuard`: parses `0x0E` 5-table sprite packs (`Parts 14, 18, 20, 22, 24, 26`) and enforces `4:3` default framing (`IRecompWidescreenProvider.IsActiveTrueWidescreenSupported` returns `false` in `v0.2.0` to protect `<= 320 px` indoor rooms until `v0.3.0`).
  - `Part9SoundbankInspector`: validates `pBAV`/`pQES` headers and Mode 2 Form 2 `2,336`-byte `STR/01..04.XA` framing (`0x180..0x1AA` attenuation).
  - `Slus01115SubTickHook`: reads live VSync stride from `0($gp)` (`0x8005E274`) and keeps guest RAM read-only (`Slus01115SubTickRamGuard`) when `InSubTickRender == true`.
- **Execution Tiers & Containment:** Runs in `aotWithJitFallback` by default; optional `--jit-bringup` fails fast on `0x800129E8` assert or watchdog spin with `ExitCode = 5`. Isolated verification sets `APP_ISOLATED_TEST=1` with explicit `--data-dir` (or `--tray-only` for offscreen execution).
