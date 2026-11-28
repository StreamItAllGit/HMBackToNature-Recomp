# MeadowValley BackToEarth (SlateOne) 04 Recomp — Strategic Roadmap

Current baseline: **v0.3.4 (Public Beta)** | Active target: **v0.4.0** | North Star: **v1.0.0 Confirmed Gold -> v2.0.0 Summit** | See [CHANGELOG.md](CHANGELOG.md) for detailed release notes.

```mermaid
flowchart LR
    V032["v0.1.0 - v0.3.4 (Shipped)\nLocal AOT, Cutscene/QuickSave & Diary Save Fixes, 30/>60 FPS & Input"] --> V040["v0.4.0 (Active)\nVulkan/ParallelCpu, Smart Wide, 60-240+ Hz, QoL & hdpacks"]
    V040 --> V050["v0.5.0 (Enhanced RC)\n100% Pure Static, Trace Parity, Rumble, Slot 1/2 Saves & 10-Fixture Suite"]
    V050 --> V100["v1.0.0 (Confirmed Gold)\nFull Playthrough Sign-Off (SLUS-01115)"]
    V100 --> V200["v2.0.0 (Summit)\n10-Platform Save Portability & First-Party Achievements"]
```

---

## 1. North Star Goal

Deliver a **100% Pure Simulation + Presentation Modernization** clean-room `SlateOne` (`MIPS32 R3000A` + `GTE`) static recompilation of North American `SLUS-01115` as a lockstep proving ground (alongside `CrownDepths-ForsakenIsle-SlateOne-02-Recomp`) on `reSlate` and `reEngine`:
- **`v1.0.0` (Confirmed Gold — `win-x64`):** 100% pure static overlay execution (`0` JIT or interpreter fallbacks), upstream multi-scene trace parity, `10/10` seasonal/overlay fixtures verified across `opengl`, `vulkan`, and `parallelCpu`, Smart Isometric `16:9`/`21:9` framing with `4:3` HUD anchoring, `60–240+ Hz` interpolation without mutating simulation math, analog gamepad rumble, isolated dual-slot `BASLUS-01115` `.mcr` memory cards, optional `<dataDir>\hdpacks\`, and mandatory human playthrough sign-off through Year-3 evaluation and credits.
- **`v2.0.0` (Cross-Platform Summit):** Portable `.mcr` and quick-save states alongside first-party clean-room achievements (`recomp-achievements`) across `10` target platforms, with zero bundled copyrighted media and zero external third-party achievement clients.

---

## 2. Active In-Dev Milestone (`v0.4.0` — Shared Host GPU, Smart Isometric `16:9`/`21:9`, `60–240+ Hz`, Fast-Forward / Cutscene Skip & `hdpacks\`)

**Cornerstone Theme:** Adopt `reSlate v0.3.1` (`reEngine.Host` shared render/audio/enhancement stack) once released, unlocking multi-backend GPU presentation, widened outdoor isometric framing, high-refresh visual smoothing, Fast-Forward, Cutscene Skip, and optional clean-room HD texture overrides while keeping simulation timing and game rules 100% authentic:

- [ ] **Shared `Vulkan` & `ParallelCpu` Render Backends:** Enable `"vulkan"` (`ExitCode = 6` when unavailable via `--require-backend`) and deterministic `"parallelCpu"` (`1x` framebuffer SHA-256 bit-exact to `"software"`), verifying visual parity across `opengl`, `vulkan`, and `parallelCpu`.
- [ ] **Smart Isometric `16:9` / `21:9` Framing & `4:3` HUD Lock:** Register widescreen viewport configuration keys (`aspectRatioMode`, `indoorWidthClampPx`, `isHudPinned4By3`), widen outdoor isometric camera bounds cleanly to `16:9` and `21:9`, edge-clamp compact `<= 320 px` indoor rooms with zero void bleed, and lock HUD, dialogue boxes, and character portraits inside the `4:3` safe zone.
- [ ] **`60–240+ Hz` Visual Smoothing & `60 Hz` Audio Lock:** Enable camera, farmer, NPC, and animal interpolation up to `240+ Hz` while suppressing smoothing on `480i` menu screens (`shouldSuppress480iSmoothing`), preserving the `60 Hz` SPU lock and `0x180..0x1AA` XA fade attenuation, and guaranteeing zero guest RAM mutations during sub-tick passes.
- [ ] **Fast-Forward & Cutscene Skip:** Integrate audio-safe Fast-Forward pacing multiplier and clean-room Cutscene Skip hooks (`reEngine.Host` / `reSlate v0.3.1`) with custom keyboard and controller bindings.
- [ ] **Clean-Room `<dataDir>\hdpacks\` Texture Pack Hook:** Register HD pack configuration keys (`isHdTexturePackEnabled`, `clutSha256Hex`, `rectSha256Hex`, `texPage`) and integrate user-supplied `<dataDir>\hdpacks\` overrides while shielding dynamic `p11_animl` (`x >= 0x140`) sprite writes.

> [!NOTE]
> `v0.3.3` Public Beta builds incorporate `reSlate v0.3.0-hf.3`, opening-cutscene `CdlGetlocP` minute-rollover stability, non-black `F5`/`F9` QuickSave/QuickLoad GL VRAM readback + `Pc` alignment, `.text`-scoped overlay AOT recovery, and full Stage 2 Sandbox + Live Gameplay E2E verification; flipping public repository visibility and publishing `--prerelease` assets await explicit maintainer sign-off. Major and minor version bumps (`0.3.3 -> 0.4.0 -> ... -> 1.0.0`) require explicit maintainer approval.

---

## 3. Upcoming Milestones (`v0.5.0` -> `v2.0.0`)

### `v0.5.0` — 100% Pure Static Execution (`Enhanced RC`), Trace Parity, Rumble & Isolated `.mcr` Saves
- **Cornerstone Theme:** Reach 100% pure static overlay execution and full-campaign Enhanced Release Candidate readiness on `reSlate v0.4.0` + `reEngine v0.4.0`.
- **Deliverables:** Register analog/rumble and memory-card configuration keys before coding; eliminate every remaining runtime JIT/threaded-IR/interpreter dispatch across `SLUS_011.15` and all `13` overlays (`isPureStaticReady = true`, deprecating legacy promotion flags); cross-check multi-scene execution traces against upstream `MeadowValley-BackToEarth-SlateOne-04-Decomp` `v0.3.0`; add `360°` analog stick deadzone (`0x5C..0xA4`) and haptic rumble (`0x42–0x4D`, zero guest RAM writes); wire `--save-dir` + `uStation --open --wait` bounded teardown + isolated Slot 1 (`bu00:`) / Slot 2 (`bu10:`) `BASLUS-01115` `.mcr` verification; certify `4` core oracle scenes + Year-3 evaluation/credits; and clear the automated `10`-fixture tri-backend certification suite + 4-drive Sandbox E2E.
- **Verification Gate:** Zero runtime fallback dispatches under `staticAotOnly`, zero trace divergence against upstream reference captures, `10/10` fixtures passing across `opengl`, `vulkan`, and `parallelCpu`, and zero host leakage.

### `v1.0.0` — Confirmed Gold (`win-x64`)
- **Cornerstone Theme:** Final human-verified Gold certification on `reSlate v1.0.0` + `reEngine v1.0.0`.
- **Deliverables:** All automated checks from `v0.5.0` plus an explicit full-playthrough sign-off (`Spring Year 1` through `Year 3` evaluation, credits roll, and `Party Picture` save flag on North American `SLUS-01115`), shipped as a GA 7-file distribution.

### `v2.0.0` — 10-Platform Summit & First-Party Achievements (`recomp-achievements`)
- **Cornerstone Theme:** Portable multi-OS rollout and clean-room achievement tracking on `reEngine v2.0.0` + `reSlate v2.0.0`.
- **Deliverables:** Scale portable `.mcr` and `"RST1"`+`"RSTX"` save states across `10` desktop, handheld, mobile, web, and console targets; register and ship a clean-room `recomp-achievements` manifest evaluated strictly at committed simulation tick-ends (`InSubTickRender == false`) feeding `reEngine` toasts and `uStation`'s local vault (`0` external third-party achievement clients).

---

## 4. Completed Milestones

- [x] **`v0.3.3` (2026-11-19 — Opening Cutscene XA Rollover, QuickSave/QuickLoad VRAM & `Pc` Sync, and `.text`-Scoped AOT Recovery):** Bundled `reSlate v0.3.0-hf.3` fixing `CdlGetlocP` (`0x11`) vs `CdlGetlocL` (`0x10`) minute-rollover subchannel layout, owner-thread OpenGL `_vramFbo` readback + `PsxGpu.SyncBackendToVramMirror()` before QuickSave capture and live backend hot-swaps (non-black VRAM restore), `Call()`/`ResumeMidStack()`/`Slus01115VSyncHelper` `Pc` alignment, `TextScopedOverlayModuleAdapter` (`ITextScopedOverlayRecompModule`) + `MipsLifter` loop/call `MidEntries` preventing post-QuickLoad `483 KB` SHA thrash (`644 ms -> <20 ms`), `104/104` Release + Debug `/warnaserror` tests (`0` warnings), Stage 2 4-drive Sandbox E2E, and extended Live OpenGL Gameplay E2E (incl. `F5` QuickSave -> `F9` QuickLoad VRAM & AOT recovery). ([Notes](CHANGELOG.md#033---2026-11-19))
- [x] **`v0.3.2` (2026-11-19 — All-Tier Controller Rebinding, Menu/Gameplay Isolation, Accurate `30`/`>60`/`Max` Presentation & VBlank Crash Fix):** Bundled `reSlate v0.3.0-hf.2` with `< 64`-cycle VBlank clamp protection, `Original` `30 FPS` decimation & inter-VBlank `120–240+/Max` OpenGL presentation at locked `60 Hz` SPU audio, async `libmcrd` + `ToT[10]` snapshot parity, all-tier controller rebinding (`Global 1:1`, `Game 1:1`, `Modern PC`, `LT`/`RT` triggers, `0` clearability), clean Menu D-Pad + Left Stick navigation, isolated `KbmMoveMask`/`ControllerDpadClaimedByNonMoveMask` Free-Roam routing, verified gameplay context predicates (`0x8006C904`, `0x8006C844 & 0x18000000`, `0x02..0x14` overlays), `100/100` Release + Debug `/warnaserror` unit tests (`0` warnings), Stage 2 4-drive Sandbox E2E (`12/12`), and Live OpenGL Gameplay E2E (`Tests A–F`, `15/15` inspected screenshots, `4,267` CPU frames, `0` crashes/fallbacks). ([Notes](CHANGELOG.md#032---2026-11-19))
- [x] **`v0.3.1` (2026-11-19 — Production Recovery, Hotfix SemVer & Authentic `30 Hz` Cadence / Title Edge Fix):** Added suite-first Setup path resolution (`InstallerPathResolver`), interactive Wizard folder auto-sorting with two-way `--reengine-dir` sync (`InstallerWizardAutoSort`), misnested `v0.3.0` self-healing & `--confirm-legacy-cleanup`, `LastInstallBaseDir` self-repair, and hardened `.ready`/empty-dir uninstall retries; added `-hf.<n> > stable` SemVer precedence (`LauncherSemVerHelper`) resolving `reSlate v0.3.0-hf.1`; locked `VSync(2)` to authentic `30 Hz` guest cadence with `60 Hz` (`44.1 kHz`) audio (`Slus01115VSyncHelper`); latched Title `PRESS START -> Menu` transitions until button/click release; and passed `84/84` synthetic Release + Debug `/warnaserror` tests (`0` warnings). ([Notes](CHANGELOG.md#031---2026-11-19))
- [x] **`v0.3.0` (2026-11-18 — Public Beta):** Cut over to coded identity `MeadowValley-BackToEarth-SlateOne-04` on `reSlate v0.3.0`, `reEngine v0.3.0`, and `Foundation v0.5.0`; ingested upstream `MeadowValley-BackToEarth-SlateOne-04.decomp` (`v0.2.1`, `52` C modules, `4,334` entries) with explicit `0x8002C5B8` boot lift and `.text`-scoped overlay hashing (`TextScopedOverlayModuleAdapter`); resolved `Continue` memory card loop, `30 Hz` frame-pacing, `Esc` dual-binding, and analog clobber fixes with live `F1 -> Controls` options and non-destructive `.mcr`/`.rst`/`settings.json` migration; modernized Setup (`installer.manifest.json`, `LastInstallBaseDir`, `.ready` discovery, synchronous in-place uninstall, Debug-only automation returning `ExitCode = 2` in Release); passed `78/78` Release + Debug `/warnaserror` tests, 4-drive Sandbox E2E (`hostDiffCount = 0`), and isolated history scrub validation (`Archive\pre-scrub-v0.3.0.7z` + `scrub_git_history.ps1` staged for maintainer sign-off before public push). ([Notes](CHANGELOG.md#030---2026-11-18))
- [x] **`v0.2.0-hf.2` / `v0.2.0-hf.1` / `v0.2.0` (2026-11-15):** Removed `869` tracked generated C# files in favor of local `<dataDir>\cache\` AOT + collectible overlay loading, added `21`-action modern PC controls (`"PRESS START"` bridge, `cropGrid`/`quickActions`), defaulted to `4:3` framing, fixed offline suite discovery and `--jit-bringup` (`ExitCode = 5`), passed `72/72` synthetic unit tests (`0` warnings) + isolated temp verification, and scrubbed historical artifacts. ([Notes](CHANGELOG.md#020-hf2---2026-11-15))
- [x] **`v0.1.1` (2026-11-14):** Delivered `A_FILE` partition reader, Dual-Slot overlay tracker with `.bss` exclusion, `0x0E`/`Part 9`/`STR/*.XA` validators, `16`-action controls, thin launcher, signed Setup executable, `67/67` synthetic tests, and verified `1,200`-frame Title Screen boot. ([Notes](CHANGELOG.md#011---2026-11-14))
- [x] **`v0.1.0` (2026-11-14):** Established clean-room 4-folder layout, module manifest, SHA-256 disc gate, original vector/icon assets, documentation shelf, and research archive link. ([Notes](CHANGELOG.md#010---2026-11-14))

---

## 5. Icebox

- **Gameplay Alterations (Permanent Non-Goal):** Stamina, clock speed, rucksack limits, shipping prices, RNG, and unshipped co-op will never be modified in `SLUS-01115`.
- **Regional Retail Variants (`SLPS-02489` / `SLES-02997`) & Companion Edition (`SLPS-03059`):** Deferred past `v1.0.0`; `SLPS-03059` is an independent release outside this repository.
- **Copyrighted Media, BIOS & External Achievement Clients:** Zero retail game files, textures, audio, BIOS dumps, or third-party achievement integrations will ever be distributed.
- **Optional Separate Native Port:** Any future zero-emulation native port or clean-room engine rewrite must live in its own standalone repository completely separate from `reEngine`, `reSlate`, and this module.
