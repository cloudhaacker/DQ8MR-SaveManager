using System;
using System.Collections;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(DQ8MRSaveManager.SaveManagerMod), "DQ8MR Save Manager", DQ8MRSaveManager.SaveManagerMod.Version, "cloudhaacker (ideas, design, testing) and Claude (code)")]

namespace DQ8MRSaveManager
{
    // Release 0.6.0: the Save Manager screen in the Misc menu shows the saves, copies or moves Slot 1-3 saves into empty
    // Slots 1-3 on any memory card, deletes saves by moving them into SaveManagerBackups, and restores them from its
    // Deleted page. Nothing is ever overwritten or erased.
    public class SaveManagerMod : MelonMod
    {
        public const string Version = "0.8.0";
        private const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        // Same settle time DualScreenBridge uses around save loads; reading files is harmless, but there is no hurry.
        private const float SettleSeconds = 2.5f;
        private static bool reporting;
        private static bool titleHooked;
        private static bool fallbackDone;
        private static int reports;

        // Late initialize runs once Unity and the game's own code are ready (DualScreenBridge starts here too).
        public override void OnLateInitializeMelon()
        {
            MelonLogger.Msg("DQ8MR Save Manager " + Version + " (never overwrites; deleted saves go to SaveManagerBackups)");
            MelonLogger.Msg("platform " + Application.platform + ", OS " + SystemInfo.operatingSystem);
            MelonLogger.Msg("save folder: " + SaveFolder.Root);
            LogFolder();
            HookTitleLoad();
            HookMisc();
        }

        private void HookMisc()
        {
            try
            {
                MiscHook.Install(HarmonyInstance);
            }
            catch (Exception e)
            {
                // Also catches a toolkit update that no longer matches the screen type.
                Exception inner = e.InnerException ?? e;
                MelonLogger.Warning("Save Manager screen unavailable: " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        private void HookTitleLoad()
        {
            Type screen = GameApi.Find("DQ8MR.Mods.Toolkit.TitleLoadScreen");
            if (screen == null)
            {
                MelonLogger.Warning("toolkit TitleLoadScreen not found; will list saves once the title screen loads instead");
                return;
            }
            try
            {
                MethodInfo enter = screen.GetMethod("Enter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                HarmonyInstance.Patch(enter, null, new HarmonyMethod(typeof(SaveManagerMod).GetMethod("AfterTitleLoadEnter", Statics)));
                titleHooked = true;
                MelonLogger.Msg("hooked TitleLoadScreen.Enter");
            }
            catch (Exception e)
            {
                MelonLogger.Warning("could not hook TitleLoadScreen.Enter: " + e.Message);
            }
        }

        // Runs after the toolkit has opened its Load (or New game slot picker) screen.
        private static void AfterTitleLoadEnter(bool create)
        {
            if (reporting) return;
            MelonLogger.Msg("title load screen opened (" + (create ? "choosing a slot for a new game" : "load") + ")");
            MelonCoroutines.Start(Report());
        }

        // Without the toolkit hook, list the saves once, a moment after the title scene appears.
        public override void OnUpdate()
        {
            LoadDriver.Update();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (titleHooked || fallbackDone || sceneName != "TitleNGUI") return;
            fallbackDone = true;
            MelonCoroutines.Start(Report());
        }

        private static IEnumerator Report()
        {
            reporting = true;
            float until = Time.realtimeSinceStartup + SettleSeconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            reports++;
            MelonLogger.Msg("---- save report #" + reports + " ----");
            MelonLogger.Msg("active memory card: " + SaveFolder.ActiveBank());
            MelonLogger.Msg("system file: " + SaveReader.Describe(SaveFolder.SystemFile));
            int found = 0;
            for (int bank = 1; bank <= SaveFolder.Banks; bank++)
            {
                for (int slot = 0; slot < SaveFolder.SlotCount; slot++)
                {
                    string line;
                    try
                    {
                        string path = SaveFolder.SlotFile(bank, slot);
                        if (File.Exists(path)) found++;
                        line = SaveReader.Describe(path);
                    }
                    catch (Exception e)
                    {
                        line = "unreadable: " + e.Message;
                    }
                    MelonLogger.Msg(SaveFolder.CardLabel(bank) + " " + SaveFolder.SlotName(slot).PadRight(17) + " " + line);
                    // One file per frame so reading never makes the menu stutter.
                    yield return null;
                }
            }
            MelonLogger.Msg("---- end of save report: " + found + " save file(s) ----");
            reporting = false;
        }

        // A quick listing of what sits in the save folder, so unexpected files show up in the log.
        private static void LogFolder()
        {
            try
            {
                string root = SaveFolder.Root;
                if (!Directory.Exists(root))
                {
                    MelonLogger.Msg("save folder does not exist yet");
                    return;
                }
                foreach (string file in Directory.GetFiles(root))
                {
                    FileInfo info = new FileInfo(file);
                    string note = SaveFolder.IsKnownSaveName(info.Name) ? "" : "  (not a save file)";
                    MelonLogger.Msg("  file " + info.Name + "  " + info.Length + " bytes  " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") + note);
                }
                foreach (string dir in Directory.GetDirectories(root))
                {
                    string name = Path.GetFileName(dir);
                    if (!name.StartsWith("savebank"))
                    {
                        MelonLogger.Msg("  folder " + name + "/");
                        continue;
                    }
                    string[] files = Directory.GetFiles(dir);
                    MelonLogger.Msg("  folder " + name + "/  " + files.Length + " file(s)");
                    foreach (string file in files)
                    {
                        FileInfo info = new FileInfo(file);
                        MelonLogger.Msg("    " + info.Name + "  " + info.Length + " bytes  " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
                    }
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning("could not list the save folder: " + e.Message);
            }
        }
    }
}
