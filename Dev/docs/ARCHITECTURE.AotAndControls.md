# Architecture Deep-Dive — `v0.3.0` Local AOT Pipeline, `.text`-Scoped Collectible Overlays & `Schema B` Controls

- **Parent Document:** [`../ARCHITECTURE.md`](ARCHITECTURE.md)
- **Contract Reference:** [`../INTERFACES.md`](INTERFACES.md)
- **Version:** `0.3.0` (`2026-11-18`)

---

## 1. Zero-`*.g.cs` Clean-Room Distribution & Local `<dataDir>\cache\` AOT

1. **Packaged Payload (`MeadowValley-BackToEarth-SlateOne-04.recomp`):**
   - Ships strictly clean-room assemblies (`MeadowValley-BackToEarth-SlateOne-04.recomp.dll`), byte-identical `module.recomp.json`, and `aot-recipe.json` (`14` module descriptors, `4,334` unique entry addresses including explicit resident seed `0x8002C5B8`, derived from `MeadowValley-BackToEarth-SlateOne-04.decomp` `v0.2.1`).
   - Both the Launcher pre-flight check (`LauncherContainmentAndModule`) and test suite (`ArchitectureAndHygieneTests`) reject any `.g.cs`, `*Generated.dll`, or retail ISO/disc files.
2. **Cold vs. Warm Launch on the Player PC & `.text`-Scoped Overlays:**
   - **Media Check & Non-Destructive Save/Settings Migration:** Discovers `SLUS-01115` media recursively under `<dataDir>\rom\`, verifies `byo_media_sha256.json` locally, migrates legacy `<dataDir>\settings.json` -> `<dataDir>\config\settings.json`, and copies legacy `.mcr`/`.rst` files via [`SaveMigrationHelper`](../src/HMBackToNatureRecomp.Module/Saves/SaveMigrationHelper.cs) into `data\memcards\memcard_meadowvalley-backtoearth-slateone-04_slot{1,2}.mcr` and `data\saves\` without altering originals.
   - **Cold Compile & `TextScopedOverlayModuleAdapter`:** When `<dataDir>\cache\meadowvalley-backtoearth-slateone-04\<cacheKey>\meadowvalley-backtoearth-slateone-04.Generated.dll` is absent or stale, `reSlate v0.3.0` + `AotCacheManager` compile locally using `aot-recipe.json`. Overlay slots wrap in [`TextScopedOverlayModuleAdapter`](../src/HMBackToNatureRecomp.Module/Adapters/TextScopedOverlayModuleAdapter.cs) (`IOverlayRecompModule, IRecompCompiledEntryLookup`) so `PsxCpu.IsOverlayRamMatch` hashes strictly immutable `.text` bytes (`Part 11` `0x800BBC34` `416,588` B, `Part 27` `0x800B7EEC` `11,636` B), preventing mutable `.data`/`.bss` writes from thrashing AOT.
   - **Collectible Assembly Unloading:** Overlay slots load through collectible `AssemblyLoadContext` instances verified by `WeakReference` collection tests (`AotRecipeAndCacheTests`) across `Part 11` <-> `Part 15`/`Part 30` transitions.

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
