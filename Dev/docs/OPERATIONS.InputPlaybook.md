# Operations Playbook — Timed Input Storyboards & Control Memory (`HMBackToNature-Recomp`)

Companion flat Manual Shelf playbook ([Standard 02 §4.10–§4.11](../../../_DevBible/02_UNIT_TESTING.md), [Standard 16 §3.5](../../../_DevBible/16_PROJECT_DOCUMENTATION.md)) capturing calibrated input mechanics, coordinate axes, hold minimums, and proven Timed Input Storyboards for `MeadowValley-BackToEarth-SlateOne-04`.

---

## 1. Farmhouse Coordinate & Screen-to-World Axis Mapping

Harvest Moon: Back to Nature renders the farmhouse (`ov = 0x0E, map = 2`) at a 45-degree isometric camera angle where world coordinates `(X, Z)` are tracked at PS1 RAM `0x80071B00` (word `0` = `X`, word `2` = `Z`):

| Virtual `lstick` Input (`pad:lstick:ax,ay:hold:F`) | Screen Visual Direction | Measured World Delta `(X, Z)` | Notes |
| :--- | :--- | :--- | :--- |
| `+0.75, +0.65` | Down-Right | `dX > 0`, `dZ ~ 0` | Steps right of spawn (`+50 -> +420`) to clear the octagon table. |
| `-0.75, +0.65` | Down-Left | `dX ~ 0`, `dZ < 0` | Walks down past table/stool (`+451 -> -800`) into the open bottom aisle. |
| `-0.75, -0.65` | Up-Left (parallel to floor planks) | `dX < 0`, `dZ ~ 0` (`~ -25 units/frame`) | Walks straight down plank aisle (`+420 -> -620` along `Z=-800`, and `-620 -> -1180` along `Z=-350`) toward bed/diary wall. |
| `+0.75, -0.65` | Up-Right (parallel to bed head / back wall) | `dX ~ 0`, `dZ > 0` (`~ +31 units/frame`) | Steps out from beside the bed edge (`-801 -> -363` at `hold:14..16`) into the open nightstand aisle. |
| `-0.95, -0.40` / `+0.95, +0.40` | Left / Right lateral step | Mixed `X / Z` | Verified for pre-/post-QuickLoad displacement checks (`live_e2e_helpers.ps1`). |

---

## 2. Menu & Cursor Behavior Memory

1. **Title Screen (`ov = 0x0D`, `0x800C4A24 == 7`):**
   - When at least one valid save (`BASLUS-01115-FARM0`) exists on `slot1.mcr`, pressing `Start` brings up the Title Menu with the cursor **ALREADY defaulting to `CONTINUE`**. Do NOT press `D-Pad Down` when a save fixture is mounted; press `Cross` (`pad:cross:hold:12`) directly to enter Card/Diary Select (`ov = 0x08`).
2. **Diary / Bedside Nightstand Prompt (`ov = 0x0E` -> `Cross` facing nightstand):**
   - Option 1 (default cursor): `Sleep without making diary entry`
   - Option 2 (`pad:down:hold:6`): **`Make diary entry and then sleep`** -> Confirm with `pad:cross:hold:10` -> farmer climbs into bed -> transitions (`~3.0s`) into Memory Card Select (`ov = 0x07`).
3. **Memory Card Slot & Diary Save Menu (`ov = 0x07`):**
   - Slot selection defaults to `MEMORY CARD slot 1` (`pad:cross:hold:10` -> waits `~2.5s` for card read).
   - Diary list defaults to `Diary 1` (`BASLUS-01115-FARM0`); press `pad:down:hold:6` + `Cross` (`pad:cross:hold:10`) to write **`Diary 2` (`BASLUS-01115-FARM1`)** cleanly with zero confirmation popup needed (`Saving to memory card slot 1. Do not remove MEMORY CARD.` -> wakes on Day `15` morning `ov = 0x0F`).

---

## 3. Hold Thresholds, Settle Delays & Automation Transport Rules

- **Explicit `:hold:F` Always Required:** `DebugAutomationDiagnostics.ApplyCommand` defaults omitted `:hold:` durations on `pad:lstick` to `10` frames (`~166 ms`). Always pass explicit `:hold:<frames>` (`1..6000`).
- **Closed-Loop Axis Gating Over Open-Loop Sleep:** Under `20 FPS` capture or varying frame pacing, use closed-loop `(X, Z)` polling (`Step-FarmhouseAxis` reading `0x80071B00`) with small bounded `hold:4..9` pulses + `pad:clear` settles until reaching each target waypoint threshold instead of fixed one-shot holds. Wait `3600 ms` after `ov == 0x07` appears so full fade-in and `"Select a MEMORY CARD slot."` prompt rendering complete before pressing `Cross`.
- **Snapshot Containment Rule (`FOUNDATION_SANDBOX_ROOT`):** `POST /v1/snapshot` enforces fail-closed sandbox containment (`H:\Sandbox\...`). Always capture PNGs into a sandbox directory (`$sbGames\shots\...`), verify non-black pixel bounds there, and `Copy-Item` evidence snapshots to report/artifact staging afterwards.

---

## 4. Calibrated Waypoints (Farmhouse Spawn -> Blue Diary Nightstand)

