# How Dragon Quest VIII Masterpiece Reborn stores its saves

Findings from reading the game's code (`Assembly-CSharp.dll`, game version 2.5.1, Masterpiece Reborn toolkit as of 2026-10-26) with the Mono.Cecil tools in `tools/`. Release 0.1.0 confirmed the layout on a real Windows 11 save folder on 2026-11-28 (8 saves across memory cards 1 and 2, every header and checksum valid).

## Where the files are

Everything lives in Unity's `Application.persistentDataPath`. The game builds every path from it (`StorageAccessor.getBinaryFilename`, `getBinaryFilenameFromSlot`, and `GooglePlayDownloader.GetExpansionFilePath`, which despite its name just returns the same folder).

On Windows this is `%USERPROFILE%\AppData\LocalLow\Square Enix\DQ8MR` (confirmed). Under Wine it is the same path inside the Wine prefix. The mod prints the real path at startup, so nobody has to guess.

| File | What it is |
|---|---|
| `savedata.bin` | System save (`CSystemSaveData`): sound options, user id, present codes. Not an adventure log. |
| `savedata0.bin` … `savedata2.bin` | Adventure logs 1 to 3 on memory card 1 |
| `savedata3.bin` | Quick save ("suspend") |
| `savedata4.bin` | Autosave |
| `savedata5.bin` | Named `ClearDataBackupSlot` in the code, but see "Slot 5" below |
| `savebank2/`, `savebank3/`, `savebank4/` | Memory cards 2 to 4, each holding its own `savedata0.bin` … `savedata5.bin` |

Slot numbers come from the game's enum `eSaveCommonProcess`: `Slot01=0, Slot02=1, Slot03=2, SuspendSlot=3, AutoSlot=4, ClearDataBackupSlot=5`.

### Memory cards (banks)

The original game already supports several save banks through the static field `iTitleUI.backupSaveSetting`: 0 or 1 means the main folder, 2 and up mean `savebank<N>`. The Masterpiece Reborn toolkit turns these into "Memory Card 1–4" (`SaveScreen.Banks = 4`, `SaveScreen.StorageBank(i) = i + 1`). `StorageAccessor.saveBinary` and `loadBinary` read the field each time, which is how the toolkit's save and load screens switch cards: they set the field, call the game's own save or load, and restore it.

Other files seen in the folder: `dq8mr-settings.bin` (7 bytes, Masterpiece Reborn settings), `output_log.txt` (Unity's log), and the folders `Crashes/` and `Unity/`.

### Slot 5

The game's own save routine refuses slot 5 (`SaveCommonProcess.StartSave` asserts the slot is not `ClearDataBackupSlot`), no menu lists it, and the end-of-game save lets the player pick a normal slot. On John's Windows machine `savedata5.bin` holds a hero called "Hero", level 2, 0:00 play time, map 0, dated 2026-08-21: it looks like a leftover rather than anything the player made. So slot 5 cannot be loaded or saved by the game; treat it as a read-only extra.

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
- `ChoiceDialogScreen` (yes/no prompts), `NameEntryScreen` (for named saves later), `MenuHooks`, `Feature`, `ISubScreen`.
- The toolkit's screens are drawn with Unity's immediate-mode GUI through `OverlaySkin`, not with the game's NGUI widgets, which should make adding our own rows much safer than DualScreenBridge's NGUI work.
