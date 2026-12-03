# Project Charter: MeadowValley BackToEarth (SlateOne) 04 Recomp

**Status:** Active  
**Last Updated:** 2026-12-03  
**Primary Audience:** Players running their own legally owned North American `SLUS-01115` disc copy through clean-room native builds, plus contributors extending presentation, controls, cross-platform console/FPGA targets, and automated tests

---

## 1. Core Identity & Mission

**MeadowValley BackToEarth (SlateOne) 04 Recomp** (`HMBackToNature-Recomp`) is a clean-room `.NET 8.0` static recompilation game module, slim launcher, and 4-pillar Windows pure Win32 installer targeting the North American `SLUS-01115` 32-bit console (`SlateOne`) release on [`reSlate`](https://github.com/StreamItAllGit/reSlate) and [`reEngine`](https://github.com/StreamItAllGit/reEngine).

It exists to run `SLUS-01115` natively on modern PCs using locally compiled AOT assemblies from user-supplied retail media while keeping simulation gameplay rules 100% faithful to retail hardware.

Success means pure simulation parity alongside modern desktop comfort—multi-backend rendering, smart widescreen framing, high-refresh camera and actor smoothing, clean-room HD texture pack support, and verified Slot 1+2 `.mcr` saves through `v1.0.0` Desktop Gold.

## 2. Who It Is For (and Not For)

- **Built For Players:** Owners of North American `SLUS-01115` retail media who want native execution with modern keyboard/mouse and controller bindings, `Vulkan`/`OpenGL`/`ParallelCpu` rendering, optional `<dataDir>\hdpacks\`, and durable `.mcr` diary saves.
- **Built For Clean-Room Contributors:** Maintainers and contributors improving viewport policies, sub-tick interpolation, cutscene skip safety, packaging hygiene, and synthetic regression coverage without retail assets.
- **Not Built For:** Users seeking bundled ROMs, disc images, extracted textures/audio, console BIOS files, gameplay balance mods, or background system daemons.

## 3. Non-Negotiable Principles

1. **Pure Simulation Integrity:** Stamina, clock speed, rucksack limits, shipping prices, RNG, and unshipped co-op stay strictly authentic to retail `SLUS-01115` across every release.
2. **Zero-Copyright Clean-Room & Homebrew-Only Discipline:** Tracked files and release archives distribute zero copyrighted game binaries, retail textures, audio, BIOS dumps, proprietary console SDKs/signing keys, or pre-built generated C# assemblies. We hold no commercial console licenses: every `v2.0.0` / `v4.0.0` console and FPGA target is written, built, and packaged exclusively with open-source homebrew tools (`devkitPro`, `ps2dev`/`OpenOrbis`, `KallistiOS`, `nxdk`/Dev-Mode open toolchains, open FPGA flows). Players supply verified `SLUS-01115` media in `data\rom\`, and AOT or homebrew packages compile locally on the player's PC (for PC-baked transfer) or on-device (on capable homebrew/Dev-Mode consoles such as `ps4`, `ps5`, `xboxone`, `xboxseries`, `switch`, `switch2`) inside gitignored user caches.
3. **Hardware Cadence & Aspect Fidelity:** Guest VBlank timing and SPU audio remain locked at `60.0 Hz` (`44.1 kHz`) regardless of display refresh rate or Fast-Forward speed, compact `<= 320 px` interiors and `480i` screens clamp cleanly to `4:3`, and HUD/dialogue layers stay pinned inside the `4:3` safe zone.
4. **Zero-Daemon Containment:** Launcher and installer enforce `AllowAutoStart = false`, isolate test mutations behind `APP_ISOLATED_TEST=1` (`--data-dir`), and strip debug automation hooks from Release binaries (`ExitCode = 2`).

## 4. Hard Boundaries & Non-Goals

### Explicit Non-Goals
- **No Gameplay Rebalancing or Cheats:** Never alter stamina, fatigue, calendar speed, shop pricing, or RNG tables.
- **No Copyrighted Media, Proprietary Console SDKs, or Pre-Built Game DLLs:** Never commit or distribute retail `SLUS_011.15`, `A_FILE.*`, `STR/*.XA`, `.TIM` assets, generated `*.g.cs` / `*.Generated.dll` files, or licensed vendor console devkits/signing keys.
- **No Unapproved Cloud Binary Mirrors:** Distribute official builds exclusively through versioned GitHub Releases and local release packages.
- **No Regional Variants or Standalone Ports Here:** Regional editions and any separate native engine rewrite remain outside this repository.

### Ecosystem Ownership Seams
- **`HMBackToNature-Recomp` owns:** `SLUS-01115` clean-room module manifest and AOT recipe, `A_FILE` partition reader, dual-slot overlay tracker, `Slus01115PureStaticReadiness` (`14/14` pure-static verification), `Slus01115TraceParityVerifier`, `SmartIsometricViewportPolicy`, `60–240+ Hz` camera/actor sub-tick smoothing, `Slus01115CutsceneSkipHook`, `HdTexturePackShield`, `360°` analog deadzone + `Slus01115HapticRumbleController`, Schema B controls, slim launcher, and pure Win32 Setup wizard.
- **`reSlate` & `reEngine` own:** Shared `R3000A` + `GTE` lifting, local AOT compilation, `OpenGL`/`Vulkan`/`ParallelCpu`/`Software` backends, `HostViewportGeometry`, `SubTickInterpolationSdk`, `HdTexturePackStore`, SPU/CD-ROM/BIOS HLE, and SDL3 host windowing.
- **`Foundation` owns:** Containment (`AppEnvironment`), installer runtime plumbing, sandbox testing seams, and diagnostics.

## 5. Engineering & Trade-Off Heuristics

1. **Correctness & Containment Before Convenience:** Protect user `.mcr`/`.rst` saves with non-destructive migration and enforce read-only guest RAM rollback (`0` sub-tick write violations) before chasing frame-rate gains.
2. **Reuse Shared SDKs Over Local Duplication:** Delegate aspect math, HD pack decoding, and sub-tick cycle budgets to `reSlate` and `Foundation` instead of reimplementing host infrastructure in module code.
3. **Small Single-Purpose Files & Zero-Warning Builds:** Keep module/test/script files concise and focused, keep launcher modules slim, and verify both `Release` and `Debug` builds under `/p:TreatWarningsAsErrors=true`.
4. **Plain-English Clarity:** Keep documentation, release notes, and issue templates concrete and free of internal workflow jargon.

## 6. Milestone & Amendment Policy

- **Pre-1.0 Public Betas (`0.x`):** Releases in the `0.x` track ship as public betas until `v1.0.0` Desktop Gold human playthrough sign-off (`Year 3` evaluation and credits on `SLUS-01115`).
- **Post-Gold Horizons (`v2.0.0 -> v4.0.0`):** `v2.0.0` targets Core Cross-Platform parity (`14` targets: Desktop/SBC, `Android`/`iOS` `W^X`, `browser-wasm`, `switch`, `ps4`, `ps5`, `xboxone`, `xboxseries`) plus first-party `recomp-achievements`; `v3.0.0` stays focused on the **Replayability & Creator Suite** (Rewind, Clip Buffer, Photo Mode, Speedrun Timer, `.reTas` TAS); and `v4.0.0` targets the **Full Cross-Platform Summit** (all `gamecube+` consoles, living-room/XR, `pc-baked` cross-compile transfer, `on-device-aot` on capable consoles, popularity-gated FPGAs, and Remix Engine parity).
- **Amendments:** Conflicts with these boundaries must be flagged for maintainer review; update this charter alongside [ARCHITECTURE.md](ARCHITECTURE.md) and [OPERATIONS.md](OPERATIONS.md) whenever an approved milestone retires a rule.

---

## Department Ownership & Delegation (Tier 3 Project Roster)

Inherits Tier 1 (`47_DEPARTMENTS_AND_OWNERSHIP.md`) and Studio Tier 2 (`Personal/_PersonalBible/P08_DEPARTMENTS_AND_OWNERSHIP.md`). Strictly 1 Accountable Lead per active department; unused departments carry an explicit `N/A` reason.

| ID | Department | 1 Accountable Lead | Delegated Sub-Duties & Helpers |
| :--- | :--- | :--- | :--- |
| `DEP-01` | Executive Vision & Governance (EXEC) | Stream | Portfolio ops rollup & compliance prep (Miles) |
| `DEP-02` | Project Management & Scheduling (PM) | Stream | Milestone pacing & state parity (Miles) |
| `DEP-03` | Research, R&D & Prior Art (RND) | Miles | Genre/product direction & greenlight calls (Stream) |
| `DEP-04` | Product & Game Design (DESIGN) | Stream | Living DESIGN*.md stewardship & systems math (Miles) |
| `DEP-05` | World, Narrative & Copy (NARRATIVE) | Stream | Copy drafting, _TellusBible lockstep & anti-slop review (Miles) |
| `DEP-06` | Visual Art & Brand (ART) | Stream | Asset pipelines, lossless renders & budgets (Miles) |
| `DEP-07` | Audio & AV Signal (AUDIO) | Miles | Creative audio & music taste sign-off (Stream) |
| `DEP-08` | UI/UX & Controls (UX) | Miles | Layout, feel & accessibility sign-off (Stream) |
| `DEP-09` | Systems & Software Architecture (ARCH) | Miles | Architectural scope & boundary review (Stream) |
| `DEP-10` | Core Engineering & Builds (ENG) | Miles | Zero-warning 250/400/600 SLOC builds; milestone sign-off (Stream) |
| `DEP-11` | Data, Schemas & Persistence (DATA) | Miles | Schema collision /grill-me decisions (Stream) |
| `DEP-12` | Performance & Optimization (PERF) | Miles | Target hardware & performance budget sign-off (Stream) |
| `DEP-13` | Quality Assurance & Testing (QA) | Miles | Stage 2 Sandbox E2E & 2-tier logs; v1.0.0 playtest sign-off (Stream) |
| `DEP-14` | Security, Clean-Room & Bible Gates (SEC_GOV) | Miles | Public visibility flips & exception sign-off (Stream) |
| `DEP-15` | Release Engineering & Packaging (REL) | Miles | Release push approval on gated/public repos (Stream) |
| `DEP-16` | Documentation & Knowledge (DOCS) | Miles | Root Quartet, Manual Shelf & manual Notion syncs (Stream) |
| `DEP-17` | Website & Storefronts (WEB_STORE) | Miles | Storefront pricing & reveal approval (Stream) |
| `DEP-18` | Marketing, Positioning & PR (MKT) | Miles | Trailers, positioning & Reveal Gate sign-off (Stream) |
| `DEP-19` | Socials, Community & Merch (SOC_COMM) | Miles | Explicit publish/blast & merch SKU approval (Stream) |
| `DEP-20` | Pre-Launch Analysis & Readiness (PRE_LAUNCH) | Miles | Final launch Go/No-Go decision (Stream) |
| `DEP-21` | Post-Launch Analysis & Live Support (POST_LAUNCH) | Miles | Minor/major roadmap prioritization (Stream) |
| `DEP-22` | Legal, Finance & Business Ops (BIZ_LEGAL) | Miles | Bank/payout execution, filings & legal signatures (Stream) |
