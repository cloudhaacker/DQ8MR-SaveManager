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
            string what = SaveFolder.CardLabel(srcBank) + " " + SaveFolder.SlotName(srcSlot) + " -> " + SaveFolder.CardLabel(dstBank) + " " + SaveFolder.SlotName(dstSlot);
            MelonLogger.Msg("copy: start " + what);
            if (srcSlot > 2 || dstSlot > 2) return Fail(what, "only Slots 1-3 can be copied in this version", "Only Slots 1 to 3 can be copied.");
            if (src == dst) return Fail(what, "same slot", "That is the same slot.");
            return CopyVerified(src, dst, dstBank, what);
        }

        // Restores a file from SaveManagerBackups into card dstBank slot dstSlot with the same checks as Copy (never into a
        // slot that holds a save; verified byte for byte). The backup itself stays where it is and is marked "restored" in
        // its folder's note. Slots 1-3 take any save; the quick save slot only takes back a quick save.
        public static string Restore(string backup, int fromSlot, int dstBank, int dstSlot)
        {
            string dst = SaveFolder.SlotFile(dstBank, dstSlot);
            string what = backup + " -> " + SaveFolder.CardLabel(dstBank) + " " + SaveFolder.SlotName(dstSlot);
            MelonLogger.Msg("restore: start " + what);
            if (dstSlot > 3 || (dstSlot == 3) != (fromSlot == 3))
                return Fail(what, "slot kinds differ (from " + fromSlot + " to " + dstSlot + ")", "A quick save can only go back to a quick save slot.");
            string problem = CopyVerified(backup, dst, dstBank, what);
            if (problem != null) return problem;
            Note(Path.GetDirectoryName(Path.GetDirectoryName(backup)),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  restored\r\n    from: " + backup + "\r\n    to: " + dst + "\r\n" +
                "    The backup is still here; restoring copies it.\r\n");
            MelonLogger.Msg("restore: done " + what + "; the backup is kept");
            return null;
        }

        // The checked copy shared by Copy, Move and Restore.
        private static string CopyVerified(string src, string dst, int dstBank, string what)
        {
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

        // Moves a Slot 1-3 save to an empty Slot 1-3 on any card: first the verified Copy above, then the original (and its
        // party file) goes into SaveManagerBackups, so even a move never erases anything. If the copy fails, the original
        // is left exactly where it was. Returns null on success, or a short reason the player can read.
        public static string Move(int srcBank, int srcSlot, int dstBank, int dstSlot)
        {
            string what = SaveFolder.CardLabel(srcBank) + " " + SaveFolder.SlotName(srcSlot) + " -> " + SaveFolder.CardLabel(dstBank) + " " + SaveFolder.SlotName(dstSlot);
            MelonLogger.Msg("move: start " + what);
            string problem = Copy(srcBank, srcSlot, dstBank, dstSlot);
            if (problem != null)
            {
                MelonLogger.Msg("move: stopped, the copy did not happen; the original is untouched");
                return problem;
            }
            string src = SaveFolder.SlotFile(srcBank, srcSlot);
            try
            {
                // Since 0.6.2 the originals of moves go to SaveManagerBackups/moved/, so Recently deleted only lists deletes.
                string kept = MoveToBackup(src, srcBank, "original of " + what + " (moved)", true);
                if (File.Exists(src + PartySuffix)) MoveToBackup(src + PartySuffix, srcBank, "party file of the moved save", true);
                MelonLogger.Msg("move: done " + what + "; the original is kept at " + kept);
                return null;
            }
            catch (Exception e)
            {
                MelonLogger.Error("move: the copy worked but the original could not be cleared: " + e);
                return "The save was copied, but the original could not be cleared, so it is in both slots now.";
            }
        }

        // Deletes card bank slot slot (cards 1-4; Slots 1-3 and the quick save) by moving the file, and its party file if
        // any, into SaveManagerBackups/<date-time>/card<N>/. Nothing is erased. Returns null on success, or a short reason
        // the player can read.
        public static string Delete(int bank, int slot)
        {
            string path = SaveFolder.SlotFile(bank, slot);
            string what = SaveFolder.CardLabel(bank) + " " + SaveFolder.SlotName(slot);
            MelonLogger.Msg("delete: start " + what);
            if (slot > 3) { MelonLogger.Msg("delete: refused " + what + ": autosave and its companion are not deletable in this version"); return "The autosave can't be deleted yet."; }
            if (!File.Exists(path)) { MelonLogger.Msg("delete: refused " + what + ": already empty"); return "That slot is already empty."; }
            try
            {
                long size = new FileInfo(path).Length;
                string target = MoveToBackup(path, bank, "deleted " + what);
                if (File.Exists(path) || !File.Exists(target) || new FileInfo(target).Length != size)
                {
                    MelonLogger.Error("delete: " + what + " did not move cleanly (original still there: " + File.Exists(path) + ", backup there: " + File.Exists(target) + ")");
                    return "The save could not be moved to the backups. Check the log.";
                }
                string party = path + PartySuffix;
                if (File.Exists(party)) MoveToBackup(party, bank, "party file of deleted " + what);
                MelonLogger.Msg("delete: done " + what + "; the save is kept at " + target);
                return null;
            }
            catch (Exception e)
            {
                MelonLogger.Error("delete: " + what + " failed: " + e);
                return "The delete failed: " + e.GetType().Name + ". The save was not removed.";
            }
        }

        // Moves a file into this second's backup folder (renaming, never copying and erasing) and notes where it came from
        // in that folder's "where-these-came-from.txt". Originals of moves go under SaveManagerBackups/moved/ instead.
        // Returns the backup path.
        public static string MoveToBackup(string path, int bank, string why, bool moved = false)
        {
            string stamp = Path.Combine(moved ? MovedRoot : BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            string folder = Path.Combine(stamp, "card" + bank);
            Directory.CreateDirectory(folder);
            string name = Path.GetFileName(path);
            string target = Path.Combine(folder, name);
            for (int n = 2; File.Exists(target); n++) target = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + "_" + n + Path.GetExtension(name));
            File.Move(path, target);
            Note(stamp, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + why + "\r\n    was: " + path + "\r\n    now: " + target + "\r\n" +
                "    To restore it, move it back to the 'was' path while the game is closed.\r\n");
            MelonLogger.Msg("backup: moved " + path + " to " + target + " (" + why + ")");
            return target;
        }

        public const string NoteName = "where-these-came-from.txt";
        public const string MovedFolder = "moved";

        public static string MovedRoot
        {
            get { return Path.Combine(BackupRoot, MovedFolder); }
        }

        // ---- erasing (0.6.2) ----
        // The only places the Save Manager ever really erases anything. Both only work inside SaveManagerBackups (checked
        // on the full path every time), so they can never touch a real save slot, and both run only after the player has
        // said yes twice.

        private static readonly System.Text.RegularExpressions.Regex KeptName =
            new System.Text.RegularExpressions.Regex(@"^(savedata[0-5])(_\d+)?\.bin$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Erases one kept save (and its party file, if it has one) for good. Returns null on success, or a short reason
        // the player can read.
        public static string Erase(string path)
        {
            MelonLogger.Msg("erase: start " + path);
            if (!InsideBackups(path)) { MelonLogger.Error("erase: refused " + path + ": not inside " + BackupRoot); return "That file is not in the backups, so it was not erased."; }
            if (!File.Exists(path)) { MelonLogger.Msg("erase: " + path + " is already gone"); return "That kept save is already gone."; }
            try
            {
                long size = new FileInfo(path).Length;
                File.Delete(path);
                if (File.Exists(path)) { MelonLogger.Error("erase: " + path + " is still there after deleting"); return "The kept save could not be erased. Check the log."; }
                MelonLogger.Msg("erase: erased " + path + " (" + size + " bytes)");
                string party = PartyFileFor(path);
                if (party != null && File.Exists(party) && InsideBackups(party))
                {
                    File.Delete(party);
                    MelonLogger.Msg("erase: erased its party file " + party);
                }
                string stamp = Path.GetDirectoryName(Path.GetDirectoryName(path));
                Note(stamp, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  erased forever\r\n    file: " + path + "\r\n");
                TidyStamp(stamp);
                MelonLogger.Msg("erase: done");
                return null;
            }
            catch (Exception e)
            {
                MelonLogger.Error("erase: " + path + " failed: " + e);
                return "The erase failed: " + e.GetType().Name + ".";
            }
        }

        // Erases everything the Save Manager has kept: every dated folder in SaveManagerBackups (Recently deleted) and
        // in SaveManagerBackups/moved (originals of moves). Folders it did not make are left alone. Returns null on
        // success, or a short reason the player can read; files is how many files were erased.
        public static string EraseAll(out int files)
        {
            files = 0;
            int failed = 0;
            MelonLogger.Msg("erase all: start in " + BackupRoot);
            foreach (string root in new[] { BackupRoot, MovedRoot })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string stamp in Directory.GetDirectories(root))
                {
                    if (!IsStampName(Path.GetFileName(stamp))) continue; // "moved" itself, or anything we did not make
                    if (!InsideBackups(stamp)) { MelonLogger.Error("erase all: refused " + stamp + ": not inside the backups"); failed++; continue; }
                    try
                    {
                        int n = Directory.GetFiles(stamp, "*", SearchOption.AllDirectories).Length;
                        Directory.Delete(stamp, true);
                        files += n;
                        MelonLogger.Msg("erase all: erased " + stamp + " (" + n + " file(s) including its note)");
                    }
                    catch (Exception e)
                    {
                        failed++;
                        MelonLogger.Error("erase all: " + stamp + " failed: " + e.Message);
                    }
                }
            }
            try { if (Directory.Exists(MovedRoot) && Directory.GetFileSystemEntries(MovedRoot).Length == 0) Directory.Delete(MovedRoot); } catch (Exception) { }
            MelonLogger.Msg("erase all: done, " + files + " file(s) erased" + (failed > 0 ? ", " + failed + " folder(s) could not be erased" : ""));
            return failed > 0 ? "Some kept saves could not be erased. Check the log." : null;
        }

        public static bool IsStampName(string name)
        {
            DateTime when;
            return DateTime.TryParseExact(name, "yyyy-MM-dd_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out when);
        }

        // True only for a path strictly inside SaveManagerBackups.
        private static bool InsideBackups(string path)
        {
            try
            {
                string root = Path.GetFullPath(BackupRoot).Replace('\\', '/').TrimEnd('/') + "/";
                string full = Path.GetFullPath(path).Replace('\\', '/');
                return full.Length > root.Length && full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && full.IndexOf("/../", StringComparison.Ordinal) < 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // savedata0.bin -> savedata0.bin.ds3party; savedata0_2.bin -> savedata0.bin_2.ds3party (how MoveToBackup names a
        // second file of the same name).
        private static string PartyFileFor(string path)
        {
            System.Text.RegularExpressions.Match m = KeptName.Match(Path.GetFileName(path));
            if (!m.Success) return null;
            return Path.Combine(Path.GetDirectoryName(path), m.Groups[1].Value + ".bin" + m.Groups[2].Value + PartySuffix);
        }

        // After an erase: if a dated folder holds nothing but its note, remove it.
        private static void TidyStamp(string stamp)
        {
            try
            {
                if (!InsideBackups(stamp) || !IsStampName(Path.GetFileName(stamp))) return;
                foreach (string f in Directory.GetFiles(stamp, "*", SearchOption.AllDirectories))
                {
                    if (!string.Equals(Path.GetFileName(f), NoteName, StringComparison.OrdinalIgnoreCase)) return;
                }
                Directory.Delete(stamp, true);
                MelonLogger.Msg("erase: " + stamp + " is empty now, so it was removed");
            }
            catch (Exception e)
            {
                MelonLogger.Msg("erase: could not tidy " + stamp + ": " + e.Message);
            }
        }

        private static void Note(string folder, string text)
        {
            try { File.AppendAllText(Path.Combine(folder, NoteName), text); } catch (Exception) { }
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
