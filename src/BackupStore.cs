using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using MelonLoader;

namespace DQ8MRSaveManager
{
    // One save file kept in SaveManagerBackups.
    internal class BackupEntry
    {
        public string Path;
        public int Bank;        // the memory card it came from (1-4)
        public int Slot;        // the slot it came from (0-3)
        public DateTime When;   // when it went into the backups (from the folder name)
        public string Reason = "Backup"; // "Deleted", "Moved away" or "Backup"
        public bool Restored;   // restored at least once already (the backup stays either way)
        public SaveInfo Info;   // read later, one file per frame
        public string[] Text;   // the game's own preview text: line1, line2, place
    }

    // Reads SaveManagerBackups: SaveManagerBackups/<yyyy-MM-dd_HH-mm-ss>/card<N>/savedata<slot>[_n].bin, plus each folder's
    // where-these-came-from.txt, which says why each file is there and whether it was restored. Nothing here writes.
    internal static class BackupStore
    {
        private static readonly Regex SaveName = new Regex(@"^savedata([0-5])(_\d+)?\.bin$", RegexOptions.IgnoreCase);
        private static readonly Regex CardName = new Regex(@"^card([1-4])$", RegexOptions.IgnoreCase);

        // Newest first. Every kept file is listed; the screen shows the newest ones.
        public static List<BackupEntry> List()
        {
            List<BackupEntry> list = new List<BackupEntry>();
            try
            {
                if (!Directory.Exists(FileOps.BackupRoot)) return list;
                foreach (string stamp in Directory.GetDirectories(FileOps.BackupRoot))
                {
                    DateTime when;
                    if (!DateTime.TryParseExact(System.IO.Path.GetFileName(stamp), "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                        when = Directory.GetCreationTime(stamp);
                    Dictionary<string, string> reasons;
                    HashSet<string> restored;
                    ReadNote(stamp, out reasons, out restored);
                    foreach (string card in Directory.GetDirectories(stamp))
                    {
                        Match c = CardName.Match(System.IO.Path.GetFileName(card));
                        if (!c.Success) continue;
                        foreach (string file in Directory.GetFiles(card))
                        {
                            Match m = SaveName.Match(System.IO.Path.GetFileName(file));
                            if (!m.Success) continue;
                            BackupEntry e = new BackupEntry
                            {
                                Path = file,
                                Bank = int.Parse(c.Groups[1].Value),
                                Slot = int.Parse(m.Groups[1].Value),
                                When = when,
                            };
                            string why;
                            if (reasons.TryGetValue(Key(file), out why))
                            {
                                if (why.StartsWith("deleted")) e.Reason = "Deleted";
                                else if (why.StartsWith("original of")) e.Reason = "Moved away";
                            }
                            e.Restored = restored.Contains(Key(file));
                            list.Add(e);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("backups: could not read " + FileOps.BackupRoot + ": " + ex.Message);
            }
            list.Sort((a, b) => b.When != a.When ? b.When.CompareTo(a.When) : string.CompareOrdinal(b.Path, a.Path));
            return list;
        }

        // The note is a list of blocks: "<time>  <why>", "    was: ...", "    now: ..." for files put there, and
        // "<time>  restored", "    from: ...", "    to: ..." for restores.
        private static void ReadNote(string stamp, out Dictionary<string, string> reasons, out HashSet<string> restored)
        {
            reasons = new Dictionary<string, string>();
            restored = new HashSet<string>();
            string note = System.IO.Path.Combine(stamp, FileOps.NoteName);
            if (!File.Exists(note)) return;
            string why = null;
            foreach (string raw in File.ReadAllLines(note))
            {
                string line = raw.Trim();
                if (line.StartsWith("now: ")) { if (why != null) reasons[Key(line.Substring(5))] = why; continue; }
                if (line.StartsWith("from: ")) { if (why == "restored") restored.Add(Key(line.Substring(6))); continue; }
                if (line.StartsWith("was: ") || line.StartsWith("to: ") || line.Length == 0) continue;
                // "<yyyy-MM-dd HH:mm:ss>  <why>"
                int gap = line.IndexOf("  ", StringComparison.Ordinal);
                if (gap > 0 && line.Length > 19 && char.IsDigit(line[0])) why = line.Substring(gap).Trim();
            }
        }

        // Paths are written with a mix of / and \ (Unity's folder uses /); compare them in one form.
        private static string Key(string path)
        {
            return path.Trim().Replace('\\', '/').ToLowerInvariant();
        }
    }
}
