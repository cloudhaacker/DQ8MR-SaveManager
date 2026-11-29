using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // 0.7.0: a "Manage saves" button on the game's own Save screen (the toolkit's SaveScreen, opened from the pause menu).
    //
    // The button sits under the slots, where the Save Manager has its Recently deleted button. It joins the Save
    // screen's up/down cycle: down from the quick save or up from Slot 1 selects it; Confirm (or a tap) opens the Save
    // Manager on the card being shown; Back from the Save Manager returns here, and the Save screen re-reads its slots.
    //
    // How it stays out of the way:
    // - While the Save screen is saving, showing a message or asking to overwrite, the hook does nothing at all.
    // - Otherwise the Save screen's own Tick runs as normal, except on the frames where the button is involved.
    // - Input: a second NavInput of our own is read every frame so we see the same moves. On frames where we skip the
    //   Save screen's Tick, its own NavInput is still read (and thrown away) so it stays in step and doesn't see a held
    //   direction as a new press next frame.
    // - Clicks are only peeked at (the Clicks fields are read, not taken) unless the click is on our button.
    // If anything here ever throws, the hook switches itself off and the Save screen carries on as if it weren't there.
    internal static class SaveScreenHook
    {
        private const int ButtonClick = 30;
        private const float ButtonX = 260f + 40f, ButtonY = 83f + 504f, ButtonW = 680f, ButtonH = 36f;
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static SaveManagerScreen manager;
        private static object peekNav;
        private static bool open, onButton, failed;
        private static int hiddenCursor = int.MinValue;
        private static GUIStyle style, styleDark;
        private static FieldInfo fInput, fClicks, fBank, fCursor, fConfirming, fMessage, fSaveBank, fClickId, fClickFrame;
        private static MethodInfo mRefresh;

        public static void Install(HarmonyLib.Harmony harmony, SaveManagerScreen screen)
        {
            Type t = GameApi.Find("DQ8MR.Mods.Toolkit.SaveScreen");
            fInput = t.GetField("_input", All);
            fClicks = t.GetField("_clicks", All);
            fBank = t.GetField("_bank", All);
            fCursor = t.GetField("_cursor", All);
            fConfirming = t.GetField("_confirming", All);
            fMessage = t.GetField("_message", All);
            fSaveBank = t.GetField("_saveBank", All);
            mRefresh = t.GetMethod("Refresh", All);
            fClickId = ToolkitUi.ClicksType.GetField("_id", All);
            fClickFrame = ToolkitUi.ClicksType.GetField("_frame", All);
            foreach (object o in new object[] { fInput, fClicks, fBank, fCursor, fConfirming, fMessage, fSaveBank, mRefresh, fClickId, fClickFrame })
                if (o == null) throw new Exception("the Save screen is not built the way this version expects");

            manager = screen;
            peekNav = ToolkitUi.NewNav();
            harmony.Patch(t.GetMethod("Enter", All), null, new HarmonyMethod(typeof(SaveScreenHook).GetMethod("AfterEnter", All)));
            harmony.Patch(t.GetMethod("Tick", All), new HarmonyMethod(typeof(SaveScreenHook).GetMethod("BeforeTick", All)));
            harmony.Patch(t.GetMethod("Draw", All), new HarmonyMethod(typeof(SaveScreenHook).GetMethod("BeforeDraw", All)),
                new HarmonyMethod(typeof(SaveScreenHook).GetMethod("AfterDraw", All)));
            MelonLogger.Msg("hooked SaveScreen (Manage saves button on the game's Save screen)");
        }

        private static void AfterEnter()
        {
            open = false;
            onButton = false;
            if (!failed) ToolkitUi.ResetNav(peekNav);
        }

        private static bool Busy(object s)
        {
            return (int)fSaveBank.GetValue(s) != 0 || fMessage.GetValue(s) != null || (bool)fConfirming.GetValue(s);
        }

        // Look at this frame's click without taking it.
        private static int PeekClick(object clicks)
        {
            int id = (int)fClickId.GetValue(clicks);
            int frame = (int)fClickFrame.GetValue(clicks);
            return Time.frameCount - frame <= 1 ? id : -1;
        }

        // Read the Save screen's own input and throw it away, so it stays in step on frames where its Tick is skipped.
        private static void Discard(object s)
        {
            int dx, dy;
            bool ok, back;
            ToolkitUi.ReadNav(fInput.GetValue(s), out dx, out dy, out ok, out back);
        }

        private static bool BeforeTick(object __instance, ref int __result)
        {
            if (failed) return true;
            try
            {
                if (open)
                {
                    Discard(__instance);
                    if (!manager.Tick())
                    {
                        open = false;
                        onButton = true;
                        mRefresh.Invoke(__instance, null);
                        ToolkitUi.ResetNav(peekNav);
                        MelonLogger.Msg("save screen: back from the Save Manager; slots re-read");
                    }
                    __result = 0;
                    return false;
                }

                int dx, dy;
                bool ok, back;
                ToolkitUi.ReadNav(peekNav, out dx, out dy, out ok, out back);
                if (Busy(__instance)) return true;

                object clicks = fClicks.GetValue(__instance);
                int click = PeekClick(clicks);
                if (click == ButtonClick)
                {
                    ToolkitUi.TakeClick(clicks);
                    Discard(__instance);
                    Open(__instance);
                    __result = 0;
                    return false;
                }

                int cursor = (int)fCursor.GetValue(__instance);
                if (!onButton)
                {
                    if (click < 0 && ((dy > 0 && cursor == 3) || (dy < 0 && cursor == 0)))
                    {
                        onButton = true;
                        Discard(__instance);
                        __result = 0;
                        return false;
                    }
                    return true;
                }

                // The button is selected. A click on a slot or a card tab goes back to the Save screen's own handling.
                if (click >= 0) { onButton = false; return true; }
                Discard(__instance);
                __result = 0;
                if (back) { onButton = false; __result = -1; return false; } // Back closes the Save screen, as it normally does
                if (ok) { Open(__instance); return false; }
                if (dy != 0)
                {
                    onButton = false;
                    fCursor.SetValue(__instance, dy > 0 ? 0 : 3);
                    return false;
                }
                if (dx != 0)
                {
                    int bank = ((int)fBank.GetValue(__instance) + dx + 4) % 4;
                    fBank.SetValue(__instance, bank);
                    mRefresh.Invoke(__instance, null);
                }
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        private static void Open(object s)
        {
            int bank = (int)fBank.GetValue(s) + 1;
            MelonLogger.Msg("save screen: Manage saves on " + SaveFolder.CardLabel(bank));
            manager.EnterOn(bank);
            open = true;
            onButton = false;
        }

        private static bool BeforeDraw(object __instance, DQ8MR.Mods.Toolkit.OverlaySkin k)
        {
            if (failed) return true;
            try
            {
                if (open) { manager.Draw(k); return false; }
                if (onButton)
                {
                    // No slot lights up while the button is selected.
                    hiddenCursor = (int)fCursor.GetValue(__instance);
                    fCursor.SetValue(__instance, -1);
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
            return true;
        }

        private static void AfterDraw(object __instance, DQ8MR.Mods.Toolkit.OverlaySkin k)
        {
            if (hiddenCursor != int.MinValue)
            {
                try { fCursor.SetValue(__instance, hiddenCursor); } catch (Exception) { }
                hiddenCursor = int.MinValue;
            }
            if (failed || open) return;
            try
            {
                if (style == null)
                {
                    style = new GUIStyle(ToolkitUi.Style(k, "TextLeft")) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
                    styleDark = new GUIStyle(ToolkitUi.Style(k, "TextLeftDark")) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
                }
                bool busy = Busy(__instance);
                bool focus = onButton && !busy;
                Rect b = new Rect(ButtonX, ButtonY, ButtonW, ButtonH);
                if (!busy) ToolkitUi.AddClick(fClicks.GetValue(__instance), b, ButtonClick);
                ToolkitUi.DrawTexture(k, b, ToolkitUi.Texture(k, focus ? "CellFocus" : "Cell"));
                GUI.Label(b, ToolkitUi.Loc("Manage saves"), focus ? styleDark : style);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static void Fail(Exception e)
        {
            failed = true;
            open = false;
            onButton = false;
            MelonLogger.Error("save screen: the Manage saves button stopped working and is switched off; the Save screen works as normal. " + e);
        }
    }
}
