DQ8MR Save Manager
==================
Save management inside Dragon Quest VIII: Masterpiece Reborn's own menus:
copy, move, delete, restore and load saves, with every deleted save kept so it
can be restored.

Ideas, design and testing: cloudhaacker. Code: Claude (Anthropic's AI assistant).

Needs
-----
- Dragon Quest VIII: Masterpiece Reborn, game version 2.5.1 (PC)
- MelonLoader 0.5.7

Install
-------
1. Copy DQ8MRSaveManager.dll into the game's Mods folder
   (the folder next to DQ8MR.exe that MelonLoader created).
2. Start the game.

Updating: copy the new DQ8MRSaveManager.dll over the old one.
Uninstall: delete DQ8MRSaveManager.dll. Your saves are not changed.

Where to find it in the game
----------------------------
- Pause menu > Save: the "Manage saves" button under the slots.
- Pause menu > Misc > "Save manager"
  (or on the Mods screen, if Mod Haacks is installed).

Your saves are safe
-------------------
- Copy and move only go into empty slots, and every copy is checked byte for byte.
- Deleted saves are never erased: they go to Recently deleted, in the
  SaveManagerBackups folder inside the game's save folder:
    Windows: C:\Users\<you>\AppData\LocalLow\Square Enix\DQ8MR\SaveManagerBackups
- Only "Delete forever" and "Empty recently deleted" erase anything, and both ask twice.

More: https://github.com/cloudhaacker/DQ8MR-SaveManager
