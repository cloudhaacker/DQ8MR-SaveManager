# How Dragon Quest VIII Masterpiece Reborn stores its saves

Findings from reading the game's code (`Assembly-CSharp.dll`, game version 2.5.1, Masterpiece Reborn toolkit build of 2026-11-20) with the Mono.Cecil tools in `tools/`. Release 0.1.0 confirmed the layout on a real Windows 11 save folder on 2026-11-28 (8 saves across memory cards 1 and 2, every header and checksum valid).

## Where the files are

Everything lives in Unity's `Application.persistentDataPath`. The game builds every path from it (`StorageAccessor.getBinaryFilename`, `getBinaryFilenameFromSlot`, and `GooglePlayDownloader.GetExpansionFilePath`, which despite its name just returns the same folder).

On Windows this is `%USERPROFILE%\AppData\LocalLow\Square Enix\DQ8MR` (confirmed). Under Wine it is the same path inside the Wine prefix. The mod prints the real path at startup, so nobody has to guess.

| File | What it is |
|---|---|
| `savedata.bin` | System save (`CSystemSaveData`): sound options, user id, present codes. Not an adventure log. |
| `savedata0.bin` … `savedata2.bin` | Adventure logs 1 to 3 on memory card 1 |
| `savedata3.bin` | Quick save ("suspend") |
| `savedata4.bin` | Autosave |
| `savedata5.bin` | Autosave companion (`ClearDataBackupSlot`), see "Slot 5" below |
| `savebank2/`, `savebank3/`, `savebank4/` | Memory cards 2 to 4, each holding its own `savedata0.bin` … `savedata5.bin` |

Slot numbers come from the game's enum `eSaveCommonProcess`: `Slot01=0, Slot02=1, Slot03=2, SuspendSlot=3, AutoSlot=4, ClearDataBackupSlot=5`.

### Memory cards (banks)

The original game already supports several save banks through the static field `iTitleUI.backupSaveSetting`: 0 or 1 means the main folder, 2 and up mean `savebank<N>`. The Masterpiece Reborn toolkit turns these into "Memory Card 1–4" (`SaveScreen.Banks = 4`, `SaveScreen.StorageBank(i) = i + 1`). `StorageAccessor.saveBinary` and `loadBinary` read the field each time, which is how the toolkit's save and load screens switch cards: they set the field, call the game's own save or load, and restore it.

Other files seen in the folder: `dq8mr-settings.bin` (7 bytes, Masterpiece Reborn settings), `output_log.txt` (Unity's log), and the folders `Crashes/` and `Unity/`.

### Slot 5: the autosave's hidden companion

Slot 5 is written and read **together with the autosave**, never on its own (`SaveDataAccessor.ForNormalImpl.save` / `load` and `have_backup`):

- When the game writes the autosave (slot 4) and story flag 711 is set in it, it also writes `dq_main.PrvSaveData` (the save state from before) into slot 5.
- When the game loads the autosave and flag 711 is set, it loads slot 5 too and keeps it as the "backup" alongside.
- `SaveCommonProcess.StartSave` asserts it is never asked to save slot 5 directly, and no menu lists it.

So slot 5 is not a separate save the player made, and not where a finished game lives. Copy, move and delete must treat it as part of the autosave (bring it along when the autosave has flag 711), and the Save Manager should not show it as its own row. On cloudhaacker's Windows machine it holds a level 2 "Hero" with 0:00 play time from 2026-08-21, an old leftover the current autosave does not use.

(Correction: an earlier version of these notes said the game never touches slot 5. That missed the lower-level autosave code above.)

### Cleared games

`StartSave` sets `FileAttr = 1` when story flag 601 is set, and the game's own save info window reads `FileAttr`. This is very likely the "game cleared" mark. To confirm with a cleared save. The Save Manager can use it to show a "Cleared" badge on any slot.

### Party swap side files

The toolkit's `PartySwap` feature keeps a side file next to a slot: `savedata<N>.bin.ds3party` (in the same card folder). Copying or moving a slot must bring this file along when it exists, and deleting a slot must back it up too.

## Inside a file

Each adventure log starts with a 32-byte header written by `StorageAccessor.SaveFileHeader`:

| Bytes | Content |
|---|---|
| 0–3 | Signature `D9sv` (68, 57, 115, 118) |
| 4–7 | Total file length (Int32) |
| 8–9 | Header version, 100 (UInt16) |
| 10–15 | Zero |
| 16–31 | MD5 of everything after byte 32 |

After the header comes the game's `CDqSaveData` object serialized with .NET `BinaryFormatter` (using the game's `VersionDeserializationBinder`). Files without the `D9sv` signature are an older format with no header; the game still reads them.

**What this means for copying:** the header holds no slot number, path or card number, and nothing else in the save folder keeps an index of the slots. A slot file is self-contained, so a byte-for-byte copy to another slot or card should be valid as long as the copy is complete. This is still to be proven by testing.

Useful values inside `CDqSaveData` for the preview: `UserData.GetName(0)` (hero name), `UserData.GetLevel(0, 1)` (hero level), `PlayTimeSec`, `SaveMapNo` (turned into a place name by `FieldSaveInfo.GetSaveMapName`) and `FileAttr`.

## Cloud saving

`CloudWrapper` is a Google Drive client left over from the mobile version. It only runs from the game's "Communication" menu (`CtrlCommunication.StatusCloudSaveWait*` / `StatusCloudLoadWait*`) when the player asks for a cloud save or load, and it bundles `savedata.bin` plus the slot files of the main folder into one upload. There is no background sync and no Steamworks code in the managed DLLs, so nothing should quietly overwrite files the mod writes. Steam's own cloud could in theory sync the folder from outside the game; the mod does not depend on it either way.

## The toolkit pieces we will build on

- `DQ8MR.Mods.Toolkit.TitleLoadScreen`: the title screen's Load list (5 rows: three slots, quick save, autosave, per memory card). `Enter(bool create)` opens it; `create` is true when picking a slot for a new game. Release 0.1.0 hooks this.
- `DQ8MR.Mods.Toolkit.SaveScreen`: the in-game save list, with `SlotPath`, `Describe` (preview text) and `DoSave`.
- `MiscScreen` (the in-game Misc menu): `Add(msgId, fallback, ISubScreen)` adds a row that opens a sub-screen. The natural in-game door for the Save Manager.
- `TitleMenu`: four fixed items (Continue, New adventure log, Settings, Quit Game; `ItemCount = 4`), so a title-screen entry needs more patching.
- `ChoiceDialogScreen` (yes/no prompts), `NameEntryScreen` (for named saves later), `MenuHooks`, `Feature`, `ISubScreen`.
- The toolkit's screens are drawn with Unity's immediate-mode GUI through `OverlaySkin`, not with the game's NGUI widgets, which should make adding our own rows much safer than DualScreenBridge's NGUI work.
