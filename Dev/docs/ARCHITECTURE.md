# HMBackToNature-Recomp — Architecture & Proving Ground Gate #2 Design

**Version:** `0.1.0` (2026-11-14) · **Engine Target:** `reStation 0.1.x` + `reEngine` · **Archetype:** `RECOMP` (`Tier A`)

## 1. Thin Module Separation (`reEngine` / `reStation` / `Tier R` / `Tier A`)
- **`reEngine` (`Zero-Daemon Router`):** Reads [`Dev/module.recomp.json`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/module.recomp.json), locates `reStation >= 0.1.0` on track `0.1.x`, and launches the slim game module with zero resident background daemons (`0 MB` idle).
- **`reStation` (`Shared PS1 Runtime & Lifter`):** Provides common PS1 CPU/GTE execution, PsyQ SDK shims, SPU ADPCM mixer, CD-XA decoder, BYO disc SHA-256 ingestion (`Foundation.Retro`), and save-state harness without game-specific logic duplication.
- **`HarvestMoonBackToNature-PlayStation` (`Tier R Corpus`):** Retains the `513`-file `D4/S4` readable C oracle, `libharvest_moon_btn_d4.a`, type headers, and standalone unpackers (`hmbtn_unpack.py`, `hmbtn_assets.py`).
- **`HMBackToNature-Recomp` (`Tier A Game Module`):** Contains only clean-room module manifests, retail SHA-256 ingestion rules, lifted/transpiled game dispatch glue (`SLUS_011.15` + `13` overlays), and deterministic verification fixtures.

## 2. Target Memory Map & Overlay Strategy (Why Gate #2 Exercises `reStation` Differently)
Unlike 3D first-person `KingsFieldRecomp` (Gate #1), *Harvest Moon: Back to Nature* (`SLUS-01115`) stresses **2D/isometric VRAM streaming, large data containers, and dual-slot co-resident MIPS overlays**:
- **Resident Image (`SLUS_011.15`):** Loaded at `0x80010000` (`pc0 = 0x80011278`, `.text 0x80011270..0x80048B10`, `323,584` B).
- **Virtual Disc Container (`A_FILE.HDT` + `A_FILE.BIN`):** `132`-byte offset table (`33` `uint32` sector-aligned byte offsets ending at `133,935,104` B) indexing `32` partitions (`0..31`) inside a single container rather than loose ISO files.
- **Dual-Slot Co-Resident Overlays (`0x800145F0`):** Slot A (`0x800B7E20`, `11` overlays including **Part 11** `.text 0x800BBC34..0x80121780`) must remain mapped when **Slot B** (`0x8012DDE8`, **Parts 15 & 30**) loads dynamically above Part 11 so farm/town core logic can call event/festival handlers seamlessly.
- **Media Pipelines:** `0x0E`-prefixed 5-table VRAM sprite packs (`Parts 14, 18, 20, 22, 24, 26`), `.TIM` UI/portraits, **Part 9** concatenated `pBAV` (`VABp`) / `pQES` (`SEQ`) music banks, and `STR/01..04.XA` (`2,336`-byte sectors).

## 3. Multi-Root Lockstep Workflow (`HMBackToNature-Recomp.code-workspace`)
Opening [`Dev/HMBackToNature-Recomp.code-workspace`](<WORKSPACE_ROOT>/Personal/HMBackToNature-Recomp/Dev/HMBackToNature-Recomp.code-workspace) mounts all five participating workspaces (`Dev`, upstream `Corpus/readable` + `Dev`, `reStation\Dev`, and `reEngine\Dev`) so additive `PATCH+1` `reStation` improvements and clean-room `HMBackToNatureRecomp.Module` work progress in lockstep without duplicating engine code.
