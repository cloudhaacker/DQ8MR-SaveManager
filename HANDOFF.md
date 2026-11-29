# DQ8MR Save Manager: project state and handoff

Read this first when picking the project up in a new session.

## Current state (2026-11-28)
- Latest DLL: **0.6.3** (controller navigation to the bottom buttons, John's idea after testing 0.6.2). Thor test 2026-11-29: Recently deleted, Delete forever and Empty all worked, navigation "much smoother" (John). The DroidDeck bundle had no crashes and a clean exit; it did not include MelonLoader's Latest.log, so the result is from John's report. Copy and move not retested (unchanged since 0.6.1). Next: 0.7.0.
- 0.6.2 (moved originals in `SaveManagerBackups/moved`; Delete forever; Empty recently deleted; double confirm). Built 2026-11-29, local file tests pass (move, delete, erase one, the guard refusing a real slot and a `..` path, erase all leaving unknown folders alone). Windows test 2026-11-29: move original in `moved\`, delete listed, No at each question kept things, Delete forever erased one and tidied its folder, Empty showed 2 kept + 3 originals and erased 11 files; cards untouched. Thor test done with 0.6.3.
- 0.6.1 (match the game's screens). Tested 2026-11-29 on Windows and the Thor (Wine 11): layout matches the game, and copy, move, delete and restore (including the pick-a-slot restore) all worked with no errors or crashes.
- 0.6.0 (Deleted page + Restore). Windows test 2026-11-29: Deleted page listed both kept saves with the right labels; deleted card 2 Slot 3, restored it straight to its empty slot, "(restored)" shown; No at a restore confirm did nothing. Thor test pending.
- 0.5.0 (Move) tested on Windows 2026-11-29: card 3 Slot 1 -> card 2 Slot 3, identical copy, original in `SaveManagerBackups/2026-11-29_11-36-01/card3/`. Thor test folded into 0.6.0 (John's call).
- 0.4.0 (Delete = move to SaveManagerBackups) tested 2026-11-29: Windows deleted card 3 Slot 1 into `SaveManagerBackups/2026-11-29_10-57-31/card3/`, John moved it back by hand and the game showed it again; "No" at the confirm left it alone. Thor: card 2 Slot 2 deleted, backup present in the Wine prefix. No errors either side.
- 0.3.0 (Copy into empty Slots 1-3) tested on Windows 11 2026-11-29: copied card 1 Slot 3 to card 3 Slot 1 (73200 bytes, identical), loaded the copy from card 3 and played (the game then wrote its own autosave on card 3), "No" at the confirm wrote nothing, Autosave showed Copy greyed. Thor test of 0.3.0 still to do.
- 0.2.0 (view-only Save Manager screen in the Misc menu) tested on the Thor 2026-11-29 (Wine 11, alongside DualScreenBridge 0.7.0): row added, screen opened on the active card (2), cards 1-4 switched, Back closed it, game played normally afterwards (walking, battles, maps); John: everything fits. No warnings, no crashes. Wine save folder: `C:/users/steamuser/AppData/LocalLow/Square Enix/DQ8MR`. 0.1.0 (save report) tested on Windows 11 2026-11-28: works; all 8 saves read with valid checksums, names, levels, times and places.
- License: MIT (John's choice, 2026-11-28).
- Log prefix is `[DQ8MR_Save_Manager]` (MelonLoader turns spaces into underscores).
- Next (agreed 2026-11-29): 0.7.0 a "Manage saves" way in from the game's own Save screen, if the toolkit allows it cleanly; 0.8.0 Load from in game as quit-to-title-and-load (confirm first, No selected); then the save details view. Goal (John): everything should look like it was always part of the game. John is asking on Discord for a cleared save to confirm the Cleared badge.
- Polish to do later: on the Thor card 1's quick save and slot 5 are both a blank placeholder (hero "Hero" Lv 2, 0:00, map 0 "no.0 NoName", same 2026-10-28 23:30:45 time); the screen shows the raw "no.0 NoName" for it.
- Game code: John uploaded a newer Managed folder 2026-11-28 (toolkit build 2026-11-20, 769 types, `Assembly-CSharp.dll` 9.8 MB). Save paths and `TitleLoadScreen.Enter(bool)` unchanged, so 0.1.0 needs no rebuild.
- After that: choose the hook point together (title Load screen, in-game save screen, or a Mod Options entry) and show John a mock-up before building any screen.

## Working agreements
- John has the ideas, designs and tests; Claude writes the code and explains in plain language. Say so plainly in READMEs, release notes and posts.
- One fix per release (small bundles only if John agrees). Each release: bump `Version` in `src/SaveManagerMod.cs`, update this file and `CHANGELOG.md`, commit, push, send John `DQ8MRSaveManager-verX.Y.Z.dll`.
- Read John's logs in full before diagnosing. Start each reply with one sentence saying what comes next. John is still learning GitHub: explain any steps he has to take there.
- Must work wherever the game runs: Windows and Wine/Proton (AYN Thor via DroidDeck Dual Screen, x86-64 Steam client, Wine 11). Use `Path.Combine` and `Application.persistentDataPath`, never hard-coded drive letters or slashes.
- Separate from DualScreenBridge: no shared code at runtime, no dependency either way.

## Safety rules (from DualScreenBridge's lessons)
- Never disturb the live game. Add UI only through the toolkit's own patterns (`MenuHooks`, `Feature`, `ISubScreen`, `ChoiceDialogScreen`); never poke NGUI, `UICamera.PushInterface/PopInterface/LockInput` by hand.
- Wait 2.5 s around boot, save loads and fights before touching anything.
- Saves are precious: before any write, copy the original aside; never overwrite without a backup. Copy, delete and move come one at a time, each with a confirm prompt and an automatic backup.
- Log generously, one clear line per event.

## Setup
- Game: DQ8MR (Masterpiece Reborn), Unity 2017.4.8f1, Mono, x64, game version 2.5.1. MelonLoader 0.5.7 Open-Beta with HarmonyX.
- The Masterpiece Reborn toolkit (`DQ8MR.Mods.Toolkit`, about 238 types) is compiled into the game's own `Assembly-CSharp.dll`. The game folder keeps older copies (`Assembly-CSharp.dll.v0.6.1`, `.v0.6.2`), so the toolkit changes between Masterpiece Reborn releases: reach it by reflection and check for missing pieces.
- Build: `./build.sh MANAGED_DIR MELONLOADER_DIR out` (needs `mcs` and `mono`). It publicizes `Assembly-CSharp.dll` into `out/ref/` (build-only) so `SaveManagerScreen` can implement the toolkit's internal `ISubScreen`. Tested 2026-11-28: Mono loads a type implementing an internal interface, but blocks direct calls to internal methods (MethodAccessException), so everything else goes through reflection (`ToolkitUi`). Code reading: `tools/Explore.cs` (see README).

## What we know (details in docs/save-format.md)
- Saves live in `Application.persistentDataPath`: `savedata.bin` (system), `savedata0-5.bin` (card 1: slots 1-3, quick save, autosave, clear-data backup), `savebank2-4/savedata0-5.bin` (cards 2-4).
- Active card: static `iTitleUI.backupSaveSetting` (0/1 = card 1). The toolkit's screens set it around the game's own save/load calls.
- File = 32-byte header (`D9sv`, length, version 100, MD5 of body) + BinaryFormatter `CDqSaveData`. No slot or path inside, no index elsewhere: files should be copyable byte for byte.
- `CloudWrapper` is the mobile version's Google Drive client, only run from the Communication menu on request. No background sync, no Steamworks.
- Toolkit screens draw with Unity IMGUI via `OverlaySkin`, not NGUI.

## Release history
- 0.6.3 (2026-11-29): `RowCount` is rows + 1 (the bottom button row). `_bottomCol` picks Back (0) or Empty (1) on the Deleted page; left/right past either end changes page. Page changes from the bottom row stay on the bottom row; `LeaveDeletedPage` returns to the active card with the cursor on the Recently deleted button.
- 0.6.2 (2026-11-29): three changes in one release (John agreed). `FileOps.MoveToBackup(..., moved)` puts move originals under `SaveManagerBackups/moved/<stamp>/card<N>/`. `BackupStore.List` scans both roots; the screen hides Reason "Moved away" (new folder or 0.5.0-0.6.1 "original of" notes). `FileOps.Erase(path)` and `FileOps.EraseAll(out files)` are the only real deletes; both check `InsideBackups` on the full path, EraseAll only removes date-named folders, Erase tidies an emptied stamp folder. Screen: kept-save menu Restore / Delete forever / Cancel; Empty button at the right of the bottom row (click id 25, or cursor = list count); `_eraseStep` gives two confirms, both default No.
- 0.6.1 (2026-11-29): numbering follows the game (`SaveFolder.CardLabel(bank)` = "Memory Card " + (bank-1); backup folders stay `card1-4`). Full-width `DrawBankSelector` (680). Rows use `SaveScreen.SlotTitle(bankIndex, slot)`, `SaveScreen.Describe(path, ModLog.Main, out line1, out line2, out place)` and `PartyTabs.DrawLabel` at SaveScreen.Draw's positions (title/place/line1 left style, line2 right style; flags true/false/true/false), plus `Loc.M("(read-only)")` on the autosave. Recently deleted moved to a button at PanelY+504 (click id 24).
- 0.6.0 (2026-11-29): `BackupStore.List` reads `SaveManagerBackups/<stamp>/card<N>/savedata<slot>[_n].bin` and the note's blocks (`now:` -> reason; `restored`/`from:` -> restored), newest first. Screen page 4 = Deleted (own tab drawn after a 540-wide `DrawBankSelector`, click id 24; card tabs get bank -1 there), 10 entries, scroll window of 5. `FileOps.Restore` = `CopyVerified` (shared with Copy/Move) + a `restored` block in the note; a quick save only restores to its own empty quick save slot.
- 0.5.0 (2026-11-29): `FileOps.Move` = `Copy` (all its checks) then `MoveToBackup` of the original and its `.ds3party`; if Copy refuses, nothing else happens. Menu Copy/Move/Delete/Cancel; when Copy/Move are unavailable the cursor starts on Cancel.
- 0.4.0 (2026-11-29): `FileOps.Delete` (Slots 1-3 and quick save; not the autosave): `File.Move` into `SaveManagerBackups/<yyyy-MM-dd_HH-mm-ss>/card<N>/` (unique name if taken), verifies the original is gone and the backup has the same size, moves the `.ds3party` too, appends to `where-these-came-from.txt`. Menu Copy/Delete/Cancel; delete confirm defaults to No. Pop-up height uses `GUIStyle.CalcHeight`.
- 0.3.0 (2026-11-29): `FileOps.Copy`: refuses unless destination absent (checked twice); reads source, checks it with the game's `CheckFile`, writes `<dst>.smtmp` (CreateNew), reads back and compares bytes, renames to dst, keeps the source's write time, re-checks; carries `.ds3party`, moves a stale destination `.ds3party` to `SaveManagerBackups/<time>/cardN/`. Screen modes Browse/Menu/Pick/Confirm/Message; Confirm defaults to No. Build now also references UnityEngine.TextRenderingModule; the game's mscorlib has no `Flush(bool)`.
- 0.2.0 (2026-11-28): Harmony postfix on `MiscScreen.BuildOptions` inserts a `MiscScreen.Option("Save manager", null, screen)` before "Quit to Title". `SaveManagerScreen` (ISubScreen) mirrors the toolkit Save screen layout (panel 760x554 at 260,83; `SaveScreen.DrawBankSelector`; 5 rows of 70 every 80), reads one slot per frame, logs open/close/card/pick. Tick returns false on Back. Any exception closes the screen and logs once.
- 0.1.0 (2026-11-28): read-only report. Logs the save folder at startup; on `TitleLoadScreen.Enter` (Harmony postfix) waits 2.5 s and logs all 4 cards × 6 slots, one file per frame. Falls back to the `TitleNGUI` scene load if the toolkit hook is missing.

## Decisions
- 2026-11-29 (John): originals of moves are mostly redundant (verified copy) but still kept, in `SaveManagerBackups/moved`, not listed in Recently deleted. Add Delete forever (one kept save) and Empty recently deleted (everything, including moved originals), each with a double confirm. Bundled into 0.6.2.
- 2026-11-29 (John): Recently deleted page with Restore, planned for 0.6.0 after Move (0.5.0). Keep every deleted save (no automatic pruning); show the newest 10 in game; maybe an "Empty recently deleted" with double confirm later. Restore goes to the original slot if empty, otherwise an empty slot of the player's choice; never overwrites.
- 2026-11-29 idea (John): a save details view (party members with portraits, HP/MP, level, equipment, gold, story progress / next goal). Investigate what CDqSaveData/CUserData expose and whether the toolkit's face textures (Ds3Faces, PartyTabs) can be reused; story text must be spoiler-safe and probably opt-in. Leads for story progress: the toolkit already names some story flags (`Ds3SaveMigration`: KalderashaNight 856, TowerFirst 851, StoryChapter 12, ...); the game's own Party Talk (`PressPartyTalk`) picks a hint from story flags and might be reusable as the game's own "where am I" line; also look for a public DQ8 flag list. Flags are probably mostly in story order with optional side events mixed in; check before relying on "last flag".
- 2026-11-29 (John): pick card then slot; overwriting waits until later and will need an extra acknowledgement; actions open from a pop-up menu with big options, not a button row.
- Idea for later (John): extra slots/cards the game can't see (a backup card, up to ~99 slots) for storage; copy back to a real slot to play.
- 0.3.0 copies only Slot 1-3 to Slot 1-3. Quick save and autosave hold resume data (`SaveCommonProcess.SetSuspendData`; normal saves call `CSuspendData.InitResumeData`), and the autosave can have the slot 5 companion; check how a normal slot loads such a file before allowing them as sources.
- Mock-up approved 2026-11-28: Misc menu row first, title screen later; Delete prompt defaults to No and keeps a backup.
- Separate Save Manager screen (not buttons inside Load/Save), so saves can't be deleted by accident while loading or saving (John, 2026-11-28).
- Slot 5 is the autosave's companion (written/read with the autosave when story flag 711 is set). Not shown as its own row; copy, move and delete carry it with the autosave. Earlier "game never uses it" note was wrong.
- Cleared games: show a badge when `FileAttr == 1` (set by the game when flag 601 is on). Needs confirming with a cleared save.
- Copy, move and delete must also handle the toolkit's `savedata<N>.bin.ds3party` side file.

## Findings for 0.7.0 (Manage saves from the Save screen), 2026-11-29
- The pause menu's Save view is the toolkit's `SaveScreen`, run by `MenuOverlay` (view 3): `Enter()`, `int Tick()` (< 0 closes it), `Draw(OverlaySkin)`. Other save screens exist and could get the same door later: `ChurchScreen`, `EndingSaveScreen`, `TitleLoadScreen`.
- Same panel as ours (260, 83, 760x554), 5 rows from y+106 step 80, so the strip at y+504 is free. Its pop-ups (`DrawConfirm` 560x190, `DrawMessage` 520x110) are centred in the panel, with no full-screen dim, and don't reach y+504.
- `SaveScreen.Tick`: when `_saveBank`, `_message` or `_confirming` is set, it handles those first. Otherwise: cancel returns -1; clicks 20-23 change `_bank` (then `Refresh()`); clicks 0-3 pick a row; up/down move `_cursor` over 0-3 (mod 4); confirm on an empty row saves, on a used one asks to overwrite.
- `NavInput` keeps repeat state per instance (`_lastX/_lastY/_repeatAt`); confirm and cancel are per frame. So a second NavInput of our own, read every frame, sees the same moves; when we skip the original we must still call its `_input.Read` so it stays in step.
- `Clicks.Take()` clears `_id`; `_id`/`_frame` can be read by reflection to peek at a click without taking it.
- Plan: a Harmony prefix on `SaveScreen.Tick` and a postfix on `Draw`. A "Manage saves" button sits at y+504, reached with down from the quick save or up from Slot 1, or by tapping it. It opens SaveManagerScreen on the Save screen's `_bank`; while that's open, the prefix runs it and the Draw prefix draws it instead. On close, `Refresh()` the Save screen.

## Open questions
- Title-screen door (TitleMenu has 4 fixed items) comes in a later release.
