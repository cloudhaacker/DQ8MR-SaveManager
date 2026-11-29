using System;
using System.IO;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // Where the game keeps its saves, worked out from StorageAccessor and the toolkit's SaveScreen (see docs/save-format.md).
    //
    //   <persistentDataPath>/savedata.bin                 system save (sound options, user id); not an adventure log
    //   <persistentDataPath>/savedata<N>.bin              memory card 1, slot N
    //   <persistentDataPath>/savebank<B>/savedata<N>.bin  memory card B (2 to 4)
    //
    // Slot numbers follow the game's eSaveCommonProcess: 0-2 the three adventure logs, 3 the quick save
    // (suspend), 4 the autosave, 5 a backup the game keeps of clear data.
    internal static class SaveFolder
    {
        public const int Banks = 4;
        public const int SlotCount = 6;

        public static string Root
        {
            get { return Application.persistentDataPath; }
        }

        public static string SystemFile
        {
            get { return Path.Combine(Root, "savedata.bin"); }
        }

        // bank is 1-based, the way the game's menus number memory cards.
        public static string BankFolder(int bank)
        {
            return bank <= 1 ? Root : Path.Combine(Root, "savebank" + bank);
        }

        public static string SlotFile(int bank, int slot)
        {
            return Path.Combine(BankFolder(bank), "savedata" + slot + ".bin");
        }

        // The game numbers memory cards from 0 ("Memory Card 0" is the main folder); bank here is 1-4.
        public static string CardLabel(int bank)
        {
            return "Memory Card " + (bank - 1);
        }

        public static string SlotName(int slot)
        {
            switch (slot)
            {
                case 0: return "Slot 1";
                case 1: return "Slot 2";
                case 2: return "Slot 3";
                case 3: return "Quick save";
                case 4: return "Autosave";
                case 5: return "Clear-data backup";
                default: return "Slot ?" + slot;
            }
        }

        // The memory card the game is pointed at right now (iTitleUI.backupSaveSetting; 0 and 1 both mean card 1).
        public static string ActiveBank()
        {
            return GameApi.Safe(() =>
            {
                int raw = Convert.ToInt32(GameApi.Get(null, GameApi.Find("iTitleUI"), "backupSaveSetting"));
                return CardLabel(raw <= 1 ? 1 : raw) + " (raw " + raw + ")";
            });
        }

        public static bool IsKnownSaveName(string fileName)
        {
            if (fileName == "savedata.bin") return true;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (fileName == "savedata" + slot + ".bin") return true;
            }
            return false;
        }
    }
}
