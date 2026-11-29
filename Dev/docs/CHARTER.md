# Project Charter: MeadowValley BackToEarth (SlateOne) 04 Recomp

**Status:** Active  
**Last Updated:** 2026-11-29  
**Primary Audience:** Players running their own legally owned North American `SLUS-01115` disc copy through clean-room native builds, plus contributors extending presentation, controls, and automated tests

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
2. **Zero-Copyright Clean-Room Discipline:** Tracked files and release archives distribute zero copyrighted game binaries, retail textures, audio, BIOS dumps, or pre-built generated C# assemblies. Players supply verified `SLUS-01115` media in `data\rom\`, and AOT code compiles locally inside `<dataDir>\cache\`.
3. **Hardware Cadence & Aspect Fidelity:** Guest VBlank timing and SPU audio remain locked at `60.0 Hz` (`44.1 kHz`) regardless of display refresh rate or Fast-Forward speed, compact `<= 320 px` interiors and `480i` screens clamp cleanly to `4:3`, and HUD/dialogue layers stay pinned inside the `4:3` safe zone.
4. **Zero-Daemon Containment:** Launcher and installer enforce `AllowAutoStart = false`, isolate test mutations behind `APP_ISOLATED_TEST=1` (`--data-dir`), and strip debug automation hooks from Release binaries (`ExitCode = 2`).

## 4. Hard Boundaries & Non-Goals

### Explicit Non-Goals
- **No Gameplay Rebalancing or Cheats:** Never alter stamina, fatigue, calendar speed, shop pricing, or RNG tables.
- **No Copyrighted Media or Pre-Built Game DLLs:** Never commit or distribute retail `SLUS_011.15`, `A_FILE.*`, `STR/*.XA`, `.TIM` assets, or generated `*.g.cs` / `*.Generated.dll` files.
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

- **Pre-1.0 Public Betas:** Releases in the `0.x` track ship as public betas until `v1.0.0` Desktop Gold human playthrough sign-off (`Year 3` evaluation and credits on `SLUS-01115`).
- **Amendments:** Conflicts with these boundaries must be flagged for maintainer review; update this charter alongside [ARCHITECTURE.md](ARCHITECTURE.md) and [OPERATIONS.md](OPERATIONS.md) whenever an approved milestone retires a rule.
