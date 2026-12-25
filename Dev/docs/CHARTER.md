# Project Charter: MeadowValley BackToEarth (SlateOne) 04 Recomp

**Status:** Active  
**Last Updated:** 2026-12-08  
**Primary Audience:** Players running their own legally owned North American `SLUS-01115` disc copy through clean-room native builds, plus contributors extending presentation, controls, cross-platform console/FPGA targets, and automated tests

---

## 1. Core Identity & Mission

**MeadowValley BackToEarth (SlateOne) 04 Recomp** (`HMBackToNature-Recomp`) is a clean-room `.NET 8.0` static recompilation game module, slim launcher, and 4-pillar Windows pure Win32 installer targeting the North American `SLUS-01115` 32-bit console (`SlateOne`) release atop the consolidated [`reEngine`](https://github.com/StreamItAllGit/reEngine) monorepo (`Dev/targets/reSlate` target lifter + `reEngine.Host`), governed under the shared Recomps Collection Hub Charter and Living Design Suite ([DESIGN.md](DESIGN.md)).

It exists to run `SLUS-01115` natively on modern PCs using locally compiled AOT assemblies from user-supplied retail media while keeping default simulation gameplay rules 100% faithful to retail hardware.

Success means pure default simulation parity (`Authentic 1.0x`) alongside modern desktop comfort—multi-backend rendering, smart widescreen framing, high-refresh camera and actor smoothing, clean-room HD texture/subtitle recipes, honest Run Integrity tagging (`P-50`), and verified Slot 1+2 `.mcr` saves through `v1.0.0` Desktop Gold (as **SlateOne Primary Focus**), then advancing across the unified `v2.0.0`–`v5.0.0` suite horizon.

## 2. Who It Is For (and Not For)

- **Built For Players:** Owners of North American `SLUS-01115` retail media who want native execution with modern keyboard/mouse and controller bindings, `Vulkan`/`OpenGL`/`DirectX 12`/`ParallelCpu` rendering, optional `<dataDir>\hdpacks\`, and durable `.mcr` diary saves.
- **Built For Clean-Room Contributors:** Maintainers and contributors improving viewport policies, sub-tick interpolation, cutscene skip safety, packaging hygiene, and synthetic regression coverage without retail assets.
- **Not Built For:** Users seeking bundled ROMs, disc images, extracted textures/audio, console BIOS files, unsolicited default gameplay balance changes, or background system daemons.

## 3. Non-Negotiable Principles

1. **Authentic `1.0x` Simulation First, Opt-In Craft Layered Cleanly:** Stamina, clock speed, rucksack limits, shipping prices, RNG, and retail rules stay strictly untouched by default across every release. Strictly opt-in Difficulty & Assist presets (`P-51`, `v3.0.0`), Challenge Modes (`v3.0.0`), and player-installed `.reMod` / Farm Randomizer packs (`v4.0.0`) layer cleanly on top with honest sticky Run Integrity tags (`Authentic`, `Enhanced`, `Modded` via `P-50`).
2. **Zero-Copyright Clean-Room & Homebrew-Only Discipline:** Tracked files and release archives distribute zero copyrighted game binaries, retail textures, audio, BIOS dumps, proprietary console SDKs/signing keys, or pre-built generated C# assemblies. We hold no commercial console licenses: every `v2.0.0` / `v4.0.0` console and FPGA target is written, built, and packaged exclusively with open-source homebrew tools (`devkitPro`, `ps2dev`/`OpenOrbis`, `KallistiOS`, `nxdk`/Dev-Mode open toolchains, open FPGA flows). Players supply verified `SLUS-01115` media in `data\rom\`, and AOT or homebrew packages compile locally on the player's PC (for PC-baked transfer) or on-device (on capable homebrew/Dev-Mode consoles such as `ps4`, `ps5`, `xboxone`, `xboxseries`, `switch`, `switch2`) inside gitignored user caches.
3. **Hardware Cadence & Aspect Fidelity:** Guest VBlank timing and SPU audio remain locked at `60.0 Hz` (`44.1 kHz`) regardless of display refresh rate or Fast-Forward speed, compact `<= 320 px` interiors and `480i` screens clamp cleanly to `4:3`, and HUD/dialogue layers stay pinned inside the `4:3` safe zone.
4. **Zero-Daemon Containment:** Launcher and installer enforce `AllowAutoStart = false`, isolate test mutations behind `APP_ISOLATED_TEST=1` (`--data-dir`), and strip debug automation hooks from Release binaries (`ExitCode = 2`).

## 4. Hard Boundaries & Non-Goals

### Explicit Non-Goals
- **No Unsolicited Default Gameplay Rebalancing:** Default `Authentic 1.0x` gameplay never alters stamina, fatigue, calendar speed, shop pricing, or RNG tables; any optional adjustments live strictly behind opt-in `P-51` Difficulty/Assist (`v3.0.0`), Challenge Modes (`v3.0.0`), or player-installed `.reMod` packs (`v4.0.0`) tagged honestly under `P-50`.
- **No Copyrighted Media, Proprietary Console SDKs, or Pre-Built Game DLLs:** Never commit or distribute retail `SLUS_011.15`, `A_FILE.*`, `STR/*.XA`, `.TIM` assets, generated `*.g.cs` / `*.Generated.dll` files, or licensed vendor console devkits/signing keys.
- **No Unapproved Cloud Binary Mirrors:** Distribute official builds exclusively through versioned GitHub Releases and local release packages.
- **No Regional Variants or Standalone Ports Here:** Regional editions and any separate native engine rewrite (`PORT`/`REIMPL`) remain outside this repository.

### Ecosystem Ownership Seams
- **`HMBackToNature-Recomp` owns:** `SLUS-01115` clean-room module manifest and AOT recipe, `A_FILE` partition reader, dual-slot overlay tracker, `Slus01115PureStaticReadiness` (`14/14` pure-static verification), `Slus01115TraceParityVerifier`, `SmartIsometricViewportPolicy`, `60–240+ Hz` camera/actor sub-tick smoothing, `Slus01115CutsceneSkipHook`, `HdTexturePackShield`, `360°` analog deadzone + `Slus01115HapticRumbleController`, Schema B controls, clean-room Almanac manual, Crop/Villager tracker, `assets.catalog.json`/`hd_recipe.json`, slim launcher, and pure Win32 Setup wizard.
- **Consolidated `reEngine` Monorepo (`reEngine.Host` + `Dev/targets/reSlate`) owns:** Shared `R3000A` + `GTE` lifting, local AOT compilation, `OpenGL`/`Vulkan`/`DirectX 12`/`ParallelCpu`/`Software` backends, `HostViewportGeometry`, `SubTickInterpolationSdk`, `HdTexturePackStore`, SPU/CD-ROM/Zero-BIOS HLE, 10-rail overlay, 4-Way Experience Picker (`P-50`), Save Vault plumbing, and SDL3 host windowing (consumed here via pinned immutable DLLs).
- **`Foundation` owns:** Containment (`AppEnvironment`), installer runtime plumbing, sandbox testing seams, and diagnostics.

## 5. Engineering & Trade-Off Heuristics

1. **Correctness & Containment Before Convenience:** Protect user `.mcr`/`.rst` saves with non-destructive migration and enforce read-only guest RAM rollback (`0` sub-tick write violations) before chasing frame-rate gains.
2. **Reuse Shared SDKs Over Local Duplication:** Delegate aspect math, HD pack decoding, vaults, and sub-tick cycle budgets to `reEngine` (`reSlate` target) and `Foundation` instead of reimplementing host infrastructure in module code.
3. **Small Single-Purpose Files & Zero-Warning Builds:** Keep module/test/script files concise and focused, keep launcher modules slim, and verify both `Release` and `Debug` builds under `/p:TreatWarningsAsErrors=true`.
4. **Plain-English Clarity:** Keep documentation, release notes, and issue templates concrete and free of internal workflow jargon.

## 6. Milestone & Amendment Policy

- **Per-Console Focus Role (`v1.0.0` Wave):** Designated **SlateOne Primary Focus** through `v1.0.0` Confirmed Gold. Upon `v1.0.0` GA, SlateOne Primary Focus rotates to `CrownDepths ForsakenIsle (SlateOne) 02` (`KingsFieldRecomp`) until it also clears `v1.0.0` before SlateOne advances to `v2.0.0`.
- **Pre-1.0 Public Betas (`0.x`):** Releases in the `0.x` track ship as public pre-releases until `v1.0.0` Desktop Gold human playthrough sign-off (`Year 3` evaluation and credits on `SLUS-01115`, covering `P-01`–`P-35` + `P-50`).
- **Unified 5-Major Post-Gold Horizons (`v2.0.0 → v5.0.0`, 1:1 with `reEngine`):**
  - **`v2.0.0`:** Core Cross-Platform parity (`14` targets), SDL3 Game Hub, Quick-Resume, First-Party `recomp-achievements`, Run Card PNG, and opt-in Discord Rich Presence (`P-36`–`P-39`).
  - **`v3.0.0`:** Replayability & Creator Suite (Rewind, Replay Clip Buffer, Photo Mode / Free-Cam, Host Frame Gen, Cheats, Speedrun Timer, Challenge Modes, `.reTas` TAS, and opt-in `P-51` Difficulty & Assist Adjustment) (`P-40`–`P-44` + `P-51`).
  - **`v4.0.0`:** Remix Engine & Extended Hardware Summit (Soft-Patching, `.reMod` SDK, Farm Randomizer, `gamecube+` Extended Homebrew Consoles `16–512 MB` via PC-baked HAL + `on-device-aot` on capable consoles, Living-Room/XR, and Gated FPGAs) (`P-45`–`P-47` + `P-49`).
  - **`v5.0.0`:** Connected Summit (LAN & Online Rollback Netplay, Native Co-op / Multiworld Hooks, and Synchronized Replay Theatre) (`P-48`).
- **Amendments:** Conflicts with these boundaries or the Recomps Collection Hub Charter must be flagged for maintainer review; update this charter alongside [ARCHITECTURE.md](ARCHITECTURE.md) and [OPERATIONS.md](OPERATIONS.md) whenever an approved milestone retires a rule.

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
