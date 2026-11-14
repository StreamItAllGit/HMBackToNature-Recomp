# HMBackToNature-Recomp — Interfaces, Manifests & BYO-Media Checksums

**Version:** `0.1.0` (`2026-11-14` `R1` Baseline) · **Contract Assembly:** `reStation.Contracts` (`IReStationModuleManifest`)

## 1. `Dev\module.recomp.json` Contract (`ReStationModuleManifest`)
[`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) implements `reStation.Contracts.ReStationModuleManifest` (camelCase Standard 18 JSON):
- **`moduleId`:** `"hmbacktonature-recomp"` | **`platformId`:** `"ps1"` | **`serialNumber`:** `"SLUS-01115"`
- **`engineId`:** `"reStation"` | **`engineVersion`:** `"0.1.0"` *(aligns to `"0.1.1"` at `v0.1.1` T1)* | **`compatibleEngineTrack`:** `"0.1.x"`
- **`preloadRomDir`:** `"data/rom"` *(gitignored BYO retail disc preload folder preserved across upgrades)*
- **`entryAssembly`:** `"HMBackToNatureRecomp.Module.dll"` *(standardizes to `"HMBackToNatureRecomp.recomp.dll"` + `"HMBackToNatureRecomp.Module.HMBackToNatureGameModule"` at `v0.1.1` T1 to match `reStation.Compiler` automation)* | **`defaultBootExecutable`:** `"SLUS_011.15"`
- **`defaultFramerateMode`:** `"lockedCap"`

## 2. Verified Retail `SLUS-01115` `requiredDiscChecksums`
Zero copyrighted bytes ship with this repository. `reStation` + `Foundation.Retro` validate these exact `9` retail `SLUS-01115` SHA-256 digests (`DiscChecksumEntry` & [`Dev/assets/byo_media_sha256.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/byo_media_sha256.json)):

| Relative Path | Bytes | Expected SHA-256 |
| :--- | ---: | :--- |
| `SYSTEM.CNF` | `69` | `a35823aeec31790d68e384429a7582300c73ec2ee822e7cf64cb29ec1c799ef2` |
| `SLUS_011.15` | `323,584` | `34e3b35dcd3fb1cd9a7d4813b8a9ef987915826e3d436f1908ecbe2d4fdf1444` |
| `A_FILE.HDT` | `132` | `0cae44d6bdb29e078a182d7cd9a780c21e35dc54f55eb94c2d9ea8deb20c82dd` |
| `A_FILE.BIN` | `133,935,104` | `612f9ac8279a364c2fdd19cb75e63df2e892a6f52b6f1d8081ea8560b18decd4` |
| `STR/01.XA` | `16,875,264` | `e4c2c8919c0aa0c47e5b996d797c5773705b2ee021b480a8de36607443a18a5a` |
| `STR/02.XA` | `915,712` | `a6ece81053877ad25a4afb567b7a8e80aafe4ca6dc4aefd77b40acc86487e58a` |
| `STR/03.XA` | `710,144` | `9b954b63b24febc935532e5051a083bd5b7d16bde0e50afc0cd47367a9fb1c58` |
| `STR/04.XA` | `2,597,632` | `292aedfb029ed7966c342144efa76cef86054a3a0cbbc67ddfbe1055675d3c84` |
| `license_data.dat` | `28,032` | `6f76a9947cfacfca9ccffc68953de17a1e17bc0f4e72b35b8b11938b41b174b5` |

## 3. Baseline & Gate #2 Certification Fixtures (`SaveStateFixtureSpec`)
All `Dev\tests\` unit suites remain `100%` synthetic/zero-asset; real-disc `.rss` save-state fixtures live strictly gitignored inside `Sandbox\data\fixtures\`.
- **Locked Baseline `4` Fixtures (`Dev\module.recomp.json`):**
  1. `boot_title` (`120` frames): Resident `SLUS_011.15` boot + Part 10 title loop (`allowedPixelDelta = 0` @ `1x`, `[HEARTBEAT]` frame 1, `xaDrops == 0`).
  2. `farm_turnip_field` (`180` frames): Farmstead map + tool action (`Slot A` Part 11 `.text`-scoped, `0` `InSubTickRender` guest-RAM writes).
  3. `town_dual_slot_transition` (`180` frames): Co-resident `Slot A` Part 11 + `Slot B` Part 15 indoor room swap (`0` void-edge bleed under `<= 320 px` clamp, `interp == 0`).
  4. `part9_vab_xa_audio` (`240` frames): Part 9 `pBAV`/`pQES` music + `STR/01.XA` (`2,336` B M2F2) SPU parity (`xaDrops == 0`, `audioUnderruns == 0`, `spu_start_master_fade` mute slope).
- **Expanded `10`-Fixture Gate #2 Certification Suite (`v0.4.0` $\rightarrow$ `v1.0.0` across `opengl`, `vulkan`, `parallelCpu`):** Adds `season_summer_storm_abr` (`ABR` `0..3` + `21:9` outdoor), `festival_horse_dog_race` (`Parts 21/23/24` + `480i`), `clinic_storeimage_mask_ui` (`StoreImage` + `0xe60002` + `p11_animl` checksum), `diary_dual_memcard_save` (`bu00:`/`bu10:` `BASLUS-01115-FARM0` + `McxCardType` + `"OVLY"`), `pocket_part31_and_slotb30` (`Part 31`/`Part 30` + `0x42–0x4D` DualShock + `0x5C..0xA4` neutral), and `winter_credits_endgame` (`Part 27`/`28` + `STR/03..04.XA`).

## 4. Scheduled Standard 18 `/define` Schema Gates (`Gate 1`)
- **`v0.2.0`:** Register `bringup.profile.json` structural keys (`codeSha256Hex`, `entryPc`, `codeSizeBytes`, `overlayId`, `indirectJumpTargets`), exit codes `4..6`, and `supportedEngineTracks` (`reEngine`/`reStation v0.2.0` recommended).
- **`v0.3.0`:** Lock `aspectRatioMode` (`"4:3"|"16:9"|"21:9"`, banning `widescreenMode` + non-destructive migration from `isWidescreen16By9`), `isHdTexturePackEnabled`, `texPage`, `clutSha256Hex`, `rectSha256Hex` (clean-room `<dataDir>\hdpacks\`).
- **`v0.4.0`:** Lock `isRumbleEnabled`, `padPort1Type`, `padPort2Type`, `cddaVolume`, `activeDiscIndex`, `discCount`, `supportedEngineTracks`.
- **`v2.0.0`:** Add `"recomp-achievements"` to `manifestType` + first-party `IRecompAchievementProvider` schema keys (`0` RetroAchievements calls).
