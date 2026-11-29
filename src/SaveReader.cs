using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text;

namespace DQ8MRSaveManager
{
    // Reads a save file without changing it. The file is opened read-only and shared, so the game can still
    // use it at the same moment, and nothing read here is handed to the running game.
    internal static class SaveReader
    {
        // Every adventure log starts with a 32-byte header: "D9sv", the file length, a version (100) and an MD5
        // of the rest. Older files have no header and start straight with the game's serialized data.
        private const int HeaderSize = 32;
        private static readonly byte[] Signature = { 68, 57, 115, 118 };

        public static string Describe(string path)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists) return "empty";
            StringBuilder line = new StringBuilder();
            line.Append(info.Name).Append("  ").Append(info.Length).Append(" bytes  modified ")
                .Append(info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bool hasHeader = StartsWithSignature(stream);
                    line.Append(hasHeader ? "  header=D9sv" : "  header=none(old format)");
                    stream.Position = 0;
                    line.Append("  check=").Append(GameApi.Safe(() => (bool)GameApi.Invoke(null, GameApi.Find("StorageAccessor"), "CheckFile", stream) ? "ok" : "FAILED"));
                    stream.Position = hasHeader ? HeaderSize : 0;
                    object save = Deserialize(stream);
                    line.Append(Summary(save));
                }
            }
            catch (Exception e)
            {
                Exception inner = e.InnerException ?? e;
                line.Append("  details unavailable: ").Append(inner.GetType().Name).Append(": ").Append(Clean(inner.Message, 120));
            }
            return line.ToString();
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

        private static string Summary(object save)
        {
            if (save == null) return "  (no data)";
            if (save.GetType().Name != "CDqSaveData") return "  (holds " + save.GetType().Name + ")";
            object user = null;
            try { user = GameApi.Get(save, null, "UserData"); } catch (Exception) { }
            string hero = user == null ? "?" : GameApi.Safe(() => Clean(GameApi.Invoke(user, null, "GetName", 0) as string, 32));
            string level = user == null ? "?" : GameApi.Safe(() => GameApi.Invoke(user, null, "GetLevel", 0, 1));
            string time = GameApi.Safe(() =>
            {
                ulong seconds = Convert.ToUInt64(GameApi.Get(save, null, "PlayTimeSec"));
                return (seconds / 3600) + ":" + (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            });
            string mapNo = GameApi.Safe(() => GameApi.Get(save, null, "SaveMapNo"));
            string place = GameApi.Safe(() => Clean(GameApi.Invoke(null, GameApi.Find("FieldSaveInfo"), "GetSaveMapName", Convert.ToInt32(mapNo)) as string, 48));
            string attr = GameApi.Safe(() => GameApi.Get(save, null, "FileAttr"));
            return "  hero=\"" + hero + "\" Lv " + level + "  play time " + time + "  place=\"" + place + "\" (map " + mapNo + ")  attr=" + attr;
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
