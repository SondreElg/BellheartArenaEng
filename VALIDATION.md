# Live Verification Notes

Verified on Windows with Steam *Hollow Knight: Silksong* **1.1.33339**, **BepInEx 5.4.23.2**, and the Sea of Sorrow content. Some asset and UI mods were also active during testing. Combat probes use an in-memory temporary profile, and trial records are written to per-run test files. The encounter list below contains spoilers.

## 1.2.3 Lace (The Cradle) & Mask State on Retry

When a late-game profile could already ride the lift back, older builds immediately enabled the lift, leaving Lace stuck in `Start Battle Wait`. Simulated attacks could still hit her, causing earlier probes to false-pass. Return travel on that lift is now disabled inside the temporary trial data for the Cradle fight, and the probe waits for Lace to hit the player first before fighting back.

A late-game temp profile challenged Cradle Lace twice on Normal, then ran Deep Docks Lace and Cradle Lace under All 4 Locks. All three Cradle fights triggered from the lift, with Lace attacking and hitting the player. On simulated victory, exit sequences reached `NPC Ready` before fading out. Both Lace encounters recorded separate wins, and town player/scene snapshots matched before-entry snapshots.

In older versions, aborting after taking damage from 9 masks down to 3 left actual HP at 9 both in town and on re-entry while the HUD still showed 3 masks. Taking 1 damage and Binding healed from 8 to 9 in data while the HUD jumped from 3 to 9. Health binding alone also left 4 extra empty masks visible. The new retry probe reads HP, Silk, and each mask's FSM state while triggering vanilla Bind through game input.

After the fix, both a full-HP temp profile and a late-game 5/9 HP, 4 Silk temp profile ran 5 consecutive trials each using the Hunter Crest in the order: Normal, Normal, Health Binding, All 4 Locks, Normal. Checked abort, defeat, direct retry from the paused menu, and closing the menu back to town. Every entry refilled to the trial cap, town HP and Silk matched pre-entry values, and all 10 player/scene snapshots matched. Verified mask screenshots: both Health Binding alone and All 4 Locks showed exactly 5 masks.

Each group ran 4 Binds costing 9 Silk: Normal healed 8 → 9 and 5 → 8; Health Binding and All 4 Locks healed 1 → 4. Other crests and Bind-altering tools continue to use vanilla handling and were not tested individually.

Testing Lifeblood also showed that setting blue health on a temp profile before the vanilla load-save mask animation finishes gets cleared during initialization even while staying in town. The probe now waits for vanilla init before seeding Lifeblood. Both abort and defeat returns preserved pre-trial Lifeblood, maggots, Quickening, and Flame imbuement, and Void corrosion from a trial never carried back to town.

## 1.2.2 Arena UI Font Handling

At 2560 × 1440 with 1.5× scaling (1920 × 1080 equivalent) on page 5 with Shrine Guardian Seth selected, replacing the preferred body font with local Noto Serif SC caused TextCore to return `Invalid_Face` even though the OS listed it and `Font.HasCharacter` succeeded. Unity then redrew stale label meshes across regions.

After the fix under the same setup, TextCore validation checks `FontEngine.LoadFontFace(..., "Regular", 90)` and required glyphs before creating the dynamic OS font, preventing font load and text mesh errors.

## 1.2.1 Lace (Deep Docks)

Late-game profiles carry both visited-Citadel and alternate-route-Lace flags. Walking right from the Deep Docks drop-in point failed to activate Lace in 1.2.0. Clearing those two flags in trial data alone keeps the approach trigger working.

## 1.2.0 Targeted Checks

Spot-checked five boss endings and one defeat flow. The 54-encounter table below retains the full 1.1.0 verification results.

