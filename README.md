# Bellheart Arena 1.2.4e

[Releases](https://github.com/HsJohnY/BellheartArena/releases) · [Report an issue](https://github.com/HsJohnY/BellheartArena/issues)

Revisit a fight from the Bellhart bench in *Hollow Knight: Silksong*. Practice with your current crest, try different bindings, or earn a gilded mark by winning with all four at once.

**The mod interface is translated into English.** Once unlocked, the list shows all 54 encounters, including rematches, duos, sparring partners and seven encounters from the Sea of Sorrow update. Expect late-game spoilers.

![The arena showing a gilded four-binding victory against Moss Mother](docs/images/arena.png)

## Install

Tested on Windows with the Steam build **1.1.33339** and **BepInEx 5.4.23.2 x64**. Other builds and platforms are untested. Back up your saves and any existing arena records first.

1. Close the game. If needed, extract [BepInEx_win_x64_5.4.23.2.zip](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2) next to the game executable, run the game once, then exit.
2. Open `BellheartArena-1.2.4.zip` and merge its `BepInEx` folder into the game directory.
3. Check that the plugin is at `BepInEx/plugins/BellheartArena/BellheartArena.dll`. Keep a single copy of the DLL.

To update or uninstall, exit the game and replace or remove that DLL. The unlock and arena records will remain.

## Start a rematch

1. After restoring Bellhart, visit the Wishwall to the left of the bench. Choose the bell icon labelled **Pact of Echoes** and donate **one Rosary**. This saves the payment and unlocks the arena once per save, across all crests.
2. Stand by the bench or sit down and press **F8** or **L3 + R3**. Close inventory and pause screens first. If you just sat down, the menu opens once the bench finishes saving.
3. Select an opponent. Leave all four bindings off for a normal attempt or toggle any combination. Choose **Start Trial** to begin.
4. After victory or defeat, the game fades back to the bench and reopens the same selection. Press **Enter** to retry. **F8** during a fight ends the attempt early. In the menu, press **Esc** to return to town.

| Action | Keyboard and mouse | Controller (Xbox layout) |
| --- | --- | --- |
| Open the menu or end an attempt | F8 | L3 + R3 |
| Choose a fight | Up / Down or click | D-pad or left stick up / down |
| Turn the page | Left / Right or scroll | D-pad or left stick left / right |
| Toggle bindings | 1 / 2 / 3 / 4 or click | LB / LT / RT / RB |
| Clear bindings | 0 | Y |
| Start | Enter | A |
| Toggle the in-fight panel | H | X |
| Switch boss mods for this fight | 5 to 9 or click | Right stick left / right to choose, up / down to switch |
| Close the menu | Esc or F8 | B |

## Bindings and marks

| Key | Binding | Effect during the trial |
| --- | --- | --- |
| 1 | Health | Caps base health at five masks. |
| 2 | Tools | Disables blue and yellow tools, including extra slots. Red tools and Silk Skills stay equipped. |
| 3 | Silk | Caps Silk at nine, normally enough for one Bind. |
| 4 | Needle | Uses the starting Needle with five base damage. Crest and move multipliers still apply. |

Win without bindings to light the central bell. A win with bindings lights the corresponding symbols. You can collect the four symbols over multiple runs. Only a victory with all four active in one fight gilds the mark.

The arena skips the opening enemy waves in supported fights. Mid-fight summons and phase changes remain. Some fights still require approaching the boss, striking a gong or interacting with an altar. See the [encounter list and validation notes](VALIDATION.md) for specific starting conditions and test coverage.

## Boss mods

The first time you open the menu, the arena checks how the other installed plugins use a boss's object name, such as `Silk Boss` for Grand Mother Silk. Only names the plugin's code looks up or compares object names against count; names that only appear in config text, sounds or asset names don't. When a mod also names a fight's room, it's listed only under fights in that room, which keeps mods for one of several bosses that share a boss object apart. Matching mods are listed under **Boss Mods** for that fight and are all on by default. Switch a mod off to fight the boss without it. The choice is saved per fight as `Disabled` in `BepInEx/config/local.silksong.bellheartarena.cfg`. Marks are shared regardless of which mods are on.

Switching a mod off removes its Harmony patches, pauses every component from the mod's code (including managers it keeps alive between scenes) and detaches its scene-load handlers for the length of the trial, and restores them on return. Changes a mod already made before the trial, for example to loaded assets, stay. A mod with none of these is shown without On/Off and stays on. Detection can miss mods that build names at runtime and can list mods that only mention the boss in passing.

### Several builds of one mod

Some mods come in alternative builds that share one plugin ID, for example SethFriendlyVersion.dll and SethTheLastDefender.dll. BepInEx loads only one of them, so the game normally uses that one build. The arena finds the skipped builds in the plugins folder and lists every build by file name, with only one on at a time. Switching another build on picks it for that fight; the choice is saved as `Chosen` in the same config file. The arena loads a picked build itself, only while a trial with it is running, so the rest of the game still uses the build BepInEx loaded. Both builds share the mod's own config file.

### Extra entries

Some boss mods add a variant that their mod starts itself. When the arena knows how to start it, the variant appears as its own entry labelled **Mod**, with its own marks and the same per-mod switches:

- **Grand Mother Silk (Dream)**, from AnySilkBoss. Normally you reach it by playing the Elegy of the Deep in `Cradle_03_Destroyed`. The arena takes you there and asks AnySilkBoss to start the dream directly. AnySilkBoss then runs the fight in its own copy of `Cradle_03` and stays on for this entry. The win counts when AnySilkBoss starts its victory sequence; it can play out before the return, or you can skip it with the menu key. Its own death retry stays off, since an arena defeat ends the trial first.
- **Third Acolyte**, from ThirdAcolyte. He takes the place of the gauntlet in the High Halls (`Hang_04`); the win counts when ThirdAcolyte records the room as won.
- **Vespa**, from the Vespa mod. Normally you fight her by using her item from the inventory, which takes you into the Hive memory (`Memory_Red`). The arena asks the mod to make the same trip straight from Belltown. Challenge her as usual to start the fight. The win counts when the mod records her defeat. The mod's own way out, which takes you to your bench and saves, is skipped; the arena takes you back to Belltown instead.

These descriptions are data, not code: they ship in `assets/bosses.json` in the same format as the file below. A plugin that is installed but wasn't loaded by BepInEx, usually because a dependency is missing, gets a warning in the log, and its bosses aren't listed until it loads.

Other variants and fully custom bosses can't be detected automatically. A plugin's code doesn't reveal where its boss appears, how it's triggered or how it's won, but you can describe them yourself. To add them as separate entries, create `BepInEx/config/BellheartArena.custom.json`:

```json
[
  { "Name": "Grand Mother Silk (Silk Goddess)", "Room": "Cradle_03", "Target": "Silk Boss", "Requires": "SilkGoddess" },
  { "Name": "My Custom Boss", "Room": "Bone_East_08", "Target": "Custom Boss", "Act": 1, "X": 40, "Y": 12,
    "Requires": "com.example.customboss", "Flags": { "defeatedBoneFlyerGiant": false } }
]
```

| Field | Meaning |
| --- | --- |
| `Name` | Name shown in the list. |
| `Room` | Scene name to load. |
| `Target` | Name of the boss object. A defeat of an object whose name starts with this ends a fully custom fight. |
| `Requires` | Optional plugin GUID. The entry is hidden when that plugin isn't loaded, and that mod can't be switched off for this entry. |
| `Act`, `X`, `Y` | Optional act (1 to 3, or 4 for the bay) and arrival point. The act defaults to the built-in fight's, or 1. `X` and `Y` are required for rooms and targets that aren't already in the arena. Extra entries are labelled **Mod** in the list. |
| `Flags` | Optional player data values set for the trial, for example to make the boss appear. |
| `Won` | Optional player data flag that marks the fight as won. |
| `Key` | Optional ID for marks and switches. Defaults to `Name`. |

| `Host` | Optional. Describes a boss that its mod starts itself; see below. |

An entry that reuses a built-in room and target keeps that fight's setup and victory checks.

#### Bosses started by their mod

A boss that a mod starts through its own trigger, such as an item, a song or a dialogue, can be described with a `Host` object. It names members of the mod's code, written as `Namespace.Type.Member`. Each member can be a property, a field or a method. Methods are called with a short reason text for string parameters and with default values for any other parameters. Instance members are read from the object at the `Instance` path, from the type's static `Instance` property, or from the first object of that type in the scene. The entries above are built-in descriptions in this format, and an entry in this file with the same `Name` replaces them.

There are two ways to start the fight:

- **Dream style** (`Start`): the arena takes you to `Room`, waits until `Ready` is true, then calls `Start`. Use `Arena` when the mod then moves the fight to another scene.
- **Item style** (`Enter`): the arena calls `Enter` straight from Belltown, and the mod makes the trip itself. If it returns `false`, the trial is cancelled. `X` and `Y` aren't needed.

| Host field | Meaning |
| --- | --- |
| `Active` | Required. True while the mod's fight is running. The arena waits for it to turn false after a win before taking you back. |
| `Start` or `Enter` | Exactly one is required; see above. |
| `Ready` | Optional, dream style only. True when `Start` can be called. |
| `Arena` | Optional. Scene where the fight takes place, if it isn't `Room`. |
| `Close` | Optional. Called to end the mod's fight when the trial ends while it's still active. |
| `Victory` | Optional. A method the mod calls when its boss is beaten; the call counts as a win. Without it, the entry's usual victory check is used. |
| `Skip` | Optional list. Methods for the mod's own way out after the fight, which the arena skips and replaces with its own return. |
| `Saves` | Optional list. Methods that write the save file, which are blocked during a trial. |
| `Instance` | Optional. Path to the object that instance members are read from. |

The plugin that owns `Active` is required for the entry and stays on for it. For example, the built-in Vespa entry is equivalent to:

```json
{ "Name": "Vespa", "Room": "Memory_Red", "Target": "Vespa",
  "Host": { "Active": "Vespa.World.Entry.Hers", "Enter": "Vespa.World.Entry.Enter", "Close": "Vespa.Boss.Restrict.Lift",
            "Victory": "Vespa.Boss.Wiring.MarkBeaten", "Skip": ["Vespa.World.Entry.Leave"] } }
```

## Saves and compatibility

The mod uses temporary player and scene data during a trial. It blocks normal saving, achievements and permanent death during the attempt and restores your previous state on return. Loot and story changes stay in the trial. Other mods can still modify gameplay or save files.

A patch from another mod that was written for an older game version can stop every later mod from patching the same game method. When that blocks one of the arena's own patches, the arena removes the outdated patch, which couldn't run anyway, and logs a warning naming the mod. Patches from other mods on that method then work again too.

If another mod cancels a boss's death to add a phase (for example Blueblood Phase 2), the trial keeps going until the boss returns and is defeated again. If the extra phase never starts, press F8 to leave.

When a boss mod copies its boss from another room, the copy can keep that room's position limits and be pulled out of the arena. During a **Mod** entry, the arena lifts limits that exclude where the boss starts.

Arena progress is stored in `BepInEx/config/BellheartArena.progress.json` by save slot, crest and encounter. Reusing a slot can show the previous character's marks. Moving this file resets arena records for **all** slots. Close the game before managing it.

The panel in the top-right corner during a fight shows HP, Silk, bindings and hits. To turn it on or off for all saves, choose **Fight Panel** in the arena menu or press **H** / **X**. The choice is saved as `ShowFightPanel` in `BepInEx/config/local.silksong.bellheartarena.cfg`.

## Building and credits

Use Windows PowerShell 5.1 or PowerShell 7 (PowerShell 7 is needed only for the test scripts in `tests/`) and the .NET SDK (tested with 9.0.101) on Windows with the game and BepInEx 5 installed. Run `.\build.ps1` (or `.\build.ps1 -Install` / `.\build.ps1 -Package`) from the source directory. The script reads the Steam install location from the registry. Pass `-Game 'path to the game folder'` to override it.

HsJohnY designed and playtested the mod. OpenAI Codex generated most of the implementation, the UI drawing code and the text from that direction. The preview is an in-game screenshot.

The mod code, documentation and original UI ornaments are available under the [MIT License](LICENSE). This is an unofficial fan project. The game and game content visible in screenshots belong to their respective owners. The archive includes no game files, mod loader or player saves.

## Credits

- **[HsJohnY](https://github.com/HsJohnY)** — Creator of the original [BellheartArena](https://github.com/HsJohnY/BellheartArena) mod (gameplay design, playtesting, and direction).
- **bruh777x** — English translation fork (translated UI, boss roster, Wishwall text, build/test scripts, documentation, and English font/layout adjustments).
