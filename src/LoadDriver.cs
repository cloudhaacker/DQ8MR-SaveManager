using System;
using System.Reflection;
using MelonLoader;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // 0.8.0: Load a save from inside the game.
    //
    // There's no safe way to swap the running game for another save in place, so this does what a player would do by
    // hand, with the game's and the toolkit's own steps:
    //   1. Begin(): the same two calls the Misc menu's "Return to title" row makes (ReturnTitleScreen.PrepareEntry, then
    //      StrategyTop "PressReturnToTitle"). The game then asks its own "Return to title?" question.
    //   2. If the player says No there, the game goes back to the menu and the pending load is dropped.
    //   3. If Yes, the game goes to the title. Update() then walks the title screen the way the toolkit's own self-test
    //      does (SelfTestModal.TickTitle): skip the logo movie, press "Tap to Start", and once the title menu has been
    //      up for a second, call the toolkit's TitleLoadScreen.Load(card, slot) and hand over to the game (lock input,
    //      next status InitFin, SetNextStatus(TermTopMenu)), exactly like the title's own Load screen.
    // Every step is logged. If anything is missing or throws, the pending load is dropped and the title screen is left
    // as it is, so the player can just carry on by hand.
    internal static class LoadDriver
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const int TitleMovie = 19, TitleTop = 23, TitleMenu = 27, TitleTermMenu = 28, TitleInitFin = 49;
        // FieldReturnTitleStatus: 3-6 = asking "Return to title?", 8-9 = the player said Yes.
        private const int ReturnAskFirst = 3, ReturnAskLast = 6, ReturnInit = 8, ReturnGoing = 9;
        private const float AskGiveUp = 10f, TitleGiveUp = 60f;

        private static int pendingBank = -1, pendingSlot = -1;
        private static bool asked;              // the game's "Return to title?" question has appeared
        private static bool returning;          // the player said Yes to it
        private static float since, returningAt, stateAt;
        private static int titleState = -1;
        private static bool sent;

        public static bool Pending { get { return pendingBank > 0; } }

        // Starts a load. Returns null if the game is now asking "Return to title?", or a short reason it couldn't.
        public static string Begin(int bank, int slot)
        {
            try
            {
                object top = Get("StrategyTop", "StrategyTopStatus");
                if (top == null) return "Loading isn't possible from here. Open the Save Manager from the menu.";
                MelonLogger.Msg("load: " + SaveFolder.CardLabel(bank) + " " + SaveFolder.SlotName(slot) + " (" + SaveFolder.SlotFile(bank, slot) + "); asking the game to return to the title");
                pendingBank = bank;
                pendingSlot = slot;
                asked = false;
                returning = false;
                since = Time.realtimeSinceStartup;
                titleState = -1;
                Type rts = GameApi.Find("DQ8MR.Mods.Toolkit.ReturnTitleScreen");
                MethodInfo prepare = rts != null ? rts.GetMethod("PrepareEntry", All) : null;
                if (prepare != null) prepare.Invoke(null, null);
                ((Component)top).SendMessage("PressReturnToTitle");
                return null;
            }
            catch (Exception e)
            {
                Drop("could not start: " + e);
                return "Loading couldn't start. Check the log.";
            }
        }

        // Called every frame from the mod's OnUpdate.
        public static void Update()
        {
            if (!Pending) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                object title = Get("iTitleUI", "eTitleUIStatus");
                if (title == null)
                {
                    // Still in the game. Follow the game's "Return to title?" flow; the load only stays pending while
                    // that question is up or the game is on its way to the title, so it can never fire later by surprise.
                    object ret = Get("FieldReturnTitle", "FieldReturnTitleStatus");
                    int st = ret != null ? Status(ret) : -1;
                    if (st >= ReturnAskFirst && st <= ReturnAskLast)
                    {
                        if (!asked) MelonLogger.Msg("load: the game is asking \"Return to title?\"");
                        asked = true;
                    }
                    else if (st == ReturnInit || st == ReturnGoing)
                    {
                        if (!returning) { MelonLogger.Msg("load: the player said Yes; returning to the title"); returningAt = now; }
                        returning = true;
                    }
                    else if (!returning && asked)
                    {
                        Drop("the player chose not to return to the title");
                        return;
                    }
                    if (!asked && !returning && now - since > AskGiveUp) Drop("the game never asked \"Return to title?\"");
                    else if (returning && now - returningAt > TitleGiveUp) Drop("the title screen never came");
                    return;
                }

                int state = Status(title);
                if (state != titleState)
                {
                    titleState = state;
                    stateAt = now;
                    sent = false;
                    MelonLogger.Msg("load: title status " + state);
                }
                float inState = now - stateAt;
                switch (state)
                {
                    case TitleMovie:
                        if (!sent && inState > 0.3f) { sent = true; Press(title, "mSqexLogoWindow", "PressSkipBtn"); MelonLogger.Msg("load: logo movie skipped"); }
                        break;
                    case TitleTop:
                        if (!sent && inState > 0.5f) { sent = true; Press(title, "mTopMenu", "PressStartBtn"); MelonLogger.Msg("load: pressed Start"); }
                        break;
                    case TitleMenu:
                        if (inState > 1f) LoadNow(title);
                        break;
                }
                if (Pending && now - stateAt > TitleGiveUp) Drop("the title screen stopped at status " + state + "; load it by hand");
            }
            catch (Exception e)
            {
                Drop("failed: " + e);
            }
        }

        private static void LoadNow(object title)
        {
            int bank = pendingBank, slot = pendingSlot;
            pendingBank = -1; // whatever happens next, this load is used up
            Type tls = GameApi.Find("DQ8MR.Mods.Toolkit.TitleLoadScreen");
            Type slotType = GameApi.Find("eSaveCommonProcess");
            Type modLog = GameApi.Find("DQ8MR.Mods.Toolkit.ModLog");
            MethodInfo load = tls.GetMethod("Load", All);
            object log = modLog.GetField("Main", All).GetValue(null);
            object[] args = { bank, Enum.ToObject(slotType, slot), log, null };
            MelonLogger.Msg("load: loading " + SaveFolder.CardLabel(bank) + " " + SaveFolder.SlotName(slot) + " from the title");
            if (!(bool)load.Invoke(null, args))
            {
                MelonLogger.Warning("load: the game refused " + SaveFolder.SlotFile(bank, slot) + (args[3] != null ? ": " + args[3] : "") + "; the title screen is left as it is");
                return;
            }
            // Hand over to the game, as the title's own Load screen does.
            Type ui = GameApi.Find("UICamera");
            MethodInfo lockInput = ui != null ? ui.GetMethod("LockInput", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null) : null;
            if (lockInput != null) lockInput.Invoke(null, new object[] { ((Component)title).gameObject.name });
            Type titleStatus = GameApi.Find("eTitleUIStatus");
            FieldInfo next = Field(title.GetType(), "nxtTitleStatus");
            next.SetValue(title, Enum.ToObject(titleStatus, TitleInitFin));
            MethodInfo setNext = Method(title.GetType(), "SetNextStatus");
            setNext.Invoke(title, new[] { Enum.ToObject(titleStatus, TitleTermMenu) });
            MelonLogger.Msg("load: loaded; the game is starting");
        }

        private static void Drop(string why)
        {
            if (Pending) MelonLogger.Msg("load: cancelled, " + why);
            pendingBank = -1;
            pendingSlot = -1;
            asked = false;
            returning = false;
        }

        // ---- reflection helpers ----

        // StateFlowBaseTemplate<T, TStatus>.Get(): the live instance of a game state flow, or null.
        private static object Get(string type, string status)
        {
            Type t = GameApi.Find(type), s = GameApi.Find(status), g = GameApi.Find("StateFlowBaseTemplate`2");
            if (t == null || s == null || g == null) return null;
            object o = g.MakeGenericType(t, s).GetMethod("Get", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, null);
            return o != null && (UnityEngine.Object)o != null ? o : null;
        }

        private static int Status(object flow)
        {
            return Convert.ToInt32(Field(flow.GetType(), "currentStatus").GetValue(flow));
        }

        private static void Press(object title, string window, string method)
        {
            object w = Field(title.GetType(), window).GetValue(title);
            Method(w.GetType(), method).Invoke(w, null);
        }

        private static FieldInfo Field(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, All | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            throw new MissingFieldException(name);
        }

        private static MethodInfo Method(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(name, All | BindingFlags.DeclaredOnly);
                if (m != null) return m;
            }
            throw new MissingMethodException(name);
        }
    }
}
