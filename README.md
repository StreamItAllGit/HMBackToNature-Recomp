<div align="center">

<img src="Dev/assets/HMBackToNature-Recomp.png" alt="MeadowValley BackToEarth (SlateOne) 04 Recomp Logo" width="96" />

# MeadowValley BackToEarth (SlateOne) 04 Recomp

Clean-room static `SlateOne` (`MIPS32 R3000A` + `GTE`) recompilation module for North American retail release `SLUS-01115`, built on [`reSlate`](https://github.com/StreamItAllGit/reSlate) and [`reEngine`](https://github.com/StreamItAllGit/reEngine).

![Version](https://img.shields.io/badge/version-0.5.0--rc-blue?style=flat) ![Next](https://img.shields.io/badge/next-v0.6.0-teal?style=flat) ![License](https://img.shields.io/badge/license-MIT-green?style=flat) ![Runtime](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat) ![Platform](https://img.shields.io/badge/platform-Windows-lightgrey?style=flat)

**Active Milestone (`v0.5.0` -> `v0.6.0` -> `v1.0.0`):** `5/6` Pre-Gold Milestones Complete (`v0.5.0` Enhanced RC; active target: **`v0.6.0` Pre-Gold Polish (`Alpha -> Beta -> Gold`)** toward **`v1.0.0` Confirmed Gold**) — runs on [`reSlate`](https://github.com/StreamItAllGit/reSlate) `v0.4.0` + [`reEngine`](https://github.com/StreamItAllGit/reEngine) `v0.7.0` (`MeadowValley-BackToEarth-SlateOne-04.recomp`), delivering `100%` pure-static `14/14` binary readiness (`isPureStaticReady`), `4`-scene trace parity, `360°` analog radial deadzone + zero-RAM haptic rumble, `--save-dir` dual-slot `.mcr`/`.rst` isolation, pure Win32 offline Setup, `--open` / `uStation` CLI parity, and `131/131` verified unit & certification tests alongside `Vulkan`/`ParallelCpu`, Smart Isometric `16:9`/`21:9` framing, `60–240+ Hz` smoothing, Fast-Forward (`F6`), Cutscene Skip (`F7`), and `<dataDir>\hdpacks\`.

</div>

> [!NOTE]
> **Beta (Pre-1.0) & Pure Simulation Policy:** Releases in the `0.x` line are pre-1.0 Public Betas. Stamina, clock cadence, rucksack limits, shipping prices, RNG, and unshipped co-op stay completely authentic to retail `SLUS-01115`. Zero copyrighted disc files, assets, textures, system ROMs, or third-party achievement clients are ever bundled.

---

## About

`MeadowValley BackToEarth (SlateOne) 04 Recomp` pairs a slim `.NET 8.0` clean-room module with [`reSlate`](https://github.com/StreamItAllGit/reSlate) and [`reEngine`](https://github.com/StreamItAllGit/reEngine) so owners of North American `SLUS-01115` retail media can run the title natively on desktop PCs. Instead of shipping generated guest machine translations or vendor assets, the packaged `.recomp` module carries cryptographic verification rules, disc container indexers, input profiles, and timing/video/audio guards while compiling optimized native assemblies locally into your own user cache on first boot.

## Public Dev-Log & Clean-Room Lineage

- **Clean-Room Research Upstream:** Consumes clean binary specifications, typed C headers, and lift metadata produced by the standalone sister research repository `MeadowValley-BackToEarth-SlateOne-04-Decomp` (`v0.2.1` — `52` warning-free C modules, `3,828` indexed functions, and `12` deterministic fixed-point math and simulation checks). Its exported clean-room `MeadowValley-BackToEarth-SlateOne-04.decomp` bundle feeds the local AOT recipe directly.
- **Static Recompilation Engine Stack:** Powered by [`reSlate`](https://github.com/StreamItAllGit/reSlate) (static `MIPS32 R3000A` + `GTE` ahead-of-time compiler and live runtime translator, integrated cleanly via [`reEngine`](https://github.com/StreamItAllGit/reEngine)'s zero-daemon launcher). Never a generic compatibility emulator — guest functions compile natively ahead of time or through `reSlate`'s guarded runtime translator, with interpreter execution isolated strictly to explicit developer verification mode.
- **Playable Today (`v0.5.0`):** Verifies your own retail `SLUS-01115` disc, compiles native local AOT code with `100%` pure-static `14/14` binary readiness (`isPureStaticReady = true`, zero interpreter/JIT dispatch under `staticAotOnly`), validates `4`-scene trace parity (`TitleScreen`, `FarmhouseInterior`, `OutdoorFarmFreeRoam`, `Year3EvaluationAndCredits`), persists isolated Slot 1 (`bu00:`) and Slot 2 (`bu10:`) in-game diary `.mcr` saves + `.rst` quick-saves via `--save-dir`, protects `Part 11`/`Part 27` overlays with `.text`-only SHA-256 verification + `MidEntries`, renders across `OpenGL 3.3`, `Vulkan`, `ParallelCpu`, and `Software` backends, adds Smart Isometric `16:9`/`21:9` framing (`<= 320 px` indoor clamp + `4:3` HUD pin), drives `60–240+ Hz` camera/farmer/animal/NPC smoothing with `480i` + Fast-Forward suppression and `4KB` dirty-page rollback alongside locked `60 Hz` SPU audio, adds `360°` analog radial deadzone + zero-RAM haptic rumble, supports audio-safe `Fast-Forward` (`F6`), `Cutscene Skip` (`F7`), and `<dataDir>\hdpacks\` (`p11_animl` shielded), passes `131/131` synthetic unit & certification tests (`0` warnings) across `10/10` tri-backend fixtures, and ships a pure Win32 offline Setup executable plus standalone `Portable.zip`.

## Key Features

- **Clean-Room Local AOT Compilation:** Ships zero generated C# files or compiled retail libraries; compiles native `.NET 8.0` code for `SLUS_011.15` and `13` overlays on first launch inside gitignored `<dataDir>\cache\`.
- **Smart Isometric Framing & High-Refresh Smoothing:** Widens outdoor isometric gameplay scenes to `16:9` or `21:9`, clamps compact `<= 320 px` interiors and `480i` screens to `4:3`, pins HUD/dialogue boxes inside the `4:3` safe zone, and interpolates camera, farmer, coop, and barn/NPC positions up to `240+ Hz` with zero guest RAM mutations.
- **Dual-Slot Container & Hardware Guards:** Parses the `32`-partition `A_FILE.HDT` / `A_FILE.BIN` archive, tracks co-resident `Slot A` (`0x800B7E20`) and `Slot B` (`0x8012DDE8`) overlays cleanly without `.bss` overlap tamper alerts, shields dynamic `p11_animl` (`x >= 0x140`) VRAM uploads in `<dataDir>\hdpacks\`, and validates `0x0E` sprite banks, `Part 9` audio soundbanks, and `STR/01..04.XA` streams.
- **Modern PC Input, Analog Rumble & Slide-Over Drawer:** Provides `21` atomic actions (`Schema B`), crop-grid or screen-space isometric movement toggles, configurable `360°` inner/outer analog deadzones (`0x5C..0xA4` neutral center), zero-RAM haptic rumble (`0x42–0x4D`), contextual mouse/keyboard confirm vs. tool use, `Fast-Forward` (`F6`), `Cutscene Skip` (`F7`), and live in-game remapping via `F1 -> Keybinds`.
- **Bring-Your-Own-Disc & Save Containment:** Auto-discovers nested disc images inside `data\rom\`, validates `8` required ISO-9660 entries plus optional `license_data.dat` via SHA-256, isolates dual-slot `.mcr`/`.rst` saves via `--save-dir`, and preserves user media and saves across upgrades and standard uninstalls.

## Getting Started

### Prerequisites

- Windows 10 or Windows 11 (`win-x64`)
- Legally dumped North American `SLUS-01115` retail disc image (single-track Mode 2/2352 `.cue`/`.bin`, `.chd`, or `.iso`) placed in `data\rom\`
- `.NET 8.0` Desktop Runtime / SDK *(the signed Setup executable bundles required runtime dependencies; building from source and portable bundles require `.NET 8.0`)*

### Quick Try

1. Install using `MeadowValley-BackToEarth-SlateOne-04-Setup-v0.5.0-win-x64.exe` (or unpack standalone `MeadowValley-BackToEarth-SlateOne-04-v0.5.0-win-x64-Portable.zip`), supplying your own `SLUS-01115` image inside `data\rom\`.
2. Verify media checksums and launch:
   ```powershell
   .\MeadowValley-BackToEarth-SlateOne-04.exe --verify
   .\MeadowValley-BackToEarth-SlateOne-04.exe
   ```

### Release Channels (`v0.5.0` Enhanced RC)

1. **GitHub Releases (`--prerelease` while `0.x`):** 7-file Windows bundle attaching `Setup.exe`, standalone `Portable.zip`, end-user guides, release notes, changelog, and `SHA256SUMS.txt`.
2. **Community Devlog:** Concise release announcements synchronized with shipped changelogs.

<details>
<summary>Developer verification, CLI overrides, and exit codes</summary>

```powershell
# Run the full synthetic test suite with warnings treated as errors (zero retail media required)
$env:APP_ISOLATED_TEST = "1"
dotnet test Dev\HMBackToNatureRecomp.slnx -c Release /p:TreatWarningsAsErrors=true
dotnet test Dev\HMBackToNatureRecomp.slnx -c Debug /p:TreatWarningsAsErrors=true
```

- **CLI Flags (Launcher):** `--disc`, `--open`, `--preload-media`, `--verify`, `--doctor`, `--module`, `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--profile`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--promote-profile`, `--require-pure-static`, `--migrate-legacy`, `--confirm-legacy-cleanup`, `--data-dir`, `--config`, `--log-dir`, `--save-dir`, `--port`, `--backend`, `--require-backend`, `--audio-driver`, `--aspect-mode`, `--overscan`, `--fullscreen`, `--window`, `--fast-forward`, `--hd-packs`, `--rumble`, `--no-rumble`, `--cdda-volume`, `--pad1-type`, `--pad2-type`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--fixture`, `--dump-screenshot`, `--dump-audio`, `--wait`, `--tray-only`, `--dry-run`, `--open-settings`, `--enable-logs`, `--show-fps`, `-h|--help`, `-v|--version` (`--automation-port` and `--automation-token` fail closed with Exit `2` in `Release` builds).
- **Exit Codes:** `0` Success / Help / Version · `1` Runtime fault · `2` Bad CLI usage / disallowed `Release` automation flag · `3` Containment violation · `4` Missing engine, module, or BYO disc mismatch · `5` `--jit-bringup` assert/watchdog exit · `6` Unavailable `--require-backend` · `130` Cancelled (`SIGINT`).

</details>

## Project Structure

- `Dev/` — Source code, synthetic tests, clean-room manifests, scripts, and technical manuals
- `Builds/` — Local compiled staging outputs
- `Releases/` — Packaged end-user installer and portable bundles
- `Archive/` — Compressed source history snapshots

## Documentation

- [Project Charter](Dev/docs/CHARTER.md) — Core identity, clean-room boundaries, and engineering trade-off rules
- [Features](Dev/docs/FEATURES.md) — Current capabilities, planned feature matrix, and source locations
- [Roadmap](Dev/docs/ROADMAP.md) — Strategic goals, `v0.5.0` completion status, and `v1.0.0`–`v2.0.0` horizon
- [Changelog](CHANGELOG.md) — Version history ledger
- [Security Policy](.github/SECURITY.md) — Supported versions, clean-room boundaries, and vulnerability reporting
- [Contributing](.github/CONTRIBUTING.md) — Development setup, test workflow, and clean-room PR checklist
- [User Guide](Dev/docs/USER_GUIDE.md) — Setup walkthrough, BYO-media rules, controls, and troubleshooting
- [Architecture](Dev/docs/ARCHITECTURE.md) — Runtime architecture, overlay memory map, and tracked failure modes
- [Interfaces](Dev/docs/INTERFACES.md) — Module manifests, input bindings, configuration keys, and test fixtures
- [Operations](Dev/docs/OPERATIONS.md) — Build, test, packaging, sandbox verification, and pre-public checklists

## Code Signing Policy

Release builds are currently signed locally, not by a public certificate authority, so Windows SmartScreen may show an "unknown publisher" prompt. Verify downloads against the `SHA256SUMS.txt` published with each release. Trusted organization code signing will be added once the publishing studio is formally established.

- **Authors:** Repository contributors and maintainers ([`@StreamItAllGit`](https://github.com/StreamItAllGit))
- **Reviewers:** Repository maintainers ([`@StreamItAllGit`](https://github.com/StreamItAllGit))
- **Approvers:** Repository owners ([`@StreamItAllGit`](https://github.com/StreamItAllGit))
- **Privacy Policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## License & Legal

Source code, clean-room tooling, launcher, and installer scripts in this repository are licensed under the **MIT License** ([LICENSE](LICENSE)). See [SECURITY.md](.github/SECURITY.md) for clean-room boundaries and private vulnerability reporting.

**Non-Affiliation & Clean-Room BYO-Disc Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. This project is an independent clean-room fan preservation effort and is not affiliated with, sponsored by, endorsed by, or connected to Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game binaries, retail assets, audio, textures, or PlayStation BIOS files are bundled or distributed** — you must supply your own legally obtained North American `SLUS-01115` disc copy.
