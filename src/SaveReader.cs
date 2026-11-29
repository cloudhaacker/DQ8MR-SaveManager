using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;

namespace DQ8MRSaveManager
{
    // What one save file holds, as far as the Save Manager needs to know.
    internal class SaveInfo
    {
        public string Path;
        public bool Exists;
        public long Size;
        public DateTime Modified;
        public bool HasHeader;
        public string Check = "?";
        public bool Readable;
        public string Hero = "?";
        public string Level = "?";
        public string PlayTime = "?";
        public string Place = "?";
        public string MapNo = "?";
        public string Attr = "?";
        public string Error;
        public string Holds;

        // The game sets FileAttr to 1 when story flag 601 is on, very likely "game cleared". Still to be confirmed.
        public bool Cleared
        {
            get { return Attr == "1"; }
        }
    }

    // Reads a save file without changing it. The file is opened read-only and shared, so the game can still
    // use it at the same moment, and nothing read here is handed to the running game.
    internal static class SaveReader
    {
        // Every adventure log starts with a 32-byte header: "D9sv", the file length, a version (100) and an MD5
        // of the rest. Older files have no header and start straight with the game's serialized data.
        private const int HeaderSize = 32;
        private static readonly byte[] Signature = { 68, 57, 115, 118 };

        public static SaveInfo Read(string path)
        {
            SaveInfo info = new SaveInfo { Path = path };
            FileInfo file = new FileInfo(path);
            if (!file.Exists) return info;
            info.Exists = true;
            info.Size = file.Length;
            info.Modified = file.LastWriteTime;
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    info.HasHeader = StartsWithSignature(stream);
                    stream.Position = 0;
                    info.Check = GameApi.Safe(() => (bool)GameApi.Invoke(null, GameApi.Find("StorageAccessor"), "CheckFile", stream) ? "ok" : "FAILED");
                    stream.Position = info.HasHeader ? HeaderSize : 0;
                    Fill(info, Deserialize(stream));
                }
            }
            catch (Exception e)
            {
                Exception inner = e.InnerException ?? e;
                info.Error = inner.GetType().Name + ": " + Clean(inner.Message, 120);
            }
            return info;
        }

        // One log line for a slot.
        public static string Describe(SaveInfo info)
        {
            if (!info.Exists) return "empty";
            StringBuilder line = new StringBuilder();
            line.Append(System.IO.Path.GetFileName(info.Path)).Append("  ").Append(info.Size).Append(" bytes  modified ")
                .Append(info.Modified.ToString("yyyy-MM-dd HH:mm:ss"))
                .Append(info.HasHeader ? "  header=D9sv" : "  header=none(old format)")
                .Append("  check=").Append(info.Check);
            if (info.Error != null) return line.Append("  details unavailable: ").Append(info.Error).ToString();
            if (info.Holds != null) return line.Append("  (holds ").Append(info.Holds).Append(")").ToString();
            return line.Append("  hero=\"").Append(info.Hero).Append("\" Lv ").Append(info.Level)
                .Append("  play time ").Append(info.PlayTime)
                .Append("  place=\"").Append(info.Place).Append("\" (map ").Append(info.MapNo).Append(")  attr=").Append(info.Attr)
                .ToString();
        }

        public static string Describe(string path)
        {
            return Describe(Read(path));
        }

        private static bool StartsWithSignature(Stream stream)
        {
            byte[] head = new byte[4];
            if (stream.Read(head, 0, 4) != 4) return false;
            for (int i = 0; i < 4; i++)
            {
                if (head[i] != Signature[i]) return false;
            }
            return true;
        }

        // The game reads its saves with .NET's BinaryFormatter and its own VersionDeserializationBinder; this does the same
        // into a fresh object that belongs only to the mod.
        private static object Deserialize(Stream stream)
        {
            BinaryFormatter formatter = new BinaryFormatter();
            Type binder = GameApi.Find("VersionDeserializationBinder");
            if (binder != null) formatter.Binder = (SerializationBinder)Activator.CreateInstance(binder);
            return formatter.Deserialize(stream);
        }

        private static void Fill(SaveInfo info, object save)
        {
            if (save == null) { info.Holds = "no data"; return; }
            if (save.GetType().Name != "CDqSaveData") { info.Holds = save.GetType().Name; return; }
            info.Readable = true;
            object user = null;
            try { user = GameApi.Get(save, null, "UserData"); } catch (Exception) { }
            if (user != null)
            {
                info.Hero = GameApi.Safe(() => Clean(GameApi.Invoke(user, null, "GetName", 0) as string, 32));
                info.Level = GameApi.Safe(() => GameApi.Invoke(user, null, "GetLevel", 0, 1));
            }
            info.PlayTime = GameApi.Safe(() =>
            {
                ulong seconds = Convert.ToUInt64(GameApi.Get(save, null, "PlayTimeSec"));
                return (seconds / 3600) + ":" + (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            });
            info.MapNo = GameApi.Safe(() => GameApi.Get(save, null, "SaveMapNo"));
            string mapNo = info.MapNo;
            info.Place = GameApi.Safe(() => Clean(GameApi.Invoke(null, GameApi.Find("FieldSaveInfo"), "GetSaveMapName", Convert.ToInt32(mapNo)) as string, 48));
            info.Attr = GameApi.Safe(() => GameApi.Get(save, null, "FileAttr"));
        }

        // Keeps a log line on one line and readable: control characters go, long text is cut.
        internal static string Clean(string text, int max)
        {
            if (text == null) return "null";
            StringBuilder clean = new StringBuilder();
            foreach (char c in text)
            {
                if (c >= ' ') clean.Append(c);
            }
            string result = clean.ToString().Trim();
            return result.Length > max ? result.Substring(0, max) + "..." : result;
        }
    }
}
