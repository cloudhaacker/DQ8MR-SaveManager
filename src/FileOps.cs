using System;
using System.IO;
using MelonLoader;

namespace DQ8MRSaveManager
{
    // Every change the Save Manager makes to the save folder goes through here.
    //
    // Rules (saves are precious):
    // - Never overwrite: a copy only goes into a slot with no save file. The check is made again right before writing.
    // - Write to a temporary file first, read it back and compare it byte for byte with the original, and only then give
    //   it the slot's name. A failed or interrupted copy leaves at most a ".smtmp" file, never a half-written save.
    // - Anything that has to move out of the way (such as a leftover party file from an older save) goes to
    //   SaveManagerBackups/<date-time>/ in the save folder, never deleted.
    internal static class FileOps
    {
        public const string PartySuffix = ".ds3party"; // the toolkit's PartySwap keeps this next to a slot
        private const string TempSuffix = ".smtmp";

        public static string BackupRoot
        {
            get { return Path.Combine(SaveFolder.Root, "SaveManagerBackups"); }
        }

        // Copies card srcBank slot srcSlot to card dstBank slot dstSlot (cards 1-4, slots 0-2). Returns null on success,
        // or a short reason the player can read.
        public static string Copy(int srcBank, int srcSlot, int dstBank, int dstSlot)
        {
            string src = SaveFolder.SlotFile(srcBank, srcSlot);
            string dst = SaveFolder.SlotFile(dstBank, dstSlot);
            string what = "card " + srcBank + " " + SaveFolder.SlotName(srcSlot) + " -> card " + dstBank + " " + SaveFolder.SlotName(dstSlot);
            MelonLogger.Msg("copy: start " + what);
            if (srcSlot > 2 || dstSlot > 2) return Fail(what, "only Slots 1-3 can be copied in this version", "Only Slots 1 to 3 can be copied.");
            if (src == dst) return Fail(what, "same slot", "That is the same slot.");
            if (!File.Exists(src)) return Fail(what, "source is empty", "The save to copy is gone.");
            if (File.Exists(dst)) return Fail(what, "destination is not empty", "That slot already holds a save.");

            string temp = dst + TempSuffix;
            try
            {
                byte[] data = ReadAll(src);
                SaveInfo check = SaveReader.Read(src);
                if (!check.Readable || check.Check != "ok") return Fail(what, "source failed its own check (" + check.Check + ")", "The save to copy looks damaged, so it was not copied.");

                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                if (File.Exists(temp)) File.Delete(temp); // only ever our own leftover from an interrupted copy
                WriteNew(temp, data);
                if (!SameBytes(data, ReadAll(temp))) { SafeDelete(temp); return Fail(what, "read-back did not match", "The copy could not be checked, so it was removed."); }
                if (File.Exists(dst)) { SafeDelete(temp); return Fail(what, "destination filled up during the copy", "That slot already holds a save."); }
                File.Move(temp, dst);
                File.SetLastWriteTime(dst, File.GetLastWriteTime(src));

                SaveInfo result = SaveReader.Read(dst);
                if (!result.Readable || result.Check != "ok") MelonLogger.Warning("copy: the new file did not pass the game's check (" + result.Check + ")");
                MelonLogger.Msg("copy: wrote " + dst + " (" + data.Length + " bytes, identical to the original)");

                CopyPartyFile(src, dst, dstBank);
                MelonLogger.Msg("copy: done " + what);
                return null;
            }
            catch (Exception e)
            {
                SafeDelete(temp);
                MelonLogger.Error("copy: " + what + " failed: " + e);
                return "The copy failed: " + e.GetType().Name + ". Nothing was overwritten.";
            }
        }

        // The toolkit's party file belongs to the save next to it. Carry it along; a stale one at the destination is
        // moved to the backups first.
        private static void CopyPartyFile(string src, string dst, int dstBank)
        {
            string srcParty = src + PartySuffix;
            string dstParty = dst + PartySuffix;
            if (File.Exists(dstParty)) MoveToBackup(dstParty, dstBank, "leftover party file at the destination");
            if (!File.Exists(srcParty)) return;
            byte[] data = ReadAll(srcParty);
            SafeDelete(dstParty + TempSuffix);
            WriteNew(dstParty + TempSuffix, data);
            File.Move(dstParty + TempSuffix, dstParty);
            MelonLogger.Msg("copy: party file copied too (" + data.Length + " bytes)");
        }

        public static void MoveToBackup(string path, int bank, string why)
        {
            string folder = Path.Combine(Path.Combine(BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")), "card" + bank);
            Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, Path.GetFileName(path));
            File.Move(path, target);
            MelonLogger.Msg("backup: moved " + path + " to " + target + " (" + why + ")");
        }

        private static byte[] ReadAll(string path)
        {
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] data = new byte[s.Length];
                int at = 0;
                while (at < data.Length)
                {
                    int n = s.Read(data, at, data.Length - at);
                    if (n <= 0) throw new IOException("file ended early");
                    at += n;
                }
                return data;
            }
        }

        private static void WriteNew(string path, byte[] data)
        {
            using (FileStream s = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                s.Write(data, 0, data.Length);
                s.Flush();
            }
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private static void SafeDelete(string temp)
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
        }

        private static string Fail(string what, string log, string player)
        {
            MelonLogger.Msg("copy: refused " + what + ": " + log);
            return player;
        }
    }
}
