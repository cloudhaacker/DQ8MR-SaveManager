using System;
using System.Reflection;

namespace DQ8MRSaveManager
{
    // 0.7.1: joins the Mod Haacks "Mods" screen when Mod Haacks is installed (docs/joining-the-mods-screen.md in
    // cloudhaacker/DQ8MR-Mod-Haacks-Menu, API version 1). Found by name through reflection, so the Save Manager never
    // needs Mod Haacks: without it, nothing changes and the Misc menu row stays.
    internal static class ModHaacksLink
    {
        // Mod Haacks' public class, or null if it isn't installed. Every mod DLL is loaded before any mod's
        // OnLateInitializeMelon runs, so the answer is final by then.
        public static Type Api()
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t;
                try { t = asm.GetType("ModHaacks.ModsMenu"); }
                catch (Exception) { continue; }
                if (t != null) return t;
            }
            return null;
        }

        // owner: our MelonInfo name (so Mod Haacks replaces our plain row). label: the row text. screen: our ISubScreen.
        public static bool Register(string owner, string label, object screen)
        {
            Type api = Api();
            if (api == null) return false;
            try
            {
                MethodInfo m = api.GetMethod("Register", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(string), typeof(string), typeof(object) }, null);
                return m != null && (bool)m.Invoke(null, new object[] { owner, label, screen });
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