| Item | Live Check |
| --- | --- |
| Seated Entry | Signaled the F8 handler while resting on the bench and during the sit-down transition. Bench relinquished control, menu opened paused, cancelling stayed seated, and confirming stood up cleanly before snapshotting and starting. |
| Needle Binding | Base damage across the 5 Needle tiers was 5, 9, 13, 17, 21. With the binding applied in trial data, all 5 tiers read 5. Returning to town restored tier 4 / 21 damage. |
| Defeat | Lethal hits via the hero damage hook ran the memory-dissipation sequence (start, burst, fade). Returned visible and controllable in town with menu reopened and no progress saved. |
| Boss Outros | Moss Mother burst, Bell Beast burrow, Lace leap-away in Deep Docks, Cogwork Dancers final dancer exit, and Grand Mother Silk landing. Faded out only after full veil coverage with matching snapshots. |

## 1.1.0 Regression Summary

| Check | Result |
| --- | --- |
| Bellhart Wishwall | Tested 3 natural quests, 6 simulated quests, and an empty Act 3 board; **Pact of Echoes** stayed selectable and prompt-free. |
| 1 Rosary Donation | Blocked at 0 Rosaries, preserved on cancel, deducted 1 → 0 and 1773 → 1772 on accept, ignored duplicate settle calls, and disappeared from the board afterwards. |
| Unlock Persistence | Reloaded temp save bytes back to title and switched to Reaper Crest; arena stayed unlocked without repaying and never appeared in the vanilla Wish journal. |
| Normal & All 4 Locks | All 54 encounters triggered victory on both late-game Steel Soul (9 masks / 18 Silk) and All 4 Locks (5 masks / 9 Silk) runs, with 54 matching records on disk. |
| Town Restoration | Compared serialized `PlayerData` and `SceneData` before entry and upon restoration across 108 runs. |
| Twin Dancers | Alternated Clover Dancers and Cogwork Dancers across 3 clears each, testing both Phase 1 stagger and A/B kill orders. |
| 16 Binding Combos | Verified 5 masks, 9 Silk, Bind cost/conditions, cap enforcement, 5 Needle tiers, Red/Blue/Yellow tools, Silk Skills, extra slots, and restoration. |
| Seals & Gilding | Cleared Normal, each individual binding, and All 4 Locks sequentially; verified gilding only appeared on the 6th run and checked all 65,536 bitmask combinations. |
| Crest Switching | Tested 11 crest IDs collapsing to 8 progress pages (`Hunter_v2`/`v3` → `Hunter`, `Seafarer_v2` → `Seafarer`) and verified combat counter isolation/restoration. |
| Cross-Scene Silk Drain | Alternated Lost Garmond and Pinstress 3 times each; Void/Acid corrosion dispelled cleanly before town restoration. |
| Real Keyboard & Mouse | Opened menu with F8, clicked Lace · Deep Docks, toggled bindings via keyboard and mouse, pressed Enter, aborted with F8, paged, cleared, and closed with Esc. |

## 1.1.0 Encounter Verification (0–53)

Indices start at 0, matching `Duel.All`, test scripts, and the menu order.

Seven standard wave encounters skip 22 pre-boss waves total, while The Unravelled, Skarrsinger Karmelita, and Crust King Khann skip their intro gauntlets/climbs separately. Mid-fight summons, phase transitions, and duo partners remain active.

### Act I

| ID | Boss | Normal | All 4 | Scene & Start Notes |
| ---: | --- | --- | --- | --- |
| 0 | Moss Mother | Pass | Pass | `Tut_03` · Drops in from above |
| 1 | Bell Beast | Pass | Pass | `Bone_05` · Walk right to center of bellway |
| 2 | Lace · Deep Docks | Pass | Pass | `Bone_East_12` · Approach to the right |
| 3 | Fourth Chorus | Pass | Pass | `Bone_East_08` · Enter from lava-side platform |
| 4 | Moorwing | Pass | Pass | `Greymoor_08` |
| 5 | Skull Tyrant · Marrow | Pass | Pass | `Bone_15` · First cavern encounter |
| 6 | Skull Tyrant · Bone Bottom | Pass | Pass | `Bonetown` · Town rematch |
| 7 | Savage Beastfly · Beast Chapel | Pass | Pass | `Ant_19` |
| 8 | Sister Splinter | Pass | Pass | `Shellwood_18` · Keeps arena phase transitions |
| 9 | Widow | Pass | Pass | `Belltown_Shrine` · Finishes upon entering final bindable state |
| 10 | Great Conchflies | Pass | Pass | `Coral_11` · Dual-target fight |
| 11 | Last Judge | Pass | Pass | `Coral_Judge_Arena` |
| 12 | Phantom | Pass | Pass | `Organ_01` |
| 13 | Moss Mother · Duo | Pass | Pass | `Weave_03` · Finishes when both are defeated |

