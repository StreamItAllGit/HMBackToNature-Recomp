# MeadowValley BackToEarth (SlateOne) 04 Recomp — Strategic Roadmap

Current baseline: **v0.2.0-hf.2** | Active target: **v0.3.0 (Public Beta)** | North Star: **v1.0.0 Confirmed Gold -> v2.0.0 Summit** | See [CHANGELOG.md](CHANGELOG.md) for detailed release notes.

```mermaid
flowchart LR
    V010["v0.1.0 - v0.2.0-hf.2 (Shipped)\nScaffold, Title Boot, Local AOT & Schema B"] --> V030["v0.3.0 (Next - Public Beta)\nreSlate v0.3.0, .decomp AOT Opt, Playtest Fixes & 7-File Installer"]
    V030 --> V040["v0.4.0\nVulkan/ParallelCpu, Smart Wide 16:9/21:9, 60-240+ Hz & hdpacks"]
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

## 2. Active In-Dev Milestone (`v0.3.0` — Public Beta Cutover, AOT Optimization & Installer Excellence)

**Cornerstone Theme:** Prepare and ship the first **Public Beta (`v0.3.0`, `--prerelease`)** aligned 1:1 onto `reSlate v0.3.0`, `reEngine v0.3.0`, and `Foundation v0.5.0`, consuming the `52`-module clean-source `MeadowValley-BackToEarth-SlateOne-04.decomp` bundle (`v0.2.1`), eliminating live playtest blockers, hardening installer quality, and scrubbing history for public distribution:

- [ ] **Coded Public Identity & SDK Upgrade:** Cut over `module.recomp.json`, `app.manifest.json`, `decomp.manifest.json`, Setup/Portable binaries, and package outputs to `MeadowValley-BackToEarth-SlateOne-04` (`engineId: "reSlate"`, `0.3.x`, keeping local workspace paths stable to avoid Git churn), refresh SDK dependencies (`Foundation v0.5.0`, `reEngine v0.3.0`, `reSlate v0.3.0`), and migrate launcher/installer probes cleanly to `reSlate.exe`/`reSlate.Player.exe` with `.ready` marker validation.
- [ ] **`.decomp` Recipe Ingestion & AOT Optimization:** Consume `MeadowValley-BackToEarth-SlateOne-04.decomp` (`52` modules, `68` entries) directly in the recipe generator; lift `0x8002C5B8` to eliminate live boot interpreter fallbacks; wrap companion overlays in a `.text`-only hashing adapter so mutable globals in `Part 11` and `Part 27` never cause full-partition SHA-256 thrashing out of compiled AOT; normalize cache keys on verified disc content; and file an upstream `reSlate` proposal for O(1) container-offset and per-executable overlay seed hints.
- [ ] **Memory Card, Cadence & Menu Input Fixes:** Preserve upgrading players' saves via non-destructive alias migration from legacy `memcard_{hmbacktonature-recomp,SLUS-01115}_slot*.mcr` and quick-saves into canonical `data\memcards\`; switch settings cleanly to `data\config\settings.json`; declare `ControlOptions` (`controllerDpadMode`, `isometricMoveMode`) for `F1 -> Controls`; stop per-frame analog axis clamping and `Esc` menu dual-binding in native action hooks; verify live Continue memory-card loading, single-press New Game menu selection, and file/verify `Original` `TargetFps=30` + `60 Hz` audio cadence.
- [ ] **Installer Excellence, `Portable.zip` & 4-Drive Sandbox Verification:** Adopt declarative `installer.manifest.json` and `LastInstallBaseDir` install-history memory; eliminate `Builds\v<Ver>\AGENTS.md` and redundant outer folders; ship the canonical 7-file release layout including standalone `MeadowValley-BackToEarth-SlateOne-04-v0.3.0-win-x64-Portable.zip` with NTFS hardlinks; enforce zero UI-automation or WinForms contamination in `Release` binaries (`ExitCode = 2` on `--automation-port`); and pass dual `Release`/`Debug` synthetic tests plus 4-drive isolated Sandbox E2E verification (`0` host mutations).
- [ ] **Pre-Public History Scrub & Maintainer Review Gate (`requireHumanReviewBeforePush: true`):** Add root `SECURITY.md` and `CONTRIBUTING.md`, scrub remaining commercial trademarks (outside `## License & Legal`), historical generated C# commits (`git-filter-repo` after `Archive\pre-scrub-v0.3.0.7z`), and workstation artifacts; obtain explicit human approval before flipping public repository visibility and publishing `--prerelease` Beta across GitHub, Google Drive, Discord, and Notion.

