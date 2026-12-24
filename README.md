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

The first time you open the menu, the arena checks the other installed plugins for mentions of a boss's object name, such as `Silk Boss` for Grand Mother Silk. Matching mods are listed under **Boss Mods** for that fight and are all on by default. Switch a mod off to fight the boss without it. The choice is saved per fight as `Disabled` in `BepInEx/config/local.silksong.bellheartarena.cfg`. Marks are shared regardless of which mods are on.

Switching a mod off removes its Harmony patches and pauses its plugin's own `Update` for the length of the trial, and restores both on return. Changes a mod makes in other ways, for example in scene-load events or on other objects, keep running. A mod with neither is shown without On/Off and stays on. Detection can miss mods that build names at runtime and can list mods that only mention the boss in passing.

### Several builds of one mod

Some mods come in alternative builds that share one plugin ID, for example SethFriendlyVersion.dll and SethTheLastDefender.dll. BepInEx loads only one of them, so the game normally uses that one build. The arena finds the skipped builds in the plugins folder and lists every build by file name, with only one on at a time. Switching another build on picks it for that fight; the choice is saved as `Chosen` in the same config file. The arena loads a picked build itself, only while a trial with it is running, so the rest of the game still uses the build BepInEx loaded. Both builds share the mod's own config file.

### Extra entries

Some boss mods add a variant that their mod starts itself. When the arena knows how to start it, the variant appears as its own entry labelled **Mod**, with its own marks and the same per-mod switches:

- **Grand Mother Silk (Dream)**, from AnySilkBoss. Normally you reach it by playing the Elegy of the Deep in `Cradle_03_Destroyed`. The arena takes you there and asks AnySilkBoss to start the dream directly. AnySilkBoss then runs the fight in its own copy of `Cradle_03` and stays on for this entry. The win counts when AnySilkBoss starts its victory sequence; it can play out before the return, or you can skip it with the menu key. Its own death retry stays off, since an arena defeat ends the trial first.

Other variants and fully custom bosses can't be detected automatically. A plugin's code doesn't reveal where its boss appears, how it's triggered or how it's won. To add them as separate entries, create `BepInEx/config/BellheartArena.custom.json`:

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

An entry that reuses a built-in room and target keeps that fight's setup and victory checks. Variants that a mod starts through its own trigger, such as an item or a dialogue, can't be described in this file; they need built-in support in the arena.

## Saves and compatibility

The mod uses temporary player and scene data during a trial. It blocks normal saving, achievements and permanent death during the attempt and restores your previous state on return. Loot and story changes stay in the trial. Other mods can still modify gameplay or save files.

If another mod cancels a boss's death to add a phase (for example Blueblood Phase 2), the trial keeps going until the boss returns and is defeated again. If the extra phase never starts, press F8 to leave.

Arena progress is stored in `BepInEx/config/BellheartArena.progress.json` by save slot, crest and encounter. Reusing a slot can show the previous character's marks. Moving this file resets arena records for **all** slots. Close the game before managing it.

The panel in the top-right corner during a fight shows HP, Silk, bindings and hits. To turn it on or off for all saves, choose **Fight Panel** in the arena menu or press **H** / **X**. The choice is saved as `ShowFightPanel` in `BepInEx/config/local.silksong.bellheartarena.cfg`.

## Building and credits

Use Windows PowerShell 5.1 or PowerShell 7 (PowerShell 7 is needed only for the test scripts in `tests/`) and the .NET SDK (tested with 9.0.101) on Windows with the game and BepInEx 5 installed. Run `.\build.ps1` (or `.\build.ps1 -Install` / `.\build.ps1 -Package`) from the source directory. The script reads the Steam install location from the registry. Pass `-Game 'path to the game folder'` to override it.

HsJohnY designed and playtested the mod. OpenAI Codex generated most of the implementation, the UI drawing code and the text from that direction. The preview is an in-game screenshot.

The mod code, documentation and original UI ornaments are available under the [MIT License](LICENSE). This is an unofficial fan project. The game and game content visible in screenshots belong to their respective owners. The archive includes no game files, mod loader or player saves.

## Credits

- **[HsJohnY](https://github.com/HsJohnY)** — Creator of the original [BellheartArena](https://github.com/HsJohnY/BellheartArena) mod (gameplay design, playtesting, and direction).
- **bruh777x** — English translation fork (translated UI, boss roster, Wishwall text, build/test scripts, documentation, and English font/layout adjustments).