- **True `Diary 1` Spawn (`ov=0x0E`, near TV/bookshelf behind table):** `(X ≈ -90, Z ≈ +541)` (wait `900 ms` post-intro settle before stick input)
- **Safe Corridor between Octagon Table (`X ≤ 350`) and Doormat Wall Notch (`X ≥ 490`):** `X ∈ [395, 445]` — `Step 1` targets `X >= 395` (`(X ≈ 421, Z = 541)`), with stall auto-nudge recovery if any corner clips.
- **Clearance below bottle stool (`-0.75,+0.65`):** `(X ≈ +421, Z <= -760)` (`~ -800`)
- **Beside blue bed blanket foot (`-0.75,-0.65:38`):** `(X = -601, Z = -846)`
- **Nightstand aisle (`+0.75,-0.65:14`):** `(X = -601, Z = -408)`
- **Aligned at blue diary nightstand (`-0.75,-0.65:28`):** `(X = -1112, Z = -408)` — `Cross` here opens the Bedside Diary menu cleanly.

---

## 5. Proven Timed Input Storyboard (`Test G` — Farmhouse Diary Save & Reload)

| Beat | Overlay / State | Timed Input + Clear Sequence | Window (ms) | Post-Condition Assert |
| :--- | :--- | :--- | :--- | :--- |
| `B01` | Intro -> Farmhouse (`ov=0x0E`) | Advance morning dialogue (`pad:cross:hold:6`, `650 ms` loop max `4x`) + `900 ms` settle | `4,400 ms` | `ov == 0x0E && map == 2 && (c904 & 0xFF) == 0` |
| `B02` | Spawn -> Clear Table Right -> Bottom Aisle | `pad:lstick:+0.75,+0.65:hold:16` -> `clear` -> `-0.75,+0.65:hold:22` -> `clear` -> `-0.75,+0.65:hold:19` -> `clear` | `2,000 ms` | Reaches `(421, -846)` cleanly |
| `B03` | Bottom Aisle -> Beside Bed | `pad:lstick:-0.75,-0.65:hold:38` -> `800 ms` -> `pad:clear` -> `180 ms` | `980 ms` | Reaches `(-601, -846)` cleanly |
| `B04` | Bed Side -> Clock Nightstand & Diary | `pad:lstick:+0.75,-0.65:hold:14` -> `clear` -> `-0.75,-0.65:hold:28` -> `clear` -> `pad:cross:hold:10` | `2,310 ms` | `X <= -900 && -650 <= Z <= 100` + Diary UI non-black |
| `B05` | Choose `Make diary entry and then sleep` | `pad:down:hold:6` -> `350 ms` -> `pad:clear` -> `150 ms` -> `pad:cross:hold:10` | `4,200 ms` | `ov == 0x07` (`Select a MEMORY CARD slot.`) |
| `B06` | Slot 1 -> Save `Diary 2` | `pad:cross:hold:10` -> `2,500 ms` -> `pad:down:hold:6` -> `pad:clear` -> `pad:cross:hold:10` | `7,500 ms` | `ov == 0x0F` AND `hmbtn_save_diary.py` reports `slot_count >= 2 && all_checksums_valid == true` |
| `B07` | Cross-Restart `Diary 2` Load Proof | Relaunch fresh -> `Continue` (`Cross`) -> `Down` to `Diary 2` -> `Cross` | `20,000 ms` | Loads cleanly into `ov == 0x0E` morning (`BASLUS-01115-FARM1`) |

---

## 6. `v0.4.0` Drawer QoL, Backend Switching & Automation Input Notes

1. **`Diag_CommandInput` vs. `Tab_System` QoL Controls (`F6` / `F7`):**
   - `DebugAutomationDiagnostics.ApplyCommand` injects `key:*` tokens into `HostInputMapper.BuildLiveInput` (`mergedKeys[]`), which polls gameplay/navigation actions (`QuickSave`, `QuickLoad`, `Tab` auxiliary fast-forward) rather than SDL `HandleKeyDownScancode` (`F6` Fast-Forward toggle / `F7` Cutscene Skip).
   - For deterministic UI-honest automation of `F6` and `F7`, open `Tab_System` and click `System_ToggleFastForward`, `System_FastForward3x`, and `System_SkipCutscene` (`DrawerAction.ToggleFastForward` / `DrawerAction.CutsceneSkip`), closing the drawer afterward.
2. **Live Backend Hot-Swap Window Handle Refresh:**
   - Clicking `Video_BackendParallelCpu`, `Video_BackendVulkan`, or `Video_BackendOpenGl` invokes `HostVideoSurface.TrySwitchBackend`, which destroys the previous SDL `Window` and creates a fresh top-level window on the same process ID. Any subsequent `Send-WindowClose` MUST re-query `Show-VisibleWindowOnTop -Proc $playerProc` before posting `WM_CLOSE`.
3. **`Test Q` Post-QuickLoad Safe Step:**
   - When `Test Q` (`Invoke-QuickSaveQuickLoadCheck`) verifies post-QuickLoad movement after `Test E`, step up-left (`pad:lstick:-0.85,-0.55:hold:35`) away from the lower-right green doormat so the farmer never triggers the farmhouse exit fade during the post-load screenshot check.