> [!NOTE]
> Major and minor version bumps (`0.2.0-hf.2 -> 0.3.0 -> 0.4.0 -> ... -> 1.0.0`) always require explicit maintainer approval. `Vulkan`, `ParallelCpu`, smart isometric widescreen, `60–240+ Hz` smoothing, and `<dataDir>\hdpacks\` intentionally wait for `v0.4.0` until upstream `reSlate v0.3.1` + shared `reEngine.Host` GPU consolidation ships.

---

## 3. Upcoming Milestones (`v0.4.0` -> `v2.0.0`)

### `v0.4.0` — Shared Host GPU (`Vulkan` / `ParallelCpu`), Smart Isometric `16:9`/`21:9`, `60–240+ Hz` & `hdpacks\`
- **Cornerstone Theme:** Adopt `reSlate v0.3.1` (`reEngine.Host` shared render/audio/enhancement stack) once released.
- **Deliverables:** Register configuration keys for HD texture packs and isometric viewport bounds before coding; enable `"vulkan"` (`ExitCode = 6` when unavailable) and deterministic `"parallelCpu"` (`1x` SHA-256 bit-exact to `"software"`); widen outdoor isometric framing cleanly to `16:9` / `21:9` while edge-clamping compact `<= 320 px` indoor rooms and pinning HUD/dialogue/portraits inside the `4:3` safe-zone; enable `60–240+ Hz` camera/farmer/NPC/animal interpolation (`480i` menu smoothing suppression, `60 Hz` audio lock + `0x180..0x1AA` XA fade attenuation, zero guest RAM writes); and integrate `<dataDir>\hdpacks\` while shielding `p11_animl` (`x >= 0x140`) dynamic sprites.
- **Verification Gate:** Bit-exact `1x` `parallelCpu` vs. `software` checksums, zero indoor void bleed or VRAM guard alerts, zero sub-tick RAM writes at `120 Hz` / `240 Hz`, and visual parity across `opengl`, `vulkan`, and `parallelCpu`.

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

- [x] **`v0.2.0-hf.2` / `v0.2.0-hf.1` / `v0.2.0` (2026-11-15):** Removed `869` tracked generated C# files in favor of local `<dataDir>\cache\` AOT + collectible overlay loading, added `21`-action modern PC controls (`"PRESS START"` bridge, `cropGrid`/`quickActions`), defaulted to `4:3` framing, fixed offline suite discovery and `--jit-bringup` (`ExitCode = 5`), passed `72/72` synthetic unit tests (`0` warnings) + isolated temp verification, and scrubbed historical artifacts. ([Notes](CHANGELOG.md#020-hf2---2026-11-15))
- [x] **`v0.1.1` (2026-11-14):** Delivered `A_FILE` partition reader, Dual-Slot overlay tracker with `.bss` exclusion, `0x0E`/`Part 9`/`STR/*.XA` validators, `16`-action controls, thin launcher, signed Setup executable, `67/67` synthetic tests, and verified `1,200`-frame Title Screen boot. ([Notes](CHANGELOG.md#011---2026-11-14))
- [x] **`v0.1.0` (2026-11-14):** Established clean-room 4-folder layout, module manifest, SHA-256 disc gate, original vector/icon assets, documentation shelf, and research archive link. ([Notes](CHANGELOG.md#010---2026-11-14))

---

## 5. Icebox

- **Gameplay Alterations (Permanent Non-Goal):** Stamina, clock speed, rucksack limits, shipping prices, RNG, and unshipped co-op will never be modified in `SLUS-01115`.
- **Regional Retail Variants (`SLPS-02489` / `SLES-02997`) & Companion Edition (`SLPS-03059`):** Deferred past `v1.0.0`; `SLPS-03059` is an independent release outside this repository.
- **Copyrighted Media, BIOS & External Achievement Clients:** Zero retail game files, textures, audio, BIOS dumps, or third-party achievement integrations will ever be distributed.
- **Optional Separate Native Port:** Any future zero-emulation native port or clean-room engine rewrite must live in its own standalone repository completely separate from `reEngine`, `reSlate`, and this module.
