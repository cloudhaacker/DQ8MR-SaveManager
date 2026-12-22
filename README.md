# DQ8MR Save Manager

A [MelonLoader](https://github.com/LavaGang/MelonLoader) mod for **Dragon Quest VIII: Masterpiece Reborn** that adds save management **inside the game's own menus**, so it feels like part of the game rather than an outside tool.

> **Version 1.0.0.** Copy, move, delete, restore and load saves across all four memory cards. It never overwrites a save, and every deleted save is kept so you can restore it in game. More features are planned (see Goals).

## Features

- **Copy** and **move** saves into empty slots on any memory card, checked byte for byte.
- **Delete** saves safely: they go to **Recently deleted**, where you can **restore** them.
- **Delete forever** or **Empty recently deleted** when you want the space back (both ask twice).
- **Load** any save from inside the game: the game returns to the title and loads it for you.
- Reach it from the game's own **Save** screen (the **Manage saves** button), from **Misc > Save manager**, or from the **Mods** screen when [Mod Haacks](https://github.com/cloudhaacker/DQ8MR-Mod-Haacks-Menu) is installed.
- Looks and works like the game's own menus, with controller, keyboard and mouse.
- Works on Windows, and on Linux or Android through Wine/Proton (tested on an AYN Thor with DroidDeck).

## Who made this

[cloudhaacker](https://github.com/cloudhaacker) has the ideas, does the design and tests every release on real hardware. The code is written by Claude, Anthropic's AI assistant. We say this plainly in every README, release note and post.

## Goals

**Done (1.0.0):** copy, move, delete, restore, erase backups, load from in game, a way in from the game's Save screen.

**Planned:**
- A save details view: party, portraits, HP/MP, equipment, spoiler-safe story progress
- The Manage saves button on the game's other save screens (church, after the ending, title Load/New Game)
- A "Cleared" badge for finished-game saves
- Overwriting a slot on purpose, with an extra acknowledgement and an automatic backup
- Extra storage slots the game itself doesn't show (a backup card, many slots)
- Named saves

**Always:**
- Inside the game's own menus, built on the Masterpiece Reborn toolkit's menu framework
- Saves are precious: every write first copies the original aside, and nothing is ever overwritten without a backup
- Runs wherever the game runs: Windows, and Linux or Android through Wine/Proton (tested on an AYN Thor with DroidDeck)
- Independent of other mods; it does not need or touch DualScreenBridge

## Progress

| Version | What it does | Status |
|---|---|---|
| 0.1.0 | Read-only: logs the save folder and every slot (file, size, date, hero, level, play time, place) when the title Load screen opens | Tested on Windows 11 (2026-11-28): works |
| 0.2.0 | "Save manager" row in the Misc menu opens a view-only screen of every memory card's saves | Tested on the AYN Thor (Wine 11, with DualScreenBridge running) 2026-11-29: works |
| 0.3.0 | Pop-up menu; copy Slot 1–3 saves into empty Slots 1–3 on any card, verified byte for byte | Tested on Windows 11 2026-11-29: copied save loads and plays |
| 0.4.0 | Delete: moves the save into `SaveManagerBackups`, with a note on how to restore it | Tested on Windows 11 and the AYN Thor 2026-11-29: delete works, restoring by hand works |
| 0.5.0 | Move: verified copy, then the original goes to `SaveManagerBackups` | Tested on Windows 11 2026-11-29: works |
| 0.6.0 | Deleted page: the 10 newest kept saves, with Restore | Tested on Windows 11 2026-11-29: restore works; tab labels need a fix |
| 0.6.1 | Matches the game's own screens: Memory Card 0–3, the game's tabs and row wording, Recently deleted as a button | Works on Windows and the Thor |
| 0.6.2 | Originals of moves kept separately (`SaveManagerBackups/moved`); Delete forever on one kept save; Empty recently deleted. Erasing always asks twice | Works on Windows and the Thor (2026-11-29) |
| 0.6.3 | Controller-friendly buttons: down past the rows reaches Recently deleted, Back and Empty; left/right moves between them and on to the next page | Works on the Thor (2026-11-29) |
| 0.7.0 | **Manage saves** button on the game's own Save screen (down past the quick save), opening the Save Manager on that card | In 1.0.0 |
| 0.7.1 | Joins the [Mod Haacks](https://github.com/cloudhaacker/DQ8MR-Mod-Haacks-Menu) Mods screen when it's installed (the Misc row moves there); without it, nothing changes | In 1.0.0 |
| 0.8.0 | **Load** a save from inside the game: the game asks "Return to title?", and on Yes the chosen save loads straight from the title | In 1.0.0 |
| 1.0.0 | First public release: DLL renamed to `DQ8MRSaveManager.dll`, release zip with install notes, blank placeholder saves show "No location" | Built, full test on Windows and the Thor before posting |

See [CHANGELOG.md](CHANGELOG.md) for details and [HANDOFF.md](HANDOFF.md) for the full project state.

## Installing

Needs Dragon Quest VIII: Masterpiece Reborn 2.5.1 (PC) and MelonLoader 0.5.7.

1. Install MelonLoader 0.5.7 into the game folder (the folder holding `DQ8MR.exe`).
2. Download `DQ8MRSaveManager-X.Y.Z.zip` from [Releases](https://github.com/cloudhaacker/DQ8MR-SaveManager/releases) and copy `DQ8MRSaveManager.dll` into the game's `Mods` folder.
   - Updating: copy the new `DQ8MRSaveManager.dll` over the old one.
   - Coming from 0.8.0 or older: delete the old `DQ8MRSaveManager-verX.Y.Z.dll` first (older builds had the version in the file name).
3. In game: pause menu > **Save** > **Manage saves**, or pause menu > **Misc** > **Save manager**.
4. If something goes wrong, `MelonLoader/Latest.log` has every step, on lines starting with `[DQ8MR_Save_Manager]`.

Uninstall: delete `DQ8MRSaveManager.dll`. Your saves are untouched; kept backups stay in `SaveManagerBackups` until you delete them.

## Restoring a deleted save

In game: open the Save Manager, choose **Recently deleted** under the slot list (down past the Autosave, or right from Memory Card 3), pick the save and choose Restore.

By hand: deleted saves are not erased unless you ask for it (see below). They are moved into the `SaveManagerBackups` folder inside the game's save folder (on Windows `%USERPROFILE%\AppData\LocalLow\Square Enix\DQ8MR`), one folder per delete, named by date and time. Inside, `card1` to `card4` hold saves from the game's Memory Card 0 to 3. Each one has a `where-these-came-from.txt` listing the original path. To restore a save, close the game and move the file back to that path.

When you move a save, the original is kept too, in `SaveManagerBackups/moved`. It isn't listed under Recently deleted, because the move has already been checked byte for byte; it's there just in case.

## Erasing kept saves for good

Kept saves stay until you remove them; the mod never clears them on its own. On the Recently deleted page:

- Pick a kept save and choose **Delete forever** to erase just that one.
- Choose **Empty recently deleted** (go down past the last row onto Back to memory cards, then right) to erase everything the mod has kept, including the originals of moves.

Both ask twice, and both questions start on No. They only ever touch `SaveManagerBackups`, never your memory cards.

## How it works

The game keeps every save as a separate file in Unity's save folder (`Application.persistentDataPath`): `savedata0.bin` to `savedata5.bin` for memory card 1 and `savebank2/` to `savebank4/` for memory cards 2 to 4. Each file carries its own checksum and nothing else indexes the slots, which is what should make copying and moving safe. The full write-up, including how we found it, is in [docs/save-format.md](docs/save-format.md).

The mod reaches the game's code by name at runtime (reflection), so a game or toolkit update is less likely to break it, and anything it cannot find is logged instead of crashing the game. The one exception is the screen itself, which plugs into the toolkit's `ISubScreen` interface so the Misc menu can open it like its own screens. The toolkit marks that interface internal; `build.sh` makes a build-only copy of the game code with everything public (`tools/Publicize.cs`) to compile against, and Mono allows the result at runtime.

## Building from source

You need the Mono C# compiler (`mcs`; on Debian/Ubuntu `apt-get install mono-mcs mono-devel`), the game's `DQ8MR_Data/Managed` folder and its `MelonLoader` folder:

```
./build.sh /path/to/DQ8MR_Data/Managed /path/to/MelonLoader out
```

This produces `out/DQ8MRSaveManager.dll` (the version is inside the DLL) and the release zip `out/DQ8MRSaveManager-X.Y.Z.zip` (the DLL plus `dist/README.txt`). Game files and MelonLoader files are never committed to this repository.

### Reading the game's code

`tools/` has three small Mono.Cecil programs used to explore the game (build each with `mcs -r:Mono.Cecil.dll <file>.cs`; `Mono.Cecil.dll` ships with MelonLoader):

- `Explore.exe <dll> <dir> ns|members|il|str|calls ...`: list types, list a type's members, dump a method's IL, find string literals, find callers
- `IlDump.exe` and `IlFind.exe`: the older tools from DualScreenBridge

## Repository layout

```
src/        the mod's C# source
tools/      code-reading helpers
docs/       findings about the game
dist/       files that go in the release zip
build.sh    build script
HANDOFF.md  project state, read first when picking the project up
```

## License

[MIT](LICENSE): anyone may use, change and share this, as long as the copyright notice stays.
