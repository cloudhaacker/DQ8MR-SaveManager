using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // The Masterpiece Reborn toolkit pieces the Save Manager screen borrows: its input reader, click tracker, drawing skin
    // and memory card selector, so the screen looks and behaves like the toolkit's own Save screen.
    // The toolkit marks these "internal", so they are looked up by name once and called through reflection.
    internal static class ToolkitUi
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        public static bool Ready;
        public static Type NavType, ClicksType, SkinType;
        private static MethodInfo navRead, navReset, clicksAdd, clicksTake, skinDraw, bankSelector, currentBank;
        private static MethodInfo slotTitle, describe, drawLabel, locM;
        private static object modLog;
        private static FieldInfo optionsField, optionMethod;
        private static ConstructorInfo optionCtor;

        public static bool Init(out string problem)
        {
            problem = null;
            try
            {
                NavType = Need("DQ8MR.Mods.Toolkit.NavInput");
                ClicksType = Need("DQ8MR.Mods.Toolkit.Clicks");
                SkinType = Need("DQ8MR.Mods.Toolkit.OverlaySkin");
                Type save = Need("DQ8MR.Mods.Toolkit.SaveScreen");
                Type misc = Need("DQ8MR.Mods.Toolkit.MiscScreen");
                Type option = Need("DQ8MR.Mods.Toolkit.MiscScreen+Option");
                navRead = Method(NavType, "Read", 4);
                navReset = Method(NavType, "Reset", 0);
                clicksAdd = Method(ClicksType, "Add", 2);
                clicksTake = Method(ClicksType, "Take", 0);
                skinDraw = SkinType.GetMethod("Draw", All, null, new[] { typeof(Rect), typeof(Texture2D) }, null);
                if (skinDraw == null) throw new Exception("OverlaySkin.Draw missing");
                bankSelector = Method(save, "DrawBankSelector", 7);
                currentBank = Method(save, "get_CurrentBank", 0);
                // The game's own row wording and label drawing, so our rows read exactly like its Save screen.
                slotTitle = Method(save, "SlotTitle", 2);
                describe = Method(save, "Describe", 5);
                drawLabel = Method(Need("DQ8MR.Mods.Toolkit.PartyTabs"), "DrawLabel", 4);
                locM = Need("DQ8MR.Mods.Toolkit.Loc").GetMethod("M", All, null, new[] { typeof(string) }, null);
                modLog = Need("DQ8MR.Mods.Toolkit.ModLog").GetField("Main", All).GetValue(null);
                optionsField = misc.GetField("_options", All);
                optionMethod = option.GetField("Method", All);
                if (optionsField == null || optionMethod == null) throw new Exception("MiscScreen options missing");
                foreach (ConstructorInfo c in option.GetConstructors(All))
                {
                    if (c.GetParameters().Length == 3) optionCtor = c;
                }
                if (optionCtor == null) throw new Exception("MiscScreen.Option constructor missing");
                Ready = true;
            }
            catch (Exception e)
            {
                problem = e.Message;
            }
            return Ready;
        }

        private static Type Need(string name)
        {
            Type t = GameApi.Find(name);
            if (t == null) throw new Exception(name + " missing");
            return t;
        }

        private static MethodInfo Method(Type t, string name, int args)
        {
            foreach (MethodInfo m in t.GetMethods(All))
            {
                if (m.Name == name && m.GetParameters().Length == args) return m;
            }
            throw new Exception(t.Name + "." + name + " missing");
        }

        public static object NewNav() { return Activator.CreateInstance(NavType, true); }
        public static object NewClicks() { return Activator.CreateInstance(ClicksType, true); }

        public static void ReadNav(object nav, out int dx, out int dy, out bool confirm, out bool cancel)
        {
            object[] args = { 0, 0, false, false };
            navRead.Invoke(nav, args);
            dx = (int)args[0];
            dy = (int)args[1];
            confirm = (bool)args[2];
            cancel = (bool)args[3];
        }

        public static void ResetNav(object nav) { navReset.Invoke(nav, null); }
        public static void AddClick(object clicks, Rect r, int id) { clicksAdd.Invoke(clicks, new object[] { r, id }); }
        public static int TakeClick(object clicks) { return (int)clicksTake.Invoke(clicks, null); }
        public static void DrawTexture(object skin, Rect r, Texture2D t) { skinDraw.Invoke(skin, new object[] { r, t }); }

        public static void DrawBankSelector(object skin, object clicks, float x, float y, float width, int bank, bool enabled)
        {
            bankSelector.Invoke(null, new object[] { skin, clicks, x, y, width, bank, enabled });
        }

        // 1 to 4, the memory card the game is pointed at.
        public static int CurrentBank() { return (int)currentBank.Invoke(null, null); }

        // "Slot 1  (Memory Card 0)" etc. bankIndex is the game's card number (0-3), slot 0-4.
        public static string SlotTitle(int bankIndex, int slot) { return (string)slotTitle.Invoke(null, new object[] { bankIndex, slot }); }

        // The game's two preview lines and place for a save file ("Empty" when there is none).
        public static void Describe(string path, out string line1, out string line2, out string place)
        {
            object[] args = { path, modLog, null, null, null };
            describe.Invoke(null, args);
            line1 = args[2] as string ?? "";
            line2 = args[3] as string ?? "";
            place = args[4] as string ?? "";
        }

        public static void DrawLabel(Rect r, string text, GUIStyle style, bool flag) { drawLabel.Invoke(null, new object[] { r, text ?? "", style, flag }); }

        // The toolkit's translation lookup; returns the text itself when it has no translation.
        public static string Loc(string text)
        {
            try { return (string)locM.Invoke(null, new object[] { text }) ?? text; } catch (Exception) { return text; }
        }

        public static Texture2D Texture(object skin, string name) { return (Texture2D)SkinType.GetField(name, All).GetValue(skin); }
        public static GUIStyle Style(object skin, string name) { return (GUIStyle)SkinType.GetField(name, All).GetValue(skin); }

        // Puts a row into the Misc menu just before "Quit to Title" (or at the end if that row is not found).
        public static void AddMiscRow(object miscScreen, string label, object screen)
        {
            IList options = (IList)optionsField.GetValue(miscScreen);
            int at = options.Count;
            for (int i = 0; i < options.Count; i++)
            {
                if ((string)optionMethod.GetValue(options[i]) == "PressReturnToTitle") { at = i; break; }
            }
            options.Insert(at, optionCtor.Invoke(new object[] { label, null, screen }));
        }
    }
}
