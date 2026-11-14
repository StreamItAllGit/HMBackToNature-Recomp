# HMBackToNature-Recomp — User Guide (`v0.1.1`)

**Version:** `0.1.1` (`2026-11-14` · `R2` Verified Playable Boot) | **Target Retail Disc:** North American *Harvest Moon: Back to Nature* (`SLUS-01115`) | **Engine Stack:** `reEngine v0.1.3` + `reStation v0.1.5` (`0.1.x` track)

> [!NOTE]
> `HMBackToNature-Recomp v0.1.1` boots cleanly through the `SLUS-01115` PlayStation Title Screen in `OpenGL 3.3 Core` (`1,200` frames verified), validates your retail disc against built-in SHA-256 checksums, and includes the 3-tier `"Harvest Moon Modern PC"` keyboard/mouse/gamepad control profile. Gameplay follows a strict **100% Pure Simulation + Presentation Modernization** policy: stamina, clock speed, rucksack capacity, item pricing, RNG, and unshipped co-op remain untouched. Japanese *For Girl* (`SLPS-03059`) is out of scope for `v1.0.0`.

## 1. Milestone Trajectory (`v0.1.1` $\rightarrow$ `v2.0.0`)

| Milestone | Status | User-Visible Outcome |
| :--- | :---: | :--- |
| `v0.1.0` | Done | Clean-room project layout, module manifest, custom icon suite, and BYO-disc SHA-256 verification baseline. |
| `v0.1.1` | **Current (`R2`)** | Verified `SLUS-01115` Title Screen boot, `2,575` statically lifted game functions, Dual-Slot `A_FILE` overlays, Part 9 / XA audio, `"Harvest Moon Modern PC"` 16-action controls, thin `HMBackToNatureRecomp.exe` launcher, and signed setup executable. |
| `v0.1.2` | Planned Next | Cold-boot frame pacing and interpreter warmup optimization plus `F1 -> Keybinds` helper copy spacing polish. |
| `v0.2.0` | Planned | Collectible RyuJIT overlay compilation (eliminating interpreter boot/swap stalls), `--jit-bringup` diagnostics, and `"RSTX"` `"OVLY"` QuickSave state continuity. |
| `v0.3.0` | Planned | Smart Isometric `16:9` / `21:9` widescreen (outdoor expansion, compact `<= 320 px` room framing, `4:3` HUD lock), `60–240+ Hz` sub-tick smoothing, `Vulkan` / `ParallelCpu` backends, and `<dataDir>\hdpacks\` texture overrides. |
| `v0.4.0` | Planned | `100%` pure static `R3` parity across all overlays, DualShock analog & rumble, dual-slot `BASLUS-01115` `.mcr` memory cards, and Year-3 credits parity. |
| `v1.0.0` | Planned | Going Gold: `10`-fixture tri-backend certification (`opengl`, `vulkan`, `parallelCpu`) and full playthrough verification. |
| `v2.0.0` | Planned | Cross-platform support across `10` host architectures and first-party clean-room achievement triggers (`recomp-achievements`). |

## 2. Installation & First-Time Setup

1. Download and run **`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`**.
   - Default install target: `<INSTALL_ROOT>\HMBackToNature-Recomp` (use `--install-dir <path>` or `--dir <path>` to choose another folder).
   - **Automatic Engine Bootstrap:** The installer embeds `reEngine-Setup-v0.1.3-win-x64.exe` and `reStation-Setup-v0.1.5-win-x64.exe` (`AllowAutoStart = false`, zero background daemons) so `reEngine` and `reStation` are configured automatically when missing.
   - **Data Safety on Upgrade / Uninstall:** Your `data\rom\` retail disc folder and `saves\` memory cards/quick-saves are preserved automatically across upgrades and standard `--uninstall` runs unless `--purge-data` is explicitly passed.
2. Supply your own legally dumped North American **`SLUS-01115`** disc image inside **`data\rom\`** (details below).
3. Verify media integrity once from PowerShell or Command Prompt:
   ```powershell
   .\HMBackToNatureRecomp.exe --verify
   ```
4. Double-click **`Harvest Moon - Back to Nature`** on your Desktop / Start Menu (or run `.\HMBackToNatureRecomp.exe`) to launch.

### Installer CLI Options (`HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe`)
- `--install-dir <path>` / `--dir <path>`: Override destination installation folder.
- `--silent`: Non-interactive installation or upgrade.
- `--verify`: Validate installed files and checksums without modifying user data.
- `--uninstall` *(optional `--purge-data`)*: Remove program binaries (`data\rom\` and `saves\` kept unless `--purge-data` is set).
- `--dry-run`, `--data-dir <path>`, `--log-dir <path>`, `--config <path>`, `--reengine-dir <path>`, `--skip-bootstrap`, `-h|--help`, `-v|--version`.

## 3. Bring-Your-Own Retail Disc (`data\rom\`) & File Verification

Place a clean Redump-verified North American *Harvest Moon: Back to Nature* (`SLUS-01115`, single-track Mode 2/2352) disc image inside **`data\rom\`**:
- **Installed production:** `<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\`
- **Portable builds:** `.\data\rom\` next to `HMBackToNatureRecomp.exe`

**Recursive Auto-Discovery:** `HMBackToNatureRecomp.exe` scans `data\rom\` and any nested subfolders (for example `data\rom\SLUS-01115\`) automatically in `.cue > .chd > .iso > .bin > .img` priority — no `--disc` argument is required once your image is placed there. You may also point explicitly at an external file or folder with `--disc <path>` or `--preload-media <path>`.

Before launching gameplay, the runtime validates the **`8` required ISO-9660 files** (plus `1` optional PS1 System Area entry whenever present) against built-in cryptographic SHA-256 digests:

| Relative Disc Entry | Expected Bytes | Required | Purpose |
| :--- | ---: | :---: | :--- |
| `SYSTEM.CNF` | `69` | Yes | Boot configuration pointing to `SLUS_011.15` |
| `SLUS_011.15` | `323,584` | Yes | Main PlayStation resident executable |
| `A_FILE.HDT` | `132` | Yes | `33`-offset partition header table (`32` partitions) |
| `A_FILE.BIN` | `133,935,104` | Yes | Virtual disc archive (overlays, sprites, soundbanks) |
| `STR/01.XA` | `16,875,264` | Yes | CD-XA streaming audio bank 1 (`2,336`-byte M2F2 sectors) |
| `STR/02.XA` | `915,712` | Yes | CD-XA streaming audio bank 2 |
| `STR/03.XA` | `710,144` | Yes | CD-XA streaming audio bank 3 |
| `STR/04.XA` | `2,597,632` | Yes | CD-XA streaming audio bank 4 |
| `license_data.dat` | `28,032` | Optional | System Area sectors `0..11` (verified whenever present) |

> [!TIP]
> Starting in `v0.3.0`, optional user-authored HD texture packs load from `<dataDir>\hdpacks\` (`0` assets bundled; legacy `.snowpak` format is retired).

## 4. Controls, 3-Tier Input Modes & Hotkeys

Press **`F1`** during gameplay to open the slide-over **Settings & Keybinds** drawer and switch between three input profiles (`inputProfileMode` inside `settings.json`, using `useGlobalFormatRules = true` with automatic `.bak.json` backups inside `config_history\`):
1. **`perGameModern` (`"Harvest Moon Modern PC"` — Default):** Contextual keyboard, mouse, and controller layout that adapts `LClick` automatically between `Square` (Use Tool) during free-roam and `Cross` (Confirm) inside menus and dialogue boxes.
2. **`perGameController`:** Per-game traditional PlayStation pad mapping overrides.
3. **`globalController`:** Inherits your shared `reEngine` / `reStation` controller profile across games.

### Default `"Harvest Moon Modern PC"` Mapping (`16` Rebindable Actions)

| Action Label | Default Key / Mouse | Free-Roam Pad | Menu Pad | Notes |
| :--- | :--- | :--- | :--- | :--- |
| `Tool / Action` | `Left Click` (`1001`) | `Square` | `Cross` | Context-switches automatically in menus |
| `Interact/Talk` | `Space` (`44`) | `Cross` | `Cross` | Inspect objects, talk, pick up items |
| `Run / Cancel` | `Right Click` (`1002`) | `Circle` | `Circle` | Hold to sprint or cancel menus |
| `Whistle Horse` | `R` (`21`) | `Triangle` | `Triangle` | Call horse or cancel/confirm special prompts |
| `Tool Prev` | `Q` (`20`) | `L1` | `L1` | Cycle equipped tool backward |
| `Tool Next` | `E` (`8`) | `R1` | `R1` | Cycle equipped tool forward |
| `Dog Whistle` | `Z` (`29`) | `L2` | `L2` | Call dog (or open quick tool actions with modifiers) |
| `Show Map` | `C` (`6`) | `R2` | `R2` | Open rucksack / quick-look screen |
| `Move Up` | `W` (`26`) | `D-Pad Up` | `D-Pad Up` | Move / highlight up |
| `Move Down` | `S` (`22`) | `D-Pad Down` | `D-Pad Down` | Move / highlight down |
| `Move Left` | `A` (`4`) | `D-Pad Left` | `D-Pad Left` | Move / highlight left |
| `Move Right` | `D` (`7`) | `D-Pad Right` | `D-Pad Right` | Move / highlight right |
| `Status Menu` | `Enter` (`40`) | `Start` | `Start` | Pause / Diary / Status menu |
| `Farm Map` | `Tab` (`43`) | `Select` | `Select` | Full Mineral Town / Farm overview map |
| `Quick Save` | `F5` (`62`) | Host Save | Host Save | Instant `"RST1"` + `"RSTX"` + `"OVLY"` state save |
| `Quick Load` | `F9` (`66`) | Host Load | Host Load | Instant host state restore |

### Runtime Hotkeys
- **`F1`**: Toggle Settings & Keybinds slide-over drawer (click any row to capture a new key or mouse button).
- **`F3`**: Toggle live performance / frame-pacing HUD overlay.
- **`F5` / `F9`**: Quick Save and Quick Load host state snapshots (`RST1+RSTX`).

## 5. Launcher Command-Line Reference (`HMBackToNatureRecomp.exe`)

Common flags for advanced users and shortcuts:
- **Media & Engine Discovery:** `--disc <path>`, `--preload-media <path>`, `--verify`, `--module <path>`, `--engine-dir <path>`, `--engines-root <path>`, `--reengine-dir <path>`, `--install-reengine`
- **User Storage Paths:** `--data-dir <path>`, `--config <path>`, `--log-dir <path>`
- **Display & Performance:** `--backend <opengl|software>`, `--scale <1..8>`, `--fps-mode <lockedCap|unlocked>`, `--target-fps <hz>`, `--vsync`, `--no-vsync`, `--show-fps`
- **Automation & Diagnostics:** `--input-script <path>`, `--fixture <id>`, `--dump-screenshot <path>`, `--frames <n>`, `--wait`, `--headless`, `--open-settings`, `--enable-logs`, `-h|--help`, `--version`

### Launcher Exit Codes
- `0` — Clean exit, `--verify` pass, `--help`, or `--version`
- `1` — General runtime or verification error
- `2` — Invalid command-line arguments
- `3` — Isolated data directory containment check failed
- `4` — Missing `reEngine` / `reStation` runtime, module assembly, or missing/mismatched `SLUS-01115` disc media
- `130` — Cancelled by user (`Ctrl+C` / `SIGINT`)

## 6. Known Notes (`v0.1.1`) & Troubleshooting

- **Slow Title Screen Warmup on CPU:** Because `v0.1.1` runs on the baseline MIPS interpreter ahead of `v0.2.0` collectible RyuJIT compilation, first-time Title Screen boots can pause briefly between bursts (`v0.1.2` tunes boot frame pacing).
- **Disc Verification Failed (Exit `4`):** Confirm your image is the North American Redump `SLUS-01115` release (European `SLES` and Japanese `SLPS` variants have different SHA-256 digests and are unsupported). Ensure `.cue` + `.bin` stay together in the same folder inside `data\rom\`.
- **Missing Engine Runtime (Exit `4`):** Run `HMBackToNatureRecomp-Setup-v0.1.1-win-x64.exe` again without `--skip-bootstrap`, or point `--engine-dir` to an existing `reStation v0.1.5+` install.
- **Corrupt User Settings:** Delete or restore your previous timestamped `.bak.json` backup from `data\config_history\`.

## 7. License & Legal

`HMBackToNature-Recomp` source code and runtime tooling are released under the **MIT License** (`LICENSE`).

**Non-Affiliation & Clean-Room Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. `HMBackToNature-Recomp` is an independent fan-made clean-room preservation project not affiliated with, sponsored by, or endorsed by Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game assets, executable code, music, textures, or PlayStation BIOS ROMs are included or distributed with this project** — users must provide their own legally obtained North American `SLUS-01115` retail copy.
