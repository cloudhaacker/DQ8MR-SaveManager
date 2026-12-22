# Changelog

cloudhaacker has the ideas, designs and tests; Claude writes the code.

## 1.0.0 (2026-12-22) — First public release

Everything from 0.1.0 to 0.8.0, ready to share:

- The DLL is now simply **DQ8MRSaveManager.dll**, so updates just replace it. The version is inside the DLL and in the zip's name. If you used 0.8.0 or older, delete the old `DQ8MRSaveManager-verX.Y.Z.dll`.
- Release zip with a short install note (`README.txt`).
- Blank placeholder saves show "No location" instead of the game's internal "no.0 NoName".
- README rewritten for players; Nexus page text added (`docs/nexus-page.bbcode.txt`).

## 0.8.0 (2026-12-01) — Load from inside the game

- A save's menu now starts with **Load**, available for any save that reads correctly. Copy is still the option selected first.
- Load asks first (No is selected): anything not saved will be lost. Then the game asks its own "Return to title?" question.
  - **No:** nothing happens and the load is forgotten.
  - **Yes:** the game goes to the title, skips the logo movie, presses Start, and loads the chosen save straight away.
- How it works: the Save Manager uses the toolkit's own steps — Misc's Return to title, and the title Load screen's `Load` — and walks the title screen the way the toolkit's own self-test does. The game is never swapped to another save while it's running.
- Safety: a pending load only lives while the "Return to title?" question is up or the game is on its way to the title, so it can't fire later by surprise. If anything doesn't happen in time or the game refuses the save, the load is dropped and the title screen is left for you to use by hand. Every step is logged as `load:`.
- Includes 0.7.0 and 0.7.1, which hadn't been fully tested yet.

## 0.7.1 (2026-11-30) — Joins the Mods screen

