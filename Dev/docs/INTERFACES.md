# HMBackToNature-Recomp — Interfaces, Manifests & BYO-Media Checksums

**Version:** `0.1.0` (2026-11-14) · **Contract Assembly:** `reStation.Contracts` (`IReStationModuleManifest`)

## 1. `Dev\module.recomp.json` Contract (`ReStationModuleManifest`)
[`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json) implements `reStation.Contracts.ReStationModuleManifest` (camelCase Standard 18 JSON):
- **`moduleId`:** `"hmbacktonature-recomp"` | **`platformId`:** `"ps1"` | **`serialNumber`:** `"SLUS-01115"`
- **`engineId`:** `"reStation"` | **`engineVersion`:** `"0.1.0"` | **`compatibleEngineTrack`:** `"0.1.x"`
- **`preloadRomDir`:** `"data/rom"` (gitignored BYO retail disc preload folder preserved across upgrades)
- **`entryAssembly`:** `"HMBackToNatureRecomp.Module.dll"` | **`defaultBootExecutable`:** `"SLUS_011.15"`
- **`moduleTypeName`:** `"HMBackToNatureRecomp.HMBackToNatureGameModule"` | **`defaultFramerateMode`:** `"lockedCap"`

## 2. Verified Retail `SLUS-01115` `requiredDiscChecksums`
Zero copyrighted bytes ship with this repository. `reStation` + `Foundation.Retro` validate these exact retail `SLUS-01115` SHA-256 digests (`DiscChecksumEntry` & [`Dev/assets/byo_media_sha256.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/byo_media_sha256.json)):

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

## 3. Planned Deterministic Save-State Fixtures (`SaveStateFixtureSpec`)
- `boot_title` (`120` frames): Resident `SLUS_011.15` boot + Part 10 title loop (`allowedPixelDelta = 0`).
- `farm_turnip_field` (`180` frames): Farmstead map + tool action (`Slot A` Part 11).
- `town_dual_slot_transition` (`180` frames): Co-resident `Slot A` Part 11 + `Slot B` Part 15 indoor room swap.
- `part9_vab_xa_audio` (`240` frames): Part 9 `pBAV`/`pQES` music + `STR/01.XA` SPU parity.