### Act II

| ID | Boss | Normal | All 4 | Scene & Start Notes |
| ---: | --- | --- | --- | --- |
| 14 | Forebrothers Signis & Gron | Pass | Pass | `Dock_09` · Keeps duo entry and phase changes |
| 15 | Savage Beastfly · Far Fields | Pass | Pass | `Bone_East_08` · Lava arena rematch |
| 16 | Raging Conchfly | Pass | Pass | `Coral_27` |
| 17 | Voltvyrm | Pass | Pass | `Coral_29` |
| 18 | Disgraced Chef Lugoli | Pass | Pass | `Dust_Chef` · Jump & strike the gong to jump to Wave 2 (skips 1 wave) |
| 19 | Cogwork Dancers | Pass | Pass | `Cog_Dancers` · Completes both dancers' deaths across phases 3–4 |
| 20 | Trobbio | Pass | Pass | `Library_13` |
| 21 | Garmond & Zaza | Pass | Pass | `Library_09` · Auto-starts spar |
| 22 | Shakra | Pass | Pass | `Greymoor_08` · Auto-starts spar |
| 23 | The Unravelled | Pass | Pass | `Ward_02` · Spawns boss first, preserves later phases |
| 24 | Broodmother | Pass | Pass | `Slab_16b` · Skips directly to Wave 4 (skips 3 waves) |
| 25 | First Sinner | Pass | Pass | `Slab_10b` · Inspect the altar and Bind when prompted |
| 26 | Groal the Great | Pass | Pass | `Shadow_18` · Skips directly to Wave 6 (skips 5 waves) |
| 27 | Father of the Flame | Pass | Pass | `Belltown_08` · Approach altar; checks brazier & core hit events |
| 28 | Second Sentinel | Pass | Pass | `Hang_17b` |
| 29 | Summoned Saviour | Pass | Pass | `Bone_Steel_Servant` · Wakes the boss directly in the arena |
| 30 | Lace · The Cradle | Pass | Pass | `Song_Tower_01` · Approach to the left |
| 31 | Grand Mother Silk | Pass | Pass | `Cradle_03` · Walk right to center to challenge |

### Act III

| ID | Boss | Normal | All 4 | Scene & Start Notes |
| ---: | --- | --- | --- | --- |
| 32 | Bell Eater | Pass | Pass | `Bellway_Centipede_Arena` · Head right into bellway; preserves head/tail mechanics |
| 33 | Crawfather | Pass | Pass | `Room_CrowCourt_02` · Skips directly to Wave 6 (skips 5 waves) |
| 34 | Gurr the Outcast | Pass | Pass | `Bone_East_18b` |
| 35 | Lost Garmond | Pass | Pass | `Coral_33` · Approach to the left |
| 36 | Pinstress | Pass | Pass | `Peak_07` · Auto-starts spar |
| 37 | Plasmified Zango | Pass | Pass | `Crawl_10` |
| 38 | Shrine Guardian Seth | Pass | Pass | `Shellwood_22` · Auto-starts spar |
| 39 | Tormented Trobbio | Pass | Pass | `Library_13` · Uses the upgraded stage |
| 40 | Watcher at the Edge | Pass | Pass | `Coral_39` |
| 41 | Palestag | Pass | Pass | `Clover_19` |
| 42 | Clover Dancers | Pass | Pass | `Clover_10` · Phase 1 staggers only; Phase 2 defeats one dancer and fades the other |
| 43 | Skarrsinger Karmelita | Pass | Pass | `Memory_Ant_Queen` · Challenges Karmelita directly with 0 pre-boss gauntlet enemies |
| 44 | Crust King Khann | Pass | Pass | `Memory_Coral_Tower` · Starts directly on the summit platform |
| 45 | Nyleth | Pass | Pass | `Shellwood_11b_Memory` · Play Needolin beside the flower or try leaving |
| 46 | Lost Lace | Pass | Pass | `Abyss_Cocoon` · Preserves mid-fight phase transitions |

