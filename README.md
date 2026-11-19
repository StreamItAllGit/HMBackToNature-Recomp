<div align="center">

<img src="Dev/assets/HMBackToNature-Recomp.png" alt="MeadowValley BackToEarth (SlateOne) 04 Recomp Logo" width="96" />

# MeadowValley BackToEarth (SlateOne) 04 Recomp

Clean-room static `SlateOne` (`MIPS32 R3000A` + `GTE`) recompilation module for North American retail release `SLUS-01115`, built on `reSlate` and `reEngine`.

![Version](https://img.shields.io/badge/version-0.2.0--hf.2-blue?style=flat) ![Next](https://img.shields.io/badge/next-v0.3.0--beta-teal?style=flat) ![License](https://img.shields.io/badge/license-MIT-green?style=flat) ![Runtime](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat) ![Platform](https://img.shields.io/badge/platform-Windows-lightgrey?style=flat)

**Active Milestone (v0.3.0 -> v1.0.0):** `▓▓▓▓░░░░░░` **40% toward v1.0.0** — Shipped `v0.2.0-hf.2` delivers local AOT caching, `21`-action modern PC controls, `4:3` default framing, and `72/72` synthetic unit tests; next milestone `v0.3.0` prepares the public Beta cutover onto `reSlate v0.3.0` (`MeadowValley-BackToEarth-SlateOne-04.recomp`), `.decomp` AOT optimizations, installer modernization, and save/cadence/menu fixes.

</div>

> [!NOTE]
> **Beta (Pre-1.0) & Pure Simulation Policy:** Releases in the `0.x` line are pre-1.0 Betas (published with `--prerelease` once pre-public history review completes at `v0.3.0`). Stamina, clock cadence, rucksack limits, shipping prices, RNG, and unshipped co-op stay completely authentic to retail `SLUS-01115`. Zero copyrighted disc files, assets, textures, system ROMs, or third-party achievement clients are ever bundled.

---

## About

`MeadowValley BackToEarth (SlateOne) 04 Recomp` pairs a slim `.NET 8.0` clean-room module with `reSlate` and `reEngine` so owners of North American `SLUS-01115` retail media can run the title natively on desktop PCs. Instead of shipping generated guest machine translations or vendor assets, the packaged `.recomp` module carries cryptographic verification rules, disc container indexers, input profiles, and timing/video/audio guards while compiling optimized native assemblies locally into your own user cache on first boot.

## Public Dev-Log & Clean-Room Lineage

- **Clean-Room Research Upstream:** Consumes clean binary specifications, typed C headers, and lift metadata produced by the standalone sister research repository `MeadowValley-BackToEarth-SlateOne-04-Decomp` (`v0.2.1` — `52` warning-free C modules, `3,828` indexed functions, and `12` deterministic fixed-point math and simulation checks). Starting in `v0.3.0`, that repository's exported clean-room `MeadowValley-BackToEarth-SlateOne-04.decomp` bundle feeds the local AOT recipe directly.
- **Static Recompilation Engine Stack:** Powered by `reSlate` (static `MIPS32 R3000A` + `GTE` ahead-of-time compiler and live runtime translator, integrated cleanly via `reEngine`'s zero-daemon launcher). Never a generic compatibility emulator — guest functions compile natively ahead of time or through `reSlate`'s guarded runtime translator, with interpreter execution isolated strictly to explicit developer verification mode.
- **Playable Today vs. Upcoming Releases:** Current baseline `v0.2.0-hf.2` verifies your own retail `SLUS-01115` disc, boots the title sequence on `OpenGL 3.3 Core` or `Software`, and exposes `F1` slide-over keybinds and `F5`/`F9` quick saves. `v0.3.0` resolves open continue-menu memory card, `30 Hz` frame-pacing, and doubled menu-input bugs via `reSlate v0.3.0`, optimizes cold/warm AOT compilation, and prepares the public `MeadowValley-BackToEarth-SlateOne-04-Recomp` release; `v0.4.0` brings shared `reEngine.Host` `Vulkan` / `ParallelCpu` rendering, smart isometric `16:9` / `21:9` framing, `60-240+ Hz` camera/entity smoothing, and `<dataDir>\hdpacks\`; `v0.5.0` completes 100% pure static overlay parity, multi-scene trace cross-checks, analog rumble, and `10`-fixture certification; `v1.0.0` requires an explicit full-playthrough sign-off.

## Key Features

- **Clean-Room Local AOT Compilation:** Ships zero generated C# files or compiled retail libraries; compiles native `.NET 8.0` code for `SLUS_011.15` and `13` overlays on first launch inside gitignored `<dataDir>\cache\`.
- **Dual-Slot Container & Hardware Guards:** Parses the `32`-partition `A_FILE.HDT` / `A_FILE.BIN` archive, tracks co-resident `Slot A` (`0x800B7E20`) and `Slot B` (`0x8012DDE8`) overlays cleanly without `.bss` overlap tamper alerts, and validates `0x0E` sprite banks, `Part 9` audio soundbanks, and `STR/01..04.XA` streams.
- **Modern PC Input & Slide-Over Drawer:** Provides `21` atomic actions (`Schema B`), crop-grid or screen-space isometric movement toggles, contextual mouse/keyboard confirm vs. tool use, and live in-game remapping via `F1 -> Keybinds`.
- **Bring-Your-Own-Disc Containment:** Auto-discovers nested disc images inside `data\rom\`, validates `8` required ISO-9660 entries plus optional `license_data.dat` via SHA-256, and preserves user media and saves across upgrades and standard uninstalls.

## Getting Started

### Prerequisites

- Windows 10 or Windows 11 (`win-x64`)
- Legally dumped North American `SLUS-01115` retail disc image (single-track Mode 2/2352 `.cue`/`.bin`, `.chd`, or `.iso`) placed in `data\rom\`
- `.NET 8.0` Desktop Runtime / SDK *(the signed Setup executable bundles required runtime dependencies; building from source and portable bundles require `.NET 8.0`)*

### Quick Try

1. Install using the latest Windows Setup executable (or unpack the standalone Portable archive once `v0.3.0` ships), supplying your own `SLUS-01115` image inside `data\rom\`.
2. Verify media checksums and launch:
   ```powershell
   .\HMBackToNatureRecomp.exe --verify
   .\HMBackToNatureRecomp.exe
   ```
   *(Planned `v0.3.0` cutover filename: `MeadowValley-BackToEarth-SlateOne-04.exe` and `MeadowValley-BackToEarth-SlateOne-04-Setup-v0.3.0-win-x64.exe`.)*

### Release Channels (`v0.3.0` Public Rollout Plan)

Public repository flips and release uploads are staged behind explicit maintainer approval after clean-room history verification:
1. **GitHub Releases (`--prerelease` while `0.x`):** 7-file Windows bundle attaching `Setup.exe`, standalone `Portable.zip`, end-user guides, release notes, changelog, and `SHA256SUMS.txt`.
2. **Google Drive Mirror:** Sanitized installer and portable archive mirror configured for public Beta distribution.
3. **Discord Devlog:** Concise release announcements synchronized with shipped changelogs.
4. **Notion Project Page:** Kept workspace-private during pre-public prep (`isPublicRepo: false`), with public web-page publishing checked and linked once `v0.3.0` goes public.

<details>
<summary>Developer verification, CLI overrides, and exit codes</summary>

```powershell
# Run the full synthetic test suite with warnings treated as errors (72/72 passing, zero retail media required)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
```

- **CLI Flags (Launcher):** `--disc`, `--preload-media`, `--verify`, `--module`, `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--profile`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--data-dir`, `--config`, `--log-dir`, `--port`, `--backend`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--tray-only`, `--dry-run`, `--open-settings`, `--enable-logs`, `--show-fps`, `-h|--help`, `-v|--version` (`--require-backend` and `--save-dir` forward cleanly on `reSlate v0.3.0+`; `--automation-port` fails closed with Exit `2` in `Release` builds).
- **Exit Codes:** `0` Success / Help / Version · `1` Runtime fault · `2` Bad CLI usage / disallowed `Release` automation flag · `3` Containment violation · `4` Missing engine, module, or BYO disc mismatch · `5` `--jit-bringup` assert/watchdog exit · `6` Unavailable `--require-backend` · `130` Cancelled (`SIGINT`).

</details>

## Project Structure

- `Dev/` — Source code, synthetic tests, clean-room manifests, scripts, and technical manuals
- `Builds/` — Local compiled staging outputs
- `Releases/` — Packaged end-user installer and portable bundles
- `Archive/` — Compressed source history snapshots

## Documentation

- [Features](FEATURES.md) — Current capabilities, planned feature matrix, and source locations
- [Roadmap](ROADMAP.md) — Strategic goals, active `v0.3.0` Public Beta milestone, and `v0.4.0`–`v2.0.0` horizon
- [Changelog](CHANGELOG.md) — Version history ledger
- [Security Policy](SECURITY.md) — Supported versions, clean-room boundaries, and vulnerability reporting
- [Contributing](CONTRIBUTING.md) — Development setup, test workflow, and clean-room PR checklist
- [User Guide](Dev/docs/USER_GUIDE.md) — Setup walkthrough, BYO-media rules, controls, and troubleshooting
- [Architecture](Dev/docs/ARCHITECTURE.md) — Runtime architecture, overlay memory map, and tracked failure modes
- [Interfaces](Dev/docs/INTERFACES.md) — Module manifests, input bindings, configuration keys, and test fixtures
- [Operations](Dev/docs/OPERATIONS.md) — Build, test, packaging, sandbox verification, and pre-public checklists

## License & Legal

Source code, clean-room tooling, launcher, and installer scripts in this repository are licensed under the **MIT License** ([LICENSE](LICENSE)). See [SECURITY.md](SECURITY.md) for clean-room boundaries and private vulnerability reporting.

**Non-Affiliation & Clean-Room BYO-Disc Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. This project is an independent clean-room fan preservation effort and is not affiliated with, sponsored by, endorsed by, or connected to Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game binaries, retail assets, audio, textures, or PlayStation BIOS files are bundled or distributed** — you must supply your own legally obtained North American `SLUS-01115` disc copy.
