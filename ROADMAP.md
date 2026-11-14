# Roadmap — HMBackToNature-Recomp

> **Role in Ecosystem:** [`reStation v1.0.0`](<WORKSPACE_ROOT>/Personal/reStation/ROADMAP.md) **Proving Ground Gate #2**, validating clean-room PS1 2D/isometric sprite pipelines, `A_FILE.BIN` dual-slot co-resident overlays, and `VAB`/`SEQ`/`XA` streaming alongside 3D [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/ROADMAP.md) (Gate #1).

## Sequential Version Horizon (`0.1.0` -> `2.0.0`)

| Version | Tier Gate | Milestone Focus | Key Exit Criteria |
| :--- | :---: | :--- | :--- |
| **`v0.1.0`** *(Active)* | **`R1`** | Tier A Scaffold, Contracts & Workspace | 6-folder audit `PASS`, `module.recomp.json` valid against `ReStationModuleManifest`, `byo_media_sha256.json`, `.svg`/`.png`/`.ico`, 5-root workspace |
| **`v0.2.0`** | **`R2`** | `A_FILE` Loader & Dual-Slot Boot Parity | `data\rom\` / `--disc` SHA-256 verification of all `9` retail files, `hm_cd_init_afile_system`, Slot A/B overlay mapper, `boot_title` fixture passing |
| **`v0.3.0`** | **`R2+`** | `2,575`-Fn Lift, Sprite Packs & Audio | Resident + `13` overlays lifted into `HMBackToNatureRecomp.Module`, Part 11 + Part 15/30 co-residency, `0x0E` sprite VRAM & Part 9 `VAB`/`SEQ` + `STR/*.XA` mixers |
| **`v0.4.0`** | **`R3`** | Full Playable Parity & Multi-Scene Fixtures | End-to-end farm, livestock, dialogue, calendar/save-state flow passing `4/4` deterministic frame + audio SHA-256 fixtures (`allowedPixelDelta = 0`) |
| **`v1.0.0`** *(Goal Major)* | **`R3 / Gold`** | **`reStation v1.0.0` Gate #2 Sign-Off** | Signed `win-x64` `.recomp` bundle resolved via `reEngine` + `reStation v1.0.0`, clean `@dean` Gate 2 + `@inspecter` live `Sandbox\` pass |
| **`v2.0.0`** | **`R4 / R5`** | Multi-Platform & First-Party Achievements | `10`-platform parity, `.snowpak` custom asset packs, and local First-Party `.recomp` Achievements (zero RetroAchievements calls) |
