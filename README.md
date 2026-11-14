# HMBackToNature-Recomp (`v0.1.0`)

- **Active Version:** `v0.1.0` (`R1 -> R3`, Goal Major: `v1.0.0`)
- **Lifecycle State:** `active` ([`active.state`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/active.state))
- **Target Architecture:** C# / `.NET 10.0` SLIM `.recomp` Game Module running on [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) + [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) (`0.1.x`)
- **Ecosystem Role:** **`reStation v1.0.0` Proving Ground Gate #2** — 2D/isometric farm simulation, `A_FILE.BIN` dual-slot overlay swapping (`Slot A 0x800B7E20` + `Slot B 0x8012DDE8`), Part 9 `VAB`/`SEQ` + `STR/*.XA` streaming counterpart to 3D [`KingsFieldRecomp`](<WORKSPACE_ROOT>/Personal/KingsFieldRecomp/README.md) (Gate #1)
- **Upstream Research Corpus (`Tier R`):** [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md) (`D4 / S4` verified, `513/513` ELF32 MIPS objects, `8/8` LP32 host parity)
- **Target Release:** *Harvest Moon: Back to Nature* (PlayStation, North American **`SLUS-01115`** only)
- **Logo Assets:** [`Dev\assets\HMBackToNature-Recomp.svg`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.svg) | [`HMBackToNature-Recomp.png`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.png) | [`HMBackToNature-Recomp.ico`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/assets/HMBackToNature-Recomp.ico)

---

## 1. What It Is & Clean-Room Guarantee
`HMBackToNature-Recomp` is the clean-room native PC static recompilation module for *Harvest Moon: Back to Nature* (`SLUS-01115`), keeping engine infrastructure zero-duplicated inside [`reStation`](<WORKSPACE_ROOT>/Personal/reStation/README.md) + [`reEngine`](<WORKSPACE_ROOT>/Personal/reEngine/README.md) and reverse-engineering artifacts confined to [`HarvestMoonBackToNature-PlayStation`](<WORKSPACE_ROOT>/Research/HarvestMoonBackToNature-PlayStation/README.md).

**Strict Clean-Room Rule:** This repository bundles **zero** Natsume/Victor/Marvelous/Sony copyrighted binaries, `A_FILE.BIN`, `.TIM`/`.VAB`/`.XA` assets, PS1 BIOS ROMs, or external codebases (`[redacted-external-decomp]/[redacted-external-decomp]` and `HMBTN-[redacted-external-decomp]` strictly off-limits). Before execution, `reStation` verifies user-supplied retail `SLUS-01115` media in gitignored **`data\rom\`** (or `--disc <path>`) against the SHA-256 digests in [`Dev\module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json).

---

## 2. Planned Launch & Sandbox Contract (`reEngine` + `reStation`)
```powershell
cd <WORKSPACE_ROOT>\Personal\HMBackToNature-Recomp\Sandbox
reEngine.exe --module ..\Dev\module.recomp.json --test-mode --data-dir .\data --log-dir .\logs
```
- **Gitignored Preload Directory:** `data\rom\` (`Sandbox\data\rom\`, `Builds\v<Ver>\data\rom\`, `<INSTALL_ROOT>\HMBackToNature-Recomp\data\rom\`), preserved across installer upgrades.
- **5-Root Multi-Repo Workspace:** [`Dev\HMBackToNature-Recomp.code-workspace`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/HMBackToNature-Recomp.code-workspace) mounts `Dev`, upstream `Corpus/readable` + `Dev`, `reStation\Dev`, and `reEngine\Dev` together for lockstep lifting and host verification.

---

## 3. Root Docs & Manual Shelf (`Dev\docs\`)
- **Feature Inventory:** [`FEATURES.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/FEATURES.md) | **Roadmap:** [`ROADMAP.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/ROADMAP.md) | **Changelog:** [`CHANGELOG.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/CHANGELOG.md)
- [`Dev\docs\ARCHITECTURE.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/ARCHITECTURE.md) — Slim `reStation` module topology, `A_FILE` + Slot A/B memory layout, and lockstep Gate #2 contract
- [`Dev\docs\INTERFACES.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/INTERFACES.md) — `ReStationModuleManifest` (`Dev\module.recomp.json`), retail SHA-256 table, `byo_media_sha256.json`, and fixture IDs
- [`Dev\docs\USER_GUIDE.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/USER_GUIDE.md) — End-user BYO `SLUS-01115` media placement (`data\rom\` / `--disc`), upgrade preservation, and future runtime controls
- [`Dev\docs\OPERATIONS.md`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/docs/OPERATIONS.md) — Tier A scaffold audit, upstream R1/D4 checks, `.7z` archival, and release gating
