# Architecture Deep-Dive — `v0.2.0` / `v0.2.0-hf.2` Local AOT Pipeline, Collectible Overlays & `Schema B` Controls

- **Parent Document:** [`../ARCHITECTURE.md`](ARCHITECTURE.md)
- **Contract Reference:** [`../INTERFACES.md`](INTERFACES.md)
- **Version:** `0.2.0-hf.2` (`2026-11-15`)

---

## 1. Zero-`*.g.cs` Clean-Room Distribution & Local `<dataDir>\cache\` AOT

1. **Packaged Payload (`HMBackToNatureRecomp.recomp`):**
   - Ships strictly clean-room assemblies (`HMBackToNatureRecomp.recomp.dll`), `module.recomp.json`, and `aot-recipe.json` (`14` module descriptors covering `Slus01115` + `13` `A_FILE` overlays).
   - Both the Launcher pre-flight check (`LauncherContainmentAndModule`) and test suite (`ArchitectureAndHygieneTests`) reject any `.g.cs`, `*Generated.dll`, or retail ISO/disc files.
2. **Cold vs. Warm Launch on the Player PC:**
   - **Media Check:** Discovers `SLUS-01115` media recursively under `<dataDir>\rom\` (or app-local `data\rom\`) and verifies `byo_media_sha256.json` hashes locally.
   - **Cold Compile:** When `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\hmbacktonature-recomp.Generated.dll` is absent or fails fingerprint match, `reStation v0.2.7` + `AotCacheManager` lift `SLUS_011.15` (`loadAddress = 0x80010000`, `textSizeBytes = 0x4E800` / `0x80010000`–`0x8005E800`, `1,682` entries across `0x80011270..0x80048AE4`) and the `13` overlay regions using `aot-recipe.json` and cache the compiled assembly (plus `bringup.profile.json` under `--jit-bringup`) locally in gitignored `<dataDir>\cache\hmbacktonature-recomp\<cacheKey>\`.
   - **Collectible Assembly Unloading:** Overlay slots load through collectible `AssemblyLoadContext` instances verified by `WeakReference` collection tests (`AotRecipeAndCacheTests`) so repeated `Part 11` <-> `Part 15`/`Part 30` overlay transitions leak zero native/managed heaps.

---

## 2. `Schema B` Input Pipeline & `"PRESS START"` Bridge

[`Slus01115InputProfile`](../src/HMBackToNatureRecomp.Module/Input/Slus01115InputProfile.cs) declares `21` atomic `actionId`s organized across `15` UI rows (`Settings -> Keybinds`) with `<= 3`-slot arrays (`[1st, 2nd, 3rd]`) supporting keyboard (`4..511`), mouse/wheel (`1001..1007`), and normalized gamepad tokens (`2001..2032`).

- **Title `"PRESS START"` Bridge (`SplashOverlayId = 0x01U` / `TitleOverlayId = 0x0DU`):** While `!IsGameplayContextActive(cpu)`, `Slus01115NativeActionHook` maps `menuConfirm` / `primaryAttack` (`E`, `Enter`, `Space`, `LClick` `1001`, `A (South)`, `Menu / Start`) onto PS1 `Start` (`0x0800`) across `0x01U` and `0x0DU` phases `2`/`6`/`0x1D` (`0x800B8698`) so boot advances cleanly across `0x8005E874` into farm gameplay (`OVL_part11_id06`, phase `7` -> `Cross`).
- **Crop-Grid Isometric Mode (`isometricMoveMode`):**
  - `"cropGrid"` (default): rotates `W/S/A/D` by `45°` to align with isometric farm rows (`W` -> `Up+Right`, `S` -> `Down+Left`, `A` -> `Up+Left`, `D` -> `Down+Right`) while analog sticks preserve `360°` screen-space vectors.
  - `"screenSpace"`: maps `W/S/A/D` to raw cardinal D-Pad bits.
- **Controller D-Pad Mode (`controllerDpadMode`):**
  - `"quickActions"` (default): `D-Pad Up` -> Whistle Horse (`L2`), `D-Pad Down` -> Whistle Dog (`L1`), `D-Pad Right` -> Status/Earnings (`Start`), `D-Pad Left` -> Map (`Select`).
  - `"dpadWalkStickRun"` / `"stickWalkDpadRun"`: controls walk/run `Circle` (`0x2000`) chord behavior between Left Stick and D-Pad.
- **4:3 Default Presentation:** [`SettingsMigrator`](../src/HMBackToNatureRecomp.Module/Settings/SettingsMigrator.cs) migrates legacy `schemaVersion: 1` settings to `schemaVersion: 2`, flipping `isWidescreen16By9` default to `false` (`4:3` pillarbox) and normalizing legacy inputs safely.