- If [Mod Haacks](https://github.com/cloudhaacker/DQ8MR-Mod-Haacks-Menu) (0.3.0 or later) is installed, the Save Manager puts its page on the Mods screen as **Save manager**, and the Misc menu no longer gets its own Save manager row.
- Without Mod Haacks, nothing changes: the Misc row stays.
- Mod Haacks is found by name (its `ModsMenu.Register`, API version 1), so neither mod needs the other. If Mod Haacks is there but doesn't take the page, the Misc row stays and the log says so.
- Includes 0.7.0 (Manage saves on the Save screen), which hadn't been tested yet; one DLL covers both.

## 0.7.0 (2026-11-29) — Manage saves from the game's Save screen

- The pause menu's Save screen gets a **Manage saves** button under its slots, in the same place and style as the Save Manager's Recently deleted button.
- Reach it with down past the quick save, up from Slot 1, or a tap. Left/right on it still changes card.
- It opens the Save Manager on the card you were looking at. Back returns to the Save screen, which re-reads its slots so changes show at once.
- The Save screen's own saving and "Overwrite?" questions are untouched; the button can't be chosen while they're showing.
- If the hook ever fails, it switches itself off and logs why; the Save screen keeps working as normal, and the Misc menu row still works.

## 0.6.3 (2026-11-29) — Buttons you can reach with a controller

- On a memory card page, going down past the Autosave selects the **Recently deleted** button. Left/right still changes card and keeps the cursor on the button.
- On Recently deleted, going down past the last kept save selects **Back to memory cards** first (the safe choice); right moves to **Empty recently deleted**. Left from Back goes on to Memory Card 3, right from Empty wraps to Memory Card 0, so left/right still reaches every page.
- Coming back from Recently deleted puts the cursor on the Recently deleted button.
- No change to what any action does.

## 0.6.2 (2026-11-29) — Erasing kept saves, and moves kept apart

Three small changes in one release (cloudhaacker's call, since each is easy to test on its own).

- Moving a save still keeps the original, but now in `SaveManagerBackups/moved` instead of next to deleted saves. Recently deleted lists only saves you deleted. Originals kept by 0.5.0–0.6.1 stay where they are, just no longer listed.
- New **Delete forever** in a kept save's menu on Recently deleted: erases that one save (and its party file) for good.
- New **Empty recently deleted** button next to Back to memory cards (the cursor reaches it by going down past the last row): erases everything the mod has kept, including the originals of moves. Folders the mod didn't make are left alone.
- Both ask twice ("...forever?", then "Are you sure? This can't be undone."), and both start on No. Both refuse to touch anything outside `SaveManagerBackups`, checked on the full path every time.
- Every erase is logged with the full path of each file or folder removed (`erase:` and `erase all:` lines).

## 0.6.1 (2026-11-29) — Looks like the game's own screens

- Memory cards are numbered 0–3, like the game's Save, Load and New Game screens (earlier versions said 1–4). Messages and the log use the same numbers.
- The four memory card tabs are the game's own, full width and easy to read, exactly as on its Save screen.
- Rows use the game's own wording and layout: "Slot 1  (Memory Card 0)", "Lv. 6", "2:09", "Empty", the place in the middle, "(read-only)" on the autosave. The text comes from the toolkit itself, so it stays matched (and translated) if the toolkit changes.
- Recently deleted is now a button under the slot list showing how many saves are kept, e.g. "Recently deleted (2)". Right from Memory Card 3 still goes there; the button (or Back to memory cards) returns.
- No change to how copying, moving, deleting or restoring works.

## 0.6.0 (2026-11-29) — Recently deleted and Restore

- New "Deleted" tab after Memory Card 4 (left/right reaches it too). It lists the 10 newest saves kept in `SaveManagerBackups`, newest first: deleted saves and the originals left behind by Move, with where they came from and when.
- Picking one offers Restore. If its old slot is empty, it goes straight back there after a confirm (No selected first). If the slot has been used since, you choose another empty Slot 1–3 on any card.
- Restore uses the same checked copy as Copy and never overwrites. The backup stays in `SaveManagerBackups` and is marked "(restored)".
- A kept quick save can only go back into its own quick save slot, when that slot is empty.
- Nothing is ever pruned: every kept save stays in the folder; the page just shows the newest 10.

## 0.5.0 (2026-11-29) — Move

- The pop-up menu now offers Copy, Move, Delete and Cancel.
- Move works like Copy (choose an empty Slot 1–3 on any memory card, confirm with No selected first), then clears the original slot.
- The original isn't erased: it goes into `SaveManagerBackups`, the same as Delete. If the copy step fails for any reason, the original stays exactly where it was.
- When Copy and Move aren't available (quick saves), the menu starts on Cancel.

## 0.4.0 (2026-11-29) — Delete

- The pop-up menu now offers Copy, Delete and Cancel.
- Delete asks "Delete … ?" with No selected first, then moves the save (and its party file, if any) into `SaveManagerBackups/<date-time>/card<N>/` in the save folder. Nothing is erased.
- Each backup folder has a `where-these-came-from.txt` saying where every file came from and how to put it back.
- Slots 1–3 and the quick save can be deleted. The autosave can't yet, because of its hidden companion file (slot 5).
- Pop-ups now size themselves to their text, so long messages never run into the buttons.

## 0.3.0 (2026-11-29) — Copy

- Picking a save now opens a pop-up menu with big options: Copy and Cancel.
- Copy lets you choose an empty Slot 1–3 on any memory card, then asks "Copy … to …?" with No selected first.
- Never overwrites: only empty slots can receive a copy, checked again right before writing.
- The copy is written to a temporary file, read back and compared byte for byte with the original, and only then put in the slot. The copy keeps the original's save date.
- The toolkit's party file (`savedataN.bin.ds3party`) is copied along with its save. A leftover one at the destination is moved to `SaveManagerBackups/` in the save folder, never deleted.
- Quick saves and autosaves can't be copied yet: they carry extra "resume here" data that needs checking first.

## 0.2.0 (2026-11-28) — Save Manager screen (view only)

- New "Save manager" row in the in-game Misc menu, just above Quit to Title.
- Opens a screen in the toolkit's own style: memory card selector at the top, then Slot 1–3, Quick save and Autosave with hero, level, play time, place and save date. Saves with the game's finished-game mark show "(Cleared)" (still to be confirmed with a cleared save).
- Left/right or a tap switches memory card; up/down moves the cursor; Back closes.
- No copy, move or delete yet, and nothing on disk is changed. Slot 5 is not listed: it belongs to the autosave.
- Every screen action is logged. If a future toolkit update no longer fits, the screen turns itself off with a warning in the log and the save report keeps working.
- The 0.1.0 save report is unchanged.

## 0.1.0 (2026-11-28) — read-only save report

- First release. Changes nothing on disk.
- At startup, logs the platform, the save folder path and every file in it (memory card folders listed file by file).
- Each time the title screen's Load (or New game slot) screen opens, waits 2.5 seconds and then logs all 4 memory cards × 6 slots: file name, size, modified date, header and checksum result, hero name, level, play time and save location.
- Reads one file per frame, read-only and shared, so the menu does not stutter and the game can still use the files.
