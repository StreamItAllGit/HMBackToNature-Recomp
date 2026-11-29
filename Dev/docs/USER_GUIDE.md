# MeadowValley BackToEarth (SlateOne) 04 Recomp — User Guide

**Current Release:** `v0.5.0` (`Enhanced RC` on `reSlate v0.4.0` + `reEngine v0.7.0`) | **Target Retail Copy:** North American `SLUS-01115`

> [!NOTE]
> **Beta (Pre-1.0) & Pure Simulation Guarantee:** Pre-1.0 releases in the `0.x` line focus on bringing the native recompilation to rock-solid completeness. Gameplay remains **100% Pure Simulation + Presentation Modernization** — stamina consumption, game clock speed, rucksack limits, shipping values, RNG behavior, and unshipped multiplayer remain untouched. Non-USA editions (`SLPS`, `SLES`) and the separate `SLPS-03059` title are unsupported for `v1.0.0`. Zero retail game files, assets, textures, system BIOS dumps, or third-party achievement clients are included.

---

## 1. Milestone Trajectory (`v0.1.0` -> `v2.0.0`)

| Milestone | Status | User-Visible Outcome |
| :--- | :---: | :--- |
| `v0.1.0` | Done | Clean-room project workspace, SHA-256 disc verification gate, and branded icon suite. |
| `v0.1.1` | Done | First verified `SLUS-01115` Title Screen boot, `A_FILE` overlays, audio bridge, launcher, and setup installer. |
| `v0.2.0-hf.2` | Done | Clean-room zero-generated-C# package with local `<dataDir>\cache\` native compilation, `21`-action modern PC controls (`"PRESS START"` confirm, crop-grid mode), `4:3` default framing, and offline suite discovery. |
| `v0.3.0` | Done | Upgrades onto `reSlate v0.3.0`, fixes `Continue` memory card loop + doubled menu input (`Esc` conflict resolved), preserves existing saves/settings into `data\config\settings.json` and `data\memcards\`, optimizes `.text`-only AOT overlays + `0x8002C5B8`, adds live `F1 -> Controls` options + standalone `Portable.zip`, and prepares public release repositories. |
| `v0.3.1` | Done | Adds suite-first Setup path resolution, Wizard folder auto-sorting with two-way Companion `reEngine` sync, automatic misnested `v0.3.0` self-healing & `--confirm-legacy-cleanup`, `reSlate v0.3.0-hf.1` hotfix discovery, authentic `30 Hz` (`VSync(2)`) cadence with locked `60 Hz` (`44.1 kHz`) audio, and Title `PRESS START -> Menu` release protection. |
| `v0.3.2` | Done | Bundles `reSlate v0.3.0-hf.2` with `< 64`-cycle VBlank crash protection, accurate `30 FPS` decimation & inter-VBlank `120–240+/Max` OpenGL presentation (`60 Hz` SPU lock), async memory-card diary loading after quick-saves, all-tier controller + `LT`/`RT` rebinding (`Global 1:1`, `Game 1:1`, `Modern PC`, `0` clearability), unified Menu D-Pad + Left Stick navigation (`D-Pad Left` fixed), and isolated Free-Roam D-Pad quick-actions vs custom bindings. |
| `v0.3.3` | Done | Bundles `reSlate v0.3.0-hf.3` fixing opening-cutscene XA minute-rollover seek loops (`CdlGetlocP`), preserving live OpenGL VRAM across `F5`/`F9` QuickSave/QuickLoad & renderer switches, aligning `VSync` snapshot `Pc`, and locking overlay AOT verification strictly to `.text`. |
| `v0.3.4` | Done | Bundles `reSlate v0.3.2` + `reEngine v0.5.0` fixing BIOS `A0:0x1A` `strncpy` for in-game diary `.mcr` saves (`BASLUS-01115-FARM0..3`), cuts warm restarts under `3s`, and verifies bedside diary save/reload across restarts. |
| `v0.4.0` | Done | Upgrades onto `reSlate v0.3.3`, adds live-switchable `Vulkan` and `ParallelCpu` renderers, Smart Isometric `16:9`/`21:9` framing (`320 px` indoor clamp + `4:3` HUD pin), `60–240+ Hz` camera and actor smoothing (`480i`-guarded), audio-safe `Fast-Forward` (`F6`), `Cutscene Skip` (`F7`), and `<dataDir>\hdpacks\` HD textures with `p11_animl` shielding. |
| `v0.5.0` | **Current Release (Enhanced RC)** | Upgrades onto `Foundation v0.6.0`, `reEngine v0.7.0`, and `reSlate v0.4.0`; migrates Setup to pure Win32 offline dialogs, certifies `100%` pure-static `14/14` execution (`isPureStaticReady`) + `4`-scene trace parity, adds `360°` analog stick radial deadzone + zero-RAM DualShock rumble, isolates Dual-Slot `.mcr`/`.rst` saves via `--save-dir`, wires `--open` / `uStation` launch flags, and passes `131/131` tests + `10`-scene tri-backend certification. |
| `v1.0.0` | Next Active Milestone | Confirmed Gold (`win-x64`) following a complete human-verified Year-1 through Year-3 playthrough. |
| `v2.0.0` | Planned | Portable saves across `10` platforms plus clean-room first-party achievement tracking. |

---

## 2. Installation & First-Time Setup

### Current Setup & Portable Bundle (`v0.5.0`)
1. Run the pure Win32 offline installer `MeadowValley-BackToEarth-SlateOne-04-Setup-v0.5.0-win-x64.exe` OR extract standalone `MeadowValley-BackToEarth-SlateOne-04-v0.5.0-win-x64-Portable.zip`.
   - **Suite-First Install Path & Auto-Sort:** Setup checks existing `reEngine` / game installations first (upgrading `reSlate 0.3.x` / `0.4.x` suites cleanly to `v0.4.0`) and defaults cleanly to `%LOCALAPPDATA%\Programs\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04\` (with Companion `reEngine` at `%LOCALAPPDATA%\Programs\StreamItAll\reEngine`). Picking any general folder in the interactive Setup Wizard (for example `<chosen>\Games`) automatically organizes your install under `<chosen>\StreamItAll\reEngine\games\MeadowValley-BackToEarth-SlateOne-04` and keeps the **Companion reEngine Directory** synchronized two ways. Standalone CLI `--install-dir` paths remain supported.
   - **Automatic `v0.3.0` Recovery:** If an earlier `v0.3.0` build installed into a misnested `engines\...` path, Setup redirects to `<reEngineRoot>\games\MeadowValley-BackToEarth-SlateOne-04\`, repairs your saved install-base preference, migrates your `data\rom\`, `saves\`, `memcards\`, and `config\` files safely, and prompts before cleaning old binaries from the misnested folder (pass `--confirm-legacy-cleanup` when automating with `--silent`).
   - **Zero Background Services:** Uses `AllowAutoStart = false` (no Windows startup entries or persistent background daemons).
   - **Your Data Stays Safe:** `data\rom\`, `data\memcards\`, `data\config\`, `data\hdpacks\`, and legacy `saves\` are automatically preserved across upgrades and standard `--uninstall` runs unless `--purge-data` is passed. Legacy `.mcr` memory cards, `.rst` quick-saves, and settings migrate automatically (including into custom `--save-dir` folders inside `<dataDir>`) without deleting your originals.
2. Place your own clean North American `SLUS-01115` disc image inside `data\rom\`.
3. Verify your media once and launch:
   ```powershell
   .\MeadowValley-BackToEarth-SlateOne-04.exe --verify
   .\MeadowValley-BackToEarth-SlateOne-04.exe
   ```

### Setup Installer Flags
- `--install-dir <path>` / `--dir <path>`: Choose a custom install destination.
- `--profile <lightweight|full>`: Select installer runtime bundle profile.
- `--confirm-legacy-cleanup`: Allow silent removal of non-user application binaries from an older/misnested install after migrating user data (`--migrate-legacy` or automatic misnested recovery).
- `--silent`, `--verify`, `--uninstall` *(optional `--purge-data`)*, `--dry-run`, `--data-dir`, `--log-dir`, `--config`, `--reengine-dir`, `--suite-dir`, `--engine-dir`, `--skip-bootstrap`, `-h|--help`, `-v|--version`.

---

## 3. Bring-Your-Own Retail Disc (`data\rom\`) & File Verification

Place a clean Redump-verified North American `SLUS-01115` single-track Mode 2/2352 disc image (`.cue`+`.bin`, `.chd`, or `.iso`) inside `data\rom\` (subdirectories are scanned automatically in `.cue > .chd > .iso > .bin > .img` priority, or pass `--disc <path>`):

| Disc Entry | Expected Bytes | Required | Purpose |
| :--- | ---: | :---: | :--- |
| `SYSTEM.CNF` | `69` | Yes | Boot configuration (`SLUS_011.15`) |
| `SLUS_011.15` | `323,584` | Yes | Resident game executable |
| `A_FILE.HDT` | `132` | Yes | `33`-offset virtual container header (`32` partitions) |
| `A_FILE.BIN` | `133,935,104` | Yes | Virtual archive containing overlays, sprites, and soundbanks |
| `STR/01.XA` – `STR/04.XA` | `16.8 MB` / `915 KB` / `710 KB` / `2.6 MB` | Yes | Streaming ADPCM audio banks (`01.XA`–`04.XA`) |
| `license_data.dat` | `28,032` | Optional | System Area sectors `0..11` (verified whenever present) |

> **HD Texture Packs (`v0.4.0+`):** Drop optional user-supplied PNG texture packs into `<dataDir>\hdpacks\` (named `<clutSha256Hex>_<rectSha256Hex>.png` or indexed via `hdpack.manifest.json`) and toggle **HD Texture Packs** inside `F1 -> Video` (or launch with `--hd-packs on`). Dynamic character/portrait uploads (`p11_animl`) are shielded automatically so animations never flicker, and zero copyrighted textures are ever bundled.

---

## 4. Controls, In-Game Settings Drawer & Hotkeys

Press **`F1`** anytime in game to open the **Settings & Keybinds** drawer (`data\config\settings.json`; timestamped backups kept in `config_history\`).
- **Video Tab (`v0.4.0`):** Switch live between **`OpenGL`**, **`Vulkan`**, **`ParallelCpu`** (bit-exact multi-core CPU renderer), and **`Software`**; select **`Original (60/30)`** or **`Enhanced FPS`** (`60`, `120`, `144`, `240`, `Max` with **`VSync`** off for `60–240+ Hz` camera, farmer, animal, and NPC smoothing); choose **`Aspect Ratio`** (`Native PAR`, `4:3`, `16:9`, `21:9`), **`Indoor Room Clamp`** (`256–640 px`, default `320 px` so compact interiors stay `4:3` with zero side void bleed), **`Pin HUD to 4:3`**, **`480i Smooth Guard`**, and **`HD Texture Packs`**.
- **System Tab & QoL (`v0.4.0`):** Toggle audio-safe **`Fast-Forward`** (`2x–4x`, **`F6`**) without breaking `60 Hz` XA streaming, or trigger **`Cutscene Skip`** (**`F7`**) to jump past splash/intro screens and event cutscenes safely while protecting free-roam gameplay, diary/memory card menus, and Title Menu Select.
- **Controls, Analog Deadzone & Rumble (`3` Tiers, `v0.5.0`):** All three keybind tiers — `Game Modern PC` (`perGameModern`, default contextual PC profile), `Game 1:1` (`perGameController`), and `Global 1:1` (`globalController`) — support keyboard/mouse and controller button/trigger (`LT`/`RT`) rebinding (`Right-Click` on an idle slot or `Delete`/`Backspace` while listening clears any optional/controller slot cleanly to unbound). In the **Controls** tab, switch **`Isometric Movement`** (`Crop Grid` aligns WASD `45°` to tilled rows; `Screen Space` uses cardinal directions), **`Controller D-Pad Mode`** (`Quick Actions`, `D-Pad Walk`, or `Stick Walk`), **`Stick Deadzone`** (`10%–25%` inner radial deadzone, default `15%`), and **`Stick Outer Cap`** (`85%–100%` outer saturation, default `95%`). DualShock haptic rumble (`isRumbleEnabled`, `--rumble` / `--no-rumble`) runs read-only at frame boundaries without mutating game memory.

| Row | Action ID(s) | Keyboard / Mouse (`[1st, 2nd, 3rd]`) | Controller (`Default`*) | Function |
| :---: | :--- | :--- | :--- | :--- |
| `1` | `moveUp`, `moveDown`, `moveLeft`, `moveRight` | `W/S/A/D`, `Arrows` | `D-Pad Up..Right` *(Menus also accept `Left Stick`)* | `8`-way movement |
| `2` | `primaryAttack` | `Left Click`, `C` | `X (West)`, `RT (R2)` | Use / charge tool (`LClick` confirms Title) |
| `3` | `interact` | `E`, `Space`, `Right Click` | `A (South)` | Talk, pick up, inspect, ship |
| `4` | `useItem` | `Q`, `F` | `B (East)` | Hold / stow item from rucksack |
| `5` | `secondaryAction` | `R`, `X`, `Mouse4` | `LT (L2)` | Eat / secondary action |
| `6` | `sprint` | `LShift`, `LAlt` | `L3 (LS Click)` | Run / walk toggle |
| `7` | `cyclePrev`, `cycleNext` | `Wheel Up`/`[`/`1`, `Wheel Down`/`]`/`2` | `LB (L1)`, `RB (R1)` | Cycle equipped tools or items |
| `8` | `callMount` | `H` | Unbound *(`D-Pad Up` in `Quick Actions`)* | Whistle for horse |
| `9` | `callCompanion` | `G` | Unbound *(`D-Pad Down` in `Quick Actions`)* | Whistle for dog |
| `10` | `inventory` | `Tab`, `I`, `B` | `Y (North)` | Open rucksack |
| `11` | `journal` | `J`, `K` | `R3` *(`D-Pad Right` in `Quick Actions`)* | Open earnings / status journal |
| `12` | `map` | `M`, `N` | `View`, `Touchpad` *(`D-Pad Left` in `Quick Actions`)* | Open town & farm map |
| `13` | `pause` | `Esc`, `P` | `Menu / Start` | System / pause menu |
| `14` | `menuConfirm`, `menuCancel` | `E`/`Enter`/`Space`, `RClick`/`Backspace` | `A`/`Menu`, `B` | Menu & Title confirm / cancel (`Esc` stays dedicated to `pause`) |
| `15` | `quickSave`, `quickLoad` | `F5`, `F9` | Unbound | Quick Save / Quick Load host snapshots |

**Hotkeys:** **`F1`** Toggle Settings & Keybinds Drawer · **`F3`** Toggle Frame-Pacing HUD · **`F5` / `F9`** Quick Save / Load · **`F6`** Toggle Fast-Forward (`2x–4x`) · **`F7`** Skip Active Intro / Event Cutscene.

> **Menu & Free-Roam D-Pad Behavior (`*`):** Inside all Menus (Title Screen, Name Entry, Diary, Rucksack, Shops, Dialogue), **both D-Pad and Left Stick always navigate cursors cleanly** regardless of your `Controller D-Pad Mode` or custom `Modern PC` rebindings. During Free-Roam gameplay, `Quick Actions` maps unclaimed D-Pad buttons to Horse/Dog/Map/Status while `D-Pad Walk` and `Stick Walk` map unclaimed D-Pad buttons to cardinal movement; rebinding any D-Pad button to a custom non-move action cleanly yields that D-Pad direction so actions never collide. Pressing or clicking `PRESS START` requires releasing the click or button before `New Game` / `Continue` selection can confirm, while gameplay and audio stay locked to `60 Hz` (`44.1 kHz`) SPU output even when display FPS runs at `30` or `120–240+/Max`.

---

## 5. Launcher Command-Line Flags & Exit Codes

- **Common Flags:** `--disc`, `--open`, `--preload-media`, `--verify`, `--doctor`, `--module`, `--engine-dir`, `--engines-root`, `--reengine-dir`, `--suite-dir`, `--profile`, `--execution-tier`, `--jit-bringup`, `--force-zero-rwx`, `--promote-profile`, `--require-pure-static`, `--data-dir`, `--config`, `--log-dir`, `--save-dir`, `--backend`, `--require-backend`, `--audio-driver`, `--aspect-mode`, `--overscan`, `--fullscreen`, `--window`, `--fast-forward`, `--hd-packs`, `--rumble`, `--no-rumble`, `--cdda-volume`, `--pad1-type`, `--pad2-type`, `--scale`, `--fps-mode`, `--target-fps`, `--vsync`, `--no-vsync`, `--frames`, `--wait`, `--tray-only`, `--dry-run`, `--open-settings`, `--enable-logs`, `--show-fps`, `-h|--help`, `-v|--version`.
- **Exit Codes:** `0` Success / Help / Version · `1` Runtime fault · `2` Bad CLI usage / disallowed `Release` automation flag · `3` Containment check failed · `4` Missing engine/module or disc mismatch · `5` `--jit-bringup` fail-fast exit · `6` Unavailable `--require-backend` · `130` Cancelled (`SIGINT`).

---

## 6. Troubleshooting & Support

- **First-Launch Cache Compile:** On the very first boot after verifying your disc, `reSlate` compiles your local `<dataDir>\cache\` native library automatically (`0x8002C5B8` included with zero boot fallbacks, and `.text`-only overlay SHA checks); later boots reuse it.
- **Disc Verification Failed (Exit `4`):** Verify you are supplying North American `SLUS-01115` (non-USA discs have different digests) and keep `.cue` + `.bin` files together inside `data\rom\`.
- **Missing Engine Runtime / Backend Unavailable (Exit `4` / `6`):** Re-run the Setup installer without `--skip-bootstrap`, or pass `--engine-dir` / `--reengine-dir` pointing to a matching `reSlate 0.4.x` (`v0.4.0`) installation (automatically upgrades older `0.3.x`/`0.4.x` suites to `v0.4.0`). If `--require-backend vulkan` returns Exit `6`, update your GPU Vulkan driver or omit `--require-backend` to fall back cleanly to `OpenGL 3.3` or `ParallelCpu`.
- **Corrupt Config File:** Check `data\config_history\` for your most recent `.bak.json` backup.

---

## 7. License & Legal

Source code, clean-room tooling, launcher, and installer scripts in this project are released under the **MIT License**.

**Non-Affiliation & Clean-Room Notice:** *Harvest Moon* and *Harvest Moon: Back to Nature* are registered trademarks of Natsume Inc. and Marvelous Inc. (formerly Victor Interactive Software), and *PlayStation* is a registered trademark of Sony Interactive Entertainment Inc. This project is an independent clean-room fan preservation effort and is not affiliated with, sponsored by, endorsed by, or connected to Natsume Inc., Marvelous Inc., or Sony Interactive Entertainment Inc. **Zero copyrighted game assets, executable code, music, textures, or PlayStation BIOS files are included or distributed** — users must provide their own legally obtained North American `SLUS-01115` retail copy.
