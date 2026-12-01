# MeadowValley BackToEarth (SlateOne) 04 Recomp — Strategic Roadmap

Current baseline: **v0.5.0 (Enhanced RC)** | Active target: **v1.0.0 (Confirmed Gold)** | North Star: **v1.0.0 Confirmed Gold -> v2.0.0 Summit** | See [CHANGELOG.md](../../CHANGELOG.md) for detailed release notes.

```mermaid
flowchart LR
    V050["v0.1.0 - v0.5.0 (Shipped)\nPure Win32 Setup, Pure Static 14/14, Trace Parity, Rumble, Isolated Saves & 10-Fixture RC"] --> V100["v1.0.0 (Active Target)\nFull Playthrough Sign-Off (SLUS-01115)"]
    V100 --> V200["v2.0.0 (Summit)\n10-Platform Save Portability & First-Party Achievements"]
```

---

## 1. North Star Goal

Deliver a **100% Pure Simulation + Presentation Modernization** clean-room `SlateOne` (`MIPS32 R3000A` + `GTE`) static recompilation of North American `SLUS-01115` as a lockstep proving ground (alongside `CrownDepths-ForsakenIsle-SlateOne-02-Recomp`) on `reSlate` and `reEngine`:
- **`v1.0.0` (Confirmed Gold — `win-x64`):** 100% pure static overlay execution (`0` JIT or interpreter fallbacks), upstream multi-scene trace parity, `10/10` seasonal/overlay fixtures verified across `opengl`, `vulkan`, and `parallelCpu`, Smart Isometric `16:9`/`21:9` framing with `4:3` HUD anchoring, `60–240+ Hz` interpolation without mutating simulation math, analog gamepad rumble, isolated dual-slot `BASLUS-01115` `.mcr` memory cards, optional `<dataDir>\hdpacks\`, and mandatory human playthrough sign-off through Year-3 evaluation and credits.
- **`v2.0.0` (Cross-Platform Summit):** Portable `.mcr` and quick-save states alongside first-party clean-room achievements (`recomp-achievements`) across `10` target platforms, with zero bundled copyrighted media and zero external third-party achievement clients.

---

## 2. Active In-Dev Milestone (`v1.0.0` — Confirmed Gold, `win-x64`)

**Cornerstone Theme:** Complete human-verified Year-1 through Year-3 playthrough certification on `reSlate v1.0.0` + `reEngine v1.0.0`:

- [ ] **Full Year-1..Year-3 Playthrough Certification (`MV-1001`):** Verify the full North American `SLUS-01115` campaign from Spring Year 1 through Year-3 evaluation, credits roll, and `Party Picture` save flag on desktop `win-x64`.
- [ ] **Confirmed Gold GA Distribution (`MV-1002`):** Ship the signed 7-file `v1.0.0` GA distribution (`Setup.exe`, `Portable.zip`, end-user guides, release notes, changelog, and `SHA256SUMS.txt`).

---

## 3. Upcoming Milestones (`v2.0.0`)

### `v2.0.0` — 10-Platform Summit & First-Party Achievements (`recomp-achievements`)
- **Cornerstone Theme:** Portable multi-OS rollout and clean-room achievement tracking on `reEngine v2.0.0` + `reSlate v2.0.0`.
- **Deliverables:** Scale portable `.mcr` and `"RST1"`+`"RSTX"` save states across `10` desktop, handheld, mobile, web, and console targets; register and ship a clean-room `recomp-achievements` manifest evaluated strictly at committed simulation tick-ends (`InSubTickRender == false`) feeding `reEngine` toasts and `uStation`'s local vault (`0` external third-party achievement clients).

---

## 4. Completed Milestones

- [x] **`v0.5.0` (2026-11-29 — Pure Win32 Setup, `100%` Pure Static `14/14` Readiness, Multi-Scene Trace Parity, `360°` Analog Rumble, Isolated `.mcr` & `10`-Fixture RC):** Upgraded onto `Foundation v0.6.0` + `reEngine v0.7.0` + `reSlate v0.4.0`; migrated Setup onto pure Win32 (`WizardControl` / `InstallerWizardForm.RunDialog()` + `MessageBoxW`, stripping `System.Windows.Forms` and `Foundation.UI` from Release binaries); added `Slus01115PureStaticReadiness` (`14/14` `isPureStaticReady = true`, `jit=0, threadedIr=0, interp=0`), `Slus01115TraceParityVerifier` (`4` oracle scenes incl. Year-3 credits), `360°` radial analog deadzone (`0x5C..0xA4`) + zero-RAM `Slus01115HapticRumbleController` (`0x42–0x4D`), fail-closed `--save-dir` dual-slot `bu00:`/`bu10:` `.mcr` + `.rst` isolation, `--open` / `uStation` CLI parity (`--rumble`/`--no-rumble`, `--cdda-volume`, `--pad1-type`, `--pad2-type`, `--fullscreen`/`--window`, `--overscan`, `--audio-driver`, `--promote-profile`, `--require-pure-static`), `SettingsMigrator` + `7` `ControlOptions`, `131/131` Release & Debug `/warnaserror` tests (`0` warnings), `10/10` tri-backend certification fixtures, and `T5` pre-package CLI + Win32 Wizard Stage 2 E2E (`0` open reports). ([Notes](../../CHANGELOG.md#050---2026-11-29))
- [x] **`v0.4.0` (2026-11-28 — Shared Host GPU, Smart Isometric `16:9`/`21:9`, `60–240+ Hz`, Fast-Forward / Cutscene Skip & `hdpacks\`):** Upgraded onto `reSlate v0.3.3` + `reEngine v0.5.0` + `Foundation v0.5.5`, enabling shared `Vulkan` & bit-exact `ParallelCpu` rendering, `SmartIsometricViewportPolicy` (`<= 320 px` indoor clamp, `4:3` HUD pin, `480i`/fade/modal fallback), live `60–240+ Hz` camera/farmer/coop/barn sub-tick smoothing with `4KB` dirty-page bitmask rollback (`0` RAM violations), audio-safe `Fast-Forward` (`F6`) & `ISkipCutsceneHook` (`F7`), `<dataDir>\hdpacks\` (`HdTexturePackShield` + `p11_animl` protection), `CHARTER.md` + `.github/` templates, `113/113` Release + Debug `/warnaserror` unit tests (`0` warnings), Stage 2 4-drive Sandbox (`12/12` in `9.994s`), and `42/42 VERIFIED` Live Tri-Backend E2E surfaces (`OpenGL`, `ParallelCpu`, `Vulkan`, `Test Q`, `Test G` `2.72s`). ([Notes](../../CHANGELOG.md#040---2026-11-28))
- [x] **`v0.3.4` (2026-11-23 — Diary Save Fix `A0:0x1A` & Warm Launch `< 3s`):** Upgraded onto `reSlate v0.3.2` + `reEngine v0.5.0` + `Foundation v0.5.5`, fixed BIOS `A0:0x1A` `strncpy` for `BASLUS-01115-FARM0..3` diary saves, skipped redundant warm `.7z` extraction (`2.72–2.74s`), and certified real bedside `Diary 2` save/reload (`106/106` Release & Debug tests). ([Notes](../../CHANGELOG.md#034---2026-11-23))

- [x] **`v0.3.3` (2026-11-19 — Opening Cutscene XA Rollover, QuickSave/QuickLoad VRAM & `Pc` Sync, and `.text`-Scoped AOT Recovery):** Bundled `reSlate v0.3.0-hf.3` fixing `CdlGetlocP` (`0x11`) vs `CdlGetlocL` (`0x10`) minute-rollover subchannel layout, owner-thread OpenGL `_vramFbo` readback + `PsxGpu.SyncBackendToVramMirror()` before QuickSave capture and live backend hot-swaps (non-black VRAM restore), `Call()`/`ResumeMidStack()`/`Slus01115VSyncHelper` `Pc` alignment, `TextScopedOverlayModuleAdapter` (`ITextScopedOverlayRecompModule`) + `MipsLifter` loop/call `MidEntries` preventing post-QuickLoad `483 KB` SHA thrash (`644 ms -> <20 ms`), `104/104` Release + Debug `/warnaserror` tests (`0` warnings), Stage 2 4-drive Sandbox E2E, and extended Live OpenGL Gameplay E2E (incl. `F5` QuickSave -> `F9` QuickLoad VRAM & AOT recovery). ([Notes](../../CHANGELOG.md#033---2026-11-19))
- [x] **`v0.3.2` (2026-11-19 — All-Tier Controller Rebinding, Menu/Gameplay Isolation, Accurate `30`/`>60`/`Max` Presentation & VBlank Crash Fix):** Bundled `reSlate v0.3.0-hf.2` with `< 64`-cycle VBlank clamp protection, `Original` `30 FPS` decimation & inter-VBlank `120–240+/Max` OpenGL presentation at locked `60 Hz` SPU audio, async `libmcrd` + `ToT[10]` snapshot parity, all-tier controller rebinding (`Global 1:1`, `Game 1:1`, `Modern PC`, `LT`/`RT` triggers, `0` clearability), clean Menu D-Pad + Left Stick navigation, isolated `KbmMoveMask`/`ControllerDpadClaimedByNonMoveMask` Free-Roam routing, verified gameplay context predicates (`0x8006C904`, `0x8006C844 & 0x18000000`, `0x02..0x14` overlays), `100/100` Release + Debug `/warnaserror` unit tests (`0` warnings), Stage 2 4-drive Sandbox E2E (`12/12`), and Live OpenGL Gameplay E2E (`Tests A–F`, `15/15` inspected screenshots, `4,267` CPU frames, `0` crashes/fallbacks). ([Notes](../../CHANGELOG.md#032---2026-11-19))
- [x] **`v0.3.1` (2026-11-19 — Production Recovery, Hotfix SemVer & Authentic `30 Hz` Cadence / Title Edge Fix):** Added suite-first Setup path resolution (`InstallerPathResolver`), interactive Wizard folder auto-sorting with two-way `--reengine-dir` sync (`InstallerWizardAutoSort`), misnested `v0.3.0` self-healing & `--confirm-legacy-cleanup`, `LastInstallBaseDir` self-repair, and hardened `.ready`/empty-dir uninstall retries; added `-hf.<n> > stable` SemVer precedence (`LauncherSemVerHelper`) resolving `reSlate v0.3.0-hf.1`; locked `VSync(2)` to authentic `30 Hz` guest cadence with `60 Hz` (`44.1 kHz`) audio (`Slus01115VSyncHelper`); latched Title `PRESS START -> Menu` transitions until button/click release; and passed `84/84` synthetic Release + Debug `/warnaserror` tests (`0` warnings). ([Notes](../../CHANGELOG.md#031---2026-11-19))
- [x] **`v0.3.0` (2026-11-18 — Public Beta):** Cut over to coded identity `MeadowValley-BackToEarth-SlateOne-04` on `reSlate v0.3.0`, `reEngine v0.3.0`, and `Foundation v0.5.0`; ingested upstream `MeadowValley-BackToEarth-SlateOne-04.decomp` (`v0.2.1`, `52` C modules, `4,334` entries) with explicit `0x8002C5B8` boot lift and `.text`-scoped overlay hashing (`TextScopedOverlayModuleAdapter`); resolved `Continue` memory card loop, `30 Hz` frame-pacing, `Esc` dual-binding, and analog clobber fixes with live `F1 -> Controls` options and non-destructive `.mcr`/`.rst`/`settings.json` migration; modernized Setup (`installer.manifest.json`, `LastInstallBaseDir`, `.ready` discovery, synchronous in-place uninstall, Debug-only automation returning `ExitCode = 2` in Release); passed `78/78` Release + Debug `/warnaserror` tests, 4-drive Sandbox E2E (`hostDiffCount = 0`), and isolated history scrub validation (`Archive\pre-scrub-v0.3.0.7z` + `scrub_git_history.ps1` staged for maintainer sign-off before public push). ([Notes](../../CHANGELOG.md#030---2026-11-18))
- [x] **`v0.2.0-hf.2` / `v0.2.0-hf.1` / `v0.2.0` (2026-11-15):** Removed `869` tracked generated C# files in favor of local `<dataDir>\cache\` AOT + collectible overlay loading, added `21`-action modern PC controls (`"PRESS START"` bridge, `cropGrid`/`quickActions`), defaulted to `4:3` framing, fixed offline suite discovery and `--jit-bringup` (`ExitCode = 5`), passed `72/72` synthetic unit tests (`0` warnings) + isolated temp verification, and scrubbed historical artifacts. ([Notes](../../CHANGELOG.md#020-hf2---2026-11-15))
- [x] **`v0.1.1` (2026-11-14):** Delivered `A_FILE` partition reader, Dual-Slot overlay tracker with `.bss` exclusion, `0x0E`/`Part 9`/`STR/*.XA` validators, `16`-action controls, thin launcher, signed Setup executable, `67/67` synthetic tests, and verified `1,200`-frame Title Screen boot. ([Notes](../../CHANGELOG.md#011---2026-11-14))
- [x] **`v0.1.0` (2026-11-14):** Established clean-room 4-folder layout, module manifest, SHA-256 disc gate, original vector/icon assets, documentation shelf, and research archive link. ([Notes](../../CHANGELOG.md#010---2026-11-14))

---

## 5. Icebox

- **Gameplay Alterations (Permanent Non-Goal):** Stamina, clock speed, rucksack limits, shipping prices, RNG, and unshipped co-op will never be modified in `SLUS-01115`.
- **Regional Retail Variants (`SLPS-02489` / `SLES-02997`) & Companion Edition (`SLPS-03059`):** Deferred past `v1.0.0`; `SLPS-03059` is an independent release outside this repository.
- **Copyrighted Media, BIOS & External Achievement Clients:** Zero retail game files, textures, audio, BIOS dumps, or third-party achievement integrations will ever be distributed.
- **Optional Separate Native Port:** Any future zero-emulation native port or clean-room engine rewrite must live in its own standalone repository completely separate from `reEngine`, `reSlate`, and this module.
