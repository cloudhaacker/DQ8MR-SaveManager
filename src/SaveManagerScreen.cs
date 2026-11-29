using System;
using MelonLoader;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // The Save Manager screen, opened from the in-game Misc menu. Version 0.2.0 only shows the saves on each memory card;
    // it has no actions yet and never writes anything.
    //
    // It plugs into the toolkit as an ISubScreen: the Misc menu calls Enter once, then Tick every frame until Tick
    // returns false (closed), and Draw from OnGUI. Every call is wrapped so a problem closes the screen and logs once
    // instead of disturbing the game's menu.
    internal class SaveManagerScreen : DQ8MR.Mods.Toolkit.ISubScreen
    {
        private const int Rows = 5; // Slot 1-3, quick save, autosave. Slot 5 rides along with the autosave and is not shown.
        private const int BankClickBase = 20; // ids the toolkit's memory card selector reports (SaveScreen.MemoryCardId)
        private const float PanelX = 260f, PanelY = 83f, PanelW = 760f, PanelH = 554f;
        private const float RowX = PanelX + 40f, RowW = 680f, RowH = 70f, RowStep = 80f, RowTop = PanelY + 106f;

        private object _nav;
        private object _clicks;
        private int _bank; // 0-3; memory card _bank + 1
        private int _cursor;
        private readonly SaveInfo[] _rows = new SaveInfo[Rows];
        private int _nextRead = Rows;
        private bool _failed;
        private GUIStyle _left, _right, _leftDark, _rightDark, _leftOff, _rightOff;

        public void Enter()
        {
            try
            {
                if (_nav == null) _nav = ToolkitUi.NewNav();
                if (_clicks == null) _clicks = ToolkitUi.NewClicks();
                ToolkitUi.ResetNav(_nav);
                ToolkitUi.TakeClick(_clicks);
                _bank = Mathf.Clamp(ToolkitUi.CurrentBank(), 1, SaveFolder.Banks) - 1;
                _cursor = 0;
                _failed = false;
                MelonLogger.Msg("save manager: opened on memory card " + (_bank + 1));
                StartReading();
            }
            catch (Exception e)
            {
                Fail("enter", e);
            }
        }

        public bool Tick()
        {
            if (_failed) return false;
            try
            {
                return TickInner();
            }
            catch (Exception e)
            {
                Fail("tick", e);
                return false;
            }
        }

        public void Draw(DQ8MR.Mods.Toolkit.OverlaySkin k)
        {
            if (_failed) return;
            try
            {
                DrawInner(k);
            }
            catch (Exception e)
            {
                Fail("draw", e);
            }
        }

        private void StartReading()
        {
            for (int i = 0; i < Rows; i++) _rows[i] = null;
            _nextRead = 0;
        }

        private bool TickInner()
        {
            // One file per frame, so switching cards never makes the menu stutter.
            if (_nextRead < Rows)
            {
                SaveInfo info = SaveReader.Read(SaveFolder.SlotFile(_bank + 1, _nextRead));
                _rows[_nextRead] = info;
                MelonLogger.Msg("save manager: card " + (_bank + 1) + " " + SaveFolder.SlotName(_nextRead) + ": " + SaveReader.Describe(info));
                _nextRead++;
            }

            int dx, dy;
            bool confirm, cancel;
            ToolkitUi.ReadNav(_nav, out dx, out dy, out confirm, out cancel);
            int click = ToolkitUi.TakeClick(_clicks);

            if (cancel)
            {
                MelonLogger.Msg("save manager: closed");
                return false;
            }
            if (click >= BankClickBase && click < BankClickBase + SaveFolder.Banks) dx = click - BankClickBase - _bank;
            if (dx != 0)
            {
                _bank = (_bank + dx + SaveFolder.Banks * 4) % SaveFolder.Banks;
                MelonLogger.Msg("save manager: memory card " + (_bank + 1));
                StartReading();
            }
            if (click >= 0 && click < Rows)
            {
                _cursor = click;
                confirm = true;
            }
            if (dy != 0) _cursor = (_cursor + dy + Rows) % Rows;
            if (confirm) MelonLogger.Msg("save manager: picked card " + (_bank + 1) + " " + SaveFolder.SlotName(_cursor) + " (no actions yet in this version)");
            return true;
        }

        private void DrawInner(object skin)
        {
            EnsureStyles(skin);
            ToolkitUi.DrawTexture(skin, new Rect(PanelX, PanelY, PanelW, PanelH), ToolkitUi.Texture(skin, "Panel"));
            GUI.Label(new Rect(PanelX, PanelY + 14f, PanelW, 32f), "SAVE MANAGER", ToolkitUi.Style(skin, "Title"));
            ToolkitUi.DrawBankSelector(skin, _clicks, RowX, PanelY + 56f, RowW, _bank, true);

            Texture2D cell = ToolkitUi.Texture(skin, "Cell");
            Texture2D focusCell = ToolkitUi.Texture(skin, "CellFocus");
            for (int i = 0; i < Rows; i++)
            {
                Rect r = new Rect(RowX, RowTop + i * RowStep, RowW, RowH);
                ToolkitUi.AddClick(_clicks, r, i);
                bool focus = i == _cursor;
                ToolkitUi.DrawTexture(skin, r, focus ? focusCell : cell);
                DrawRow(r, i, _rows[i], focus);
            }
            GUI.Label(new Rect(PanelX, PanelY + PanelH - 44f, PanelW, 28f),
                "Copy, move and delete are coming in later versions.     Back: close", ToolkitUi.Style(skin, "Hint"));
        }

        private void DrawRow(Rect r, int slot, SaveInfo info, bool focus)
        {
            bool empty = info != null && !info.Exists;
            GUIStyle left = empty ? _leftOff : focus ? _leftDark : _left;
            GUIStyle right = empty ? _rightOff : focus ? _rightDark : _right;
            Rect topLeft = new Rect(r.x + 18f, r.y + 4f, r.width * 0.54f, 32f);
            Rect topRight = new Rect(r.x + r.width * 0.56f, r.y + 4f, r.width * 0.44f - 18f, 32f);
            Rect bottomLeft = new Rect(r.x + 18f, r.y + 36f, r.width * 0.55f - 18f, 32f);
            Rect bottomRight = new Rect(r.x + r.width * 0.56f, r.y + 36f, r.width * 0.44f - 18f, 32f);

            string title = SaveFolder.SlotName(slot);
            if (info != null && info.Readable && info.Cleared) title += "   (Cleared)";
            GUI.Label(topLeft, title, left);

            if (info == null)
            {
                GUI.Label(bottomLeft, "Reading...", left);
                return;
            }
            if (!info.Exists)
            {
                GUI.Label(bottomLeft, "Empty", left);
                return;
            }
            if (!info.Readable)
            {
                GUI.Label(bottomLeft, "This save can't be read", left);
                GUI.Label(bottomRight, "Saved " + info.Modified.ToString("yyyy-MM-dd HH:mm"), right);
                return;
            }
            GUI.Label(topRight, info.Place, right);
            GUI.Label(bottomLeft, info.Hero + "   Lv " + info.Level + "   " + info.PlayTime, left);
            GUI.Label(bottomRight, "Saved " + info.Modified.ToString("yyyy-MM-dd HH:mm"), right);
        }

        // Same text styles as the toolkit's Save screen rows, at its row font size.
        private void EnsureStyles(object skin)
        {
            if (_left != null) return;
            _left = Sized(ToolkitUi.Style(skin, "TextLeft"));
            _right = Sized(ToolkitUi.Style(skin, "TextRight"));
            _leftDark = Sized(ToolkitUi.Style(skin, "TextLeftDark"));
            _rightDark = Sized(ToolkitUi.Style(skin, "TextRightDark"));
            _leftOff = Sized(ToolkitUi.Style(skin, "TextLeftOff"));
            _rightOff = Sized(ToolkitUi.Style(skin, "TextRightOff"));
        }

        private static GUIStyle Sized(GUIStyle s)
        {
            GUIStyle copy = new GUIStyle(s);
            copy.fontSize = 16;
            return copy;
        }

        private void Fail(string where, Exception e)
        {
            if (_failed) return;
            _failed = true;
            Exception inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            MelonLogger.Warning("save manager: " + where + " failed, closing the screen: " + inner.GetType().Name + ": " + inner.Message);
        }
    }
}