### Sea of Sorrow (Bay)

| ID | Boss | Normal | All 4 | Scene & Start Notes |
| ---: | --- | --- | --- | --- |
| 47 | Captain Blueblood · Raid | Pass | Pass | `Bay_01` · Skips directly to Wave 4 (skips 3 waves) |
| 48 | Dreadclaw · Depths | Pass | Pass | `Bay_Cave_11` · Skips directly to Final Wave (skips 3 waves) |
| 49 | Abersham the Insatiable | Pass | Pass | `Bay_Island_Pillars` |
| 50 | Plasmidia | Pass | Pass | `Bay_Cave_10` · Underwater fight |
| 51 | Plasmalax | Pass | Pass | `Bay_Island_Basement` · Underwater fight |
| 52 | Captain Blueblood · Finale | Pass | Pass | `Bay_Treasure_Island` · Island finale |
| 53 | Scourer Bosun · Fort | Pass | Pass | `Bay_Fort_08` · Skips directly to Wave 3 (skips 2 waves) |

## Reproducing Test Runs

With the game closed and Steam logged in, run from the repository root using **PowerShell 7** (`pwsh`). The game window is shown during runs so you can watch the trials; add `-Headless` to run without rendering (ignored with `-Capture`, which needs screenshots). The test harness temporarily installs a probe build and restores the release build in its `finally` block on exit. If you force-kill PowerShell, close the game and run `.\build.ps1 -Install` to restore the release DLL.

```powershell
# Page 5 Seth font check, fallback test, and All-4-Locks victory return
.\tests\run.ps1 -Capture -Duels 38 -AllLocks -Combat
# Full-HP and injured retry/abort/defeat checks for masks and Binding
.\tests\run.ps1 -Recovery -Early
.\tests\run.ps1 -Recovery -Capture
# Deep Docks & Cradle Lace approach, consecutive rematches, independent clears
.\tests\run.ps1 -Combat -Duels 2 -Repeat 2 -TraceEnding
.\tests\run.ps1 -Combat -Duels 30 -Repeat 2 -TraceEnding
.\tests\run.ps1 -Combat -Duels 2,30 -AllLocks -TraceEnding
# Seated entry, defeat sequence, and outro traces
.\tests\run.ps1 -Bench -Capture
.\tests\run.ps1 -Combat -Duels 0,1,2,19,31 -AllLocks -TraceEnding -Capture
# Natural, full (6 vanilla), and empty Act 3 Wishwall checks
.\tests\run.ps1 -Board
.\tests\run.ps1 -FullBoard
.\tests\run.ps1 -EmptyBoard
# Full 54-duel Normal (late Steel Soul) and All-4-Locks (early) sweeps
.\tests\run.ps1 -Combat
.\tests\run.ps1 -Combat -AllLocks -Early
# Alternating twin dancers, 3 runs each
.\tests\run.ps1 -Combat -AllLocks -Early -Duels 42,19 -Repeat 3
# All 16 binding combos, medal progressions, and crest pages
.\tests\run.ps1 -Matrix
.\tests\run.ps1 -Medals -Capture
.\tests\run.ps1 -Crests
# Damage, Lifeblood, abort, defeat, and temporary effects restoration
.\tests\run.ps1 -Duels 0,3 -Effects
# Silk drain tracing across consecutive rematches
.\tests\run.ps1 -Combat -Duels 35,36 -Repeat 3 -TraceSilk
.\tests\run.ps1 -Combat -AllLocks -Early -Duels 35,36 -TraceSilk
# All 7 wave-skip encounters + 3 special-intro encounters
.\tests\run.ps1 -Combat -Duels 18,24,26,33,47,48,53,23,43,44
# Manual input verification
.\tests\run.ps1 -Controls
```
