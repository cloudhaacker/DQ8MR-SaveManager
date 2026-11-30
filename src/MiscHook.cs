using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;

namespace DQ8MRSaveManager
{
    // Adds a "Save manager" row to the toolkit's in-game Misc menu, just above "Quit to Title".
    // The toolkit rebuilds that list each time the Misc menu opens (MiscScreen.Enter -> BuildOptions), so the row is
    // inserted again after every rebuild.
    internal static class MiscHook
    {
        private static SaveManagerScreen screen;
        private static bool loggedAdd;
        private static bool onModsScreen; // registered with Mod Haacks, so no Misc row of our own

        // Kept apart from the main mod class: if a toolkit update ever breaks the screen type, only this fails.
        public static void Install(HarmonyLib.Harmony harmony)
        {
            string problem;
            if (!ToolkitUi.Init(out problem))
            {
                MelonLogger.Warning("Save Manager screen unavailable (" + problem + "); the save report still works");
                return;
            }
            screen = new SaveManagerScreen();
            if (ModHaacksLink.Register("DQ8MR Save Manager", "Save manager", screen))
            {
                onModsScreen = true;
                MelonLogger.Msg("Mod Haacks found: Save manager is on its Mods screen instead of the Misc menu");
            }
            else if (ModHaacksLink.Api() != null)
            {
                MelonLogger.Warning("Mod Haacks found but it did not take the Save manager page; keeping the Misc menu row");
            }
            Type misc = GameApi.Find("DQ8MR.Mods.Toolkit.MiscScreen");
            MethodInfo build = misc.GetMethod("BuildOptions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            harmony.Patch(build, null, new HarmonyMethod(typeof(MiscHook).GetMethod("AfterBuildOptions", BindingFlags.Static | BindingFlags.NonPublic)));
            MelonLogger.Msg("hooked MiscScreen.BuildOptions (Save manager row in the Misc menu)");
            try
            {
                SaveScreenHook.Install(harmony, new SaveManagerScreen());
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Manage saves button unavailable on the Save screen (" + e.Message + "); the Misc menu row still works");
            }
        }

        private static void AfterBuildOptions(object __instance)
        {
            if (onModsScreen) return; // the page lives on the Mods screen instead
            try
            {
                ToolkitUi.AddMiscRow(__instance, "Save manager", screen);
                if (!loggedAdd) MelonLogger.Msg("added Save manager to the Misc menu");
                loggedAdd = true;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("could not add Save manager to the Misc menu: " + e.Message);
            }
        }
    }
}
