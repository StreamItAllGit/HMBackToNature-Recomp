# HMBackToNature-Recomp — User Guide (`v0.2.0-hf.2`)

**Version:** `0.2.0-hf.2` (`2026-11-15` · Clean-Room `.recomp`, Local AOT, `Schema B` & `HM-12` Fix) | **Target Retail Disc:** North American *Harvest Moon: Back to Nature* (`SLUS-01115`) | **Engine Stack:** `reEngine v0.2.1-hf.1` + `reStation v0.2.7` (`0.2.x` track)

> [!NOTE]
> `HMBackToNature-Recomp v0.2.0-hf.2` ships a 100% clean-room `.recomp` package (zero bundled `*.g.cs` or retail binaries), compiles native AOT assemblies locally into `<dataDir>\cache\` after verifying your retail `SLUS-01115` disc, defaults to authentic `4:3` framing, and provides the `21`-action `Schema B` `"Harvest Moon Modern PC"` control mapping. Gameplay follows a strict **100% Pure Simulation + Presentation Modernization** policy: stamina, clock speed, rucksack capacity, item pricing, RNG, and unshipped co-op remain untouched. Japanese *For Girl* (`SLPS-03059`) is out of scope for `v1.0.0`.

## 1. Milestone Trajectory (`v0.1.0` $\rightarrow$ `v2.0.0`)

| Milestone | Status | User-Visible Outcome |
| :--- | :---: | :--- |
| `v0.1.0` | Done | Clean-room project layout, module manifest, custom icon suite, and BYO-disc SHA-256 verification baseline. |
| `v0.1.1` | Done | First verified `SLUS-01115` Title Screen boot, Dual-Slot `A_FILE` overlays, Part 9 / XA audio, thin launcher, and signed setup executable. |
| `v0.2.0-hf.2` | **Current (`R2 -> R3`)** | Clean-room zero-`*.g.cs` package with local `<dataDir>\cache\` AOT + collectible RyuJIT overlays, resident PsyQ `.text` VBlank fix, `21`-action `Schema B` controls (`"PRESS START"` bridge, `cropGrid`, `quickActions`), `4:3` default, offline suite `reEngine` discovery (`HM-12`), and `--jit-bringup` diagnostics. |
| `v0.3.0` | Planned | Smart Isometric `16:9` / `21:9` widescreen (outdoor expansion, compact `<= 320 px` room framing, `4:3` HUD lock), `60–240+ Hz` sub-tick smoothing, `Vulkan` / `ParallelCpu` backends, and `<dataDir>\hdpacks\` texture overrides. |
| `v0.4.0` | Planned | `100%` pure static `R3` parity across all overlays, DualShock analog & rumble, dual-slot `BASLUS-01115` `.mcr` memory cards, and Year-3 credits parity. |
| `v1.0.0` | Planned | Going Gold: `10`-fixture tri-backend certification (`opengl`, `vulkan`, `parallelCpu`) and full playthrough verification. |
| `v2.0.0` | Planned | Cross-platform support across `10` host architectures and first-party clean-room achievement triggers (`recomp-achievements`). |

## 2. Installation & First-Time Setup

1. Download and run **`HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe`**.
   - Default install target: `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp` (use `--install-dir <path>` or `--dir <path>` to choose another folder, `--profile lightweight|full`, or `--reengine-dir <path>`).
   - **Zero-Daemon Ecosystem Install:** Uses `AllowAutoStart = false` (zero background services) and links cleanly against `reEngine v0.2.1-hf.1` + `reStation v0.2.7`.
   - **Data Safety on Upgrade / Uninstall:** Your `data\rom\` retail disc folder and `saves\` memory cards/quick-saves are preserved automatically across upgrades and standard `--uninstall` runs unless `--purge-data` is explicitly passed.
2. Supply your own legally dumped North American **`SLUS-01115`** disc image inside **`data\rom\`** (details below).
3. Verify media integrity once from PowerShell or Command Prompt:
   ```powershell
   .\HMBackToNatureRecomp.exe --verify
   ```
4. Double-click **`Harvest Moon - Back to Nature`** on your Desktop / Start Menu (or run `.\HMBackToNatureRecomp.exe`) to launch. On first launch, `reStation` builds `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll` locally from your verified disc + clean-room `aot-recipe.json`.

### Installer CLI Options (`HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe`)
- `--install-dir <path>` / `--dir <path>`: Override destination installation folder.
- `--profile <lightweight|full>`: Choose installer dependency profile.
- `--silent`: Non-interactive installation or upgrade.
- `--verify`: Validate installed files and checksums without modifying user data.
- `--uninstall` *(optional `--purge-data`)*: Remove program binaries (`data\rom\` and `saves\` kept unless `--purge-data` is set).
- `--dry-run`, `--data-dir <path>`, `--log-dir <path>`, `--config <path>`, `--reengine-dir <path>`, `--suite-dir <path>`, `--engine-dir <path>`, `--skip-bootstrap`, `-h|--help`, `-v|--version`.

## 3. Bring-Your-Own Retail Disc (`data\rom\`) & File Verification

Place a clean Redump-verified North American *Harvest Moon: Back to Nature* (`SLUS-01115`, single-track Mode 2/2352) disc image inside **`data\rom\`**:
- **Installed production:** `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\HMBackToNatureRecomp\data\rom\`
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

### Default `"Harvest Moon Modern PC"` `Schema B` Mapping (`15` Rows / `21` Atomic Actions)

`settings.json` (`schemaVersion: 2`, `isWidescreen16By9: false` `4:3` pillarbox default) also exposes `isometricMoveMode` (`"cropGrid"` aligns `W/S/A/D` `45°` to tilled crop rows; `"screenSpace"` uses cardinal directions) and `controllerDpadMode` (`"quickActions"`, `"dpadWalkStickRun"`, or `"stickWalkDpadRun"`).

| Row | `Schema B` `actionId`(s) | KBM `[1st, 2nd, 3rd]` | Controller `[1st, 2nd, 3rd]` | Native PS1 Action |
| :---: | :--- | :--- | :--- | :--- |
| `1` | `moveUp`, `moveDown`, `moveLeft`, `moveRight` | `W/S/A/D`, `Arrows` | `Left Stick`, `D-Pad*` | `8`-way isometric / crop-grid movement |
| `2` | `primaryAttack` | `Left Click` (`1001`), `C` | `X (West)`, `RT (R2)` | `Square` (Use / Charge Tool; `LClick` confirms Title) |
| `3` | `interact` | `E`, `Space`, `Right Click` (`1002`) | `A (South)` | `Cross` (Talk, check, pick up, ship) |
| `4` | `useItem` | `Q`, `F` | `B (East)` | Pocket / pull held rucksack item (`R1` / `Circle`) |
| `5` | `secondaryAction` | `R`, `X`, `Mouse4` (`1004`) | `LT (L2)` | Eat / secondary action / put away |
| `6` | `sprint` | `LShift`, `LAlt` | `L3 (LS Click)` | Run / walk toggle parity |
| `7` | `cyclePrev`, `cycleNext` | `Wheel Up`/`[`/`1`, `Wheel Down`/`]`/`2` | `LB (L1)`, `RB (R1)` | Cycle tools / bag slots |
| `8` | `callMount` | `H` | `D-Pad Up*` | Whistle horse (`L2`) |
| `9` | `callCompanion` | `G` | `D-Pad Down*` | Whistle dog (`L1`) |
| `10` | `inventory` | `Tab`, `I`, `B` | `Y (North)` | Rucksack / Inventory (`Triangle`) |
| `11` | `journal` | `J`, `K` | `R3`, `D-Pad Right*` | Status & Farm Earnings (`Start`) |
| `12` | `map` | `M`, `N` | `View`, `Touchpad`, `D-Pad Left*` | Town & Farm Map (`Select`) |
| `13` | `pause` | `Esc`, `P` | `Menu / Start` | Pause / System menu |
| `14` | `menuConfirm`, `menuCancel` | `E`/`Enter`/`Space`, `Esc`/`RClick`/`Backspace` | `A`/`Menu`, `B` | Menu & Title `"PRESS START"` confirm / cancel |
| `15` | `quickSave`, `quickLoad` | `F5`, `F9` | Unbound | `"RST1"`+`"RSTX"` (`"OVLY"`) Quick Save / Load |

### Runtime Hotkeys
- **`F1`**: Toggle Settings & Keybinds slide-over drawer (click any row to capture a key, mouse button `1001..1007`, or gamepad button `2001..2032`).
- **`F3`**: Toggle compact live performance / frame-pacing HUD strip.
- **`F5` / `F9`**: Quick Save and Quick Load host state snapshots (`RST1+RSTX`).

## 5. Launcher Command-Line Reference (`HMBackToNatureRecomp.exe`)

Common flags for advanced users and shortcuts:
- **Media & Engine Discovery:** `--disc <path>`, `--preload-media <path>`, `--verify`, `--module <path>`, `--engine-dir <path>`, `--engines-root <path>`, `--reengine-dir <path>`, `--suite-dir <path>`, `--profile <lightweight|full|json>`, `--execution-tier <mode>`, `--jit-bringup`, `--force-zero-rwx`
- **User Storage & Override Paths:** `--data-dir <path>`, `--config <path>`, `--log-dir <path>`, `--port <1..65535>`
- **Display & Performance:** `--backend <opengl|vulkan|parallelCpu|software>`, `--scale <1..8>`, `--fps-mode <original|enhanced|lockedCap|unlocked>`, `--target-fps <hz>`, `--vsync`, `--no-vsync`, `--show-fps`
- **Automation & Diagnostics:** `--frames <n>`, `--wait`, `--tray-only`, `--dry-run`, `--open-settings`, `--enable-logs`, `-h|--help`, `-v|--version`

### Launcher Exit Codes
- `0` — Clean exit, `--verify` pass, `--help`, or `--version`
- `1` — General runtime or verification error
- `2` — Invalid command-line arguments
- `3` — Isolated data directory containment check failed
- `4` — Missing `reEngine` / `reStation` runtime, module assembly, or missing/mismatched `SLUS-01115` disc media
- `5` — `--jit-bringup` fail-fast assert telemetry exit (`0x800129E8`)
- `130` — Cancelled by user (`Ctrl+C` / `SIGINT`)

## 6. Known Notes (`v0.2.0-hf.2`) & Troubleshooting

- **First-Launch Local AOT Cache Build:** On the very first boot after verifying your disc, `reStation` compiles `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll` (and `bringup.profile.json` under `--jit-bringup`) locally from clean-room `aot-recipe.json`. Subsequent launches reuse the cached assembly automatically.
- **Disc Verification Failed (Exit `4`):** Confirm your image is the North American Redump `SLUS-01115` release (European `SLES` and Japanese `SLPS` variants have different SHA-256 digests and are unsupported). Ensure `.cue` + `.bin` stay together in the same folder inside `data\rom\`.
- **Missing Engine Runtime (Exit `4`):** Run `HMBackToNatureRecomp-Setup-v0.2.0-hf.2-win-x64.exe` again without `--skip-bootstrap`, or point `--engine-dir` / `--reengine-dir` / `--suite-dir` to an existing `reStation v0.2.x` install.
- **Corrupt User Settings:** Delete or restore your previous timestamped `.bak.json` backup from `data\config_history\`.

## 7. License & Legal

`HMBackToNature-Recomp` source code and runtime tooling are released under the **MIT License** (`LICENSE`).

**Non-Affiliation & Clean-Room Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. `HMBackToNature-Recomp` is an independent fan-made clean-room preservation project not affiliated with, sponsored by, or endorsed by Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game assets, executable code, music, textures, or PlayStation BIOS ROMs are included or distributed with this project** — users must provide their own legally obtained North American `SLUS-01115` retail copy.
