using System;
using MelonLoader;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // The Save Manager screen, opened from the in-game Misc menu.
    //
    // Flow (0.5.0):
    //   Browse   pick a memory card and a save, Confirm opens the pop-up menu
    //   Menu     Copy / Move / Delete / Cancel
    //   Pick     choose an empty Slot 1-3 on any card for the copy or move
    //   Confirm  "Copy/Move ... to ...?" or "Delete ...?"  Yes / No (No is selected first)
    //   Message  the result, OK closes it
    //
    // It plugs into the toolkit as an ISubScreen: the Misc menu calls Enter once, then Tick every frame until Tick
    // returns false (closed), and Draw from OnGUI. Every call is wrapped so a problem closes the screen and logs once
    // instead of disturbing the game's menu.
    internal class SaveManagerScreen : DQ8MR.Mods.Toolkit.ISubScreen
    {
        private enum Mode { Browse, Menu, Pick, Confirm, Message }

        private const int Rows = 5; // Slot 1-3, quick save, autosave. Slot 5 rides along with the autosave and is not shown.
        private const int Copyable = 3; // only Slots 1-3 can be copied in this version
        private const int BankClickBase = 20; // ids the toolkit's memory card selector reports (SaveScreen.MemoryCardId)
        private const int PopupClickBase = 100;
        private const float PanelX = 260f, PanelY = 83f, PanelW = 760f, PanelH = 554f;
        private const float RowX = PanelX + 40f, RowW = 680f, RowH = 70f, RowStep = 80f, RowTop = PanelY + 106f;
        private const float PopW = 460f, PopItemH = 60f, PopItemStep = 68f;

        private object _nav;
        private object _clicks;
        private int _bank; // 0-3; memory card _bank + 1
        private int _cursor;
        private readonly SaveInfo[] _rows = new SaveInfo[Rows];
        private int _nextRead = Rows;
        private bool _failed;
        private GUIStyle _left, _right, _leftDark, _rightDark, _leftOff, _rightOff, _popText, _popItem, _popItemDark, _popItemOff;

        private Mode _mode;
        private int _popCursor;
        private string[] _popItems;
        private bool[] _popEnabled;
        private string _popText_;
        private int _srcBank, _srcSlot; // what is being copied (card 1-4, slot 0-2)
        private SaveInfo _srcInfo;
        private int _dstBank, _dstSlot;
        private bool _deleting; // which question the Confirm pop-up is asking
        private bool _moving;   // the Pick screen is choosing a place to move to (otherwise to copy to)
        private const int Deletable = 4; // Slots 1-3 and the quick save; the autosave has a companion file (slot 5)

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
                _mode = Mode.Browse;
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

        // ---- reading ----

        private void StartReading()
        {
            for (int i = 0; i < Rows; i++) _rows[i] = null;
            _nextRead = 0;
        }

        private void ReadNext()
        {
            if (_nextRead >= Rows) return;
            SaveInfo info = SaveReader.Read(SaveFolder.SlotFile(_bank + 1, _nextRead));
            _rows[_nextRead] = info;
            MelonLogger.Msg("save manager: card " + (_bank + 1) + " " + SaveFolder.SlotName(_nextRead) + ": " + SaveReader.Describe(info));
            _nextRead++;
        }

        private bool Loaded
        {
            get { return _nextRead >= Rows; }
        }

        // ---- input ----

        private bool TickInner()
        {
            // One file per frame, so switching cards never makes the menu stutter.
            ReadNext();

            int dx, dy;
            bool confirm, cancel;
            ToolkitUi.ReadNav(_nav, out dx, out dy, out confirm, out cancel);
            int click = ToolkitUi.TakeClick(_clicks);

            switch (_mode)
            {
                case Mode.Browse: return TickBrowse(dx, dy, confirm, cancel, click);
                case Mode.Pick: TickPick(dx, dy, confirm, cancel, click); return true;
                default: TickPopup(dy, confirm, cancel, click); return true;
            }
        }

        private bool TickBrowse(int dx, int dy, bool confirm, bool cancel, int click)
        {
            if (cancel)
            {
                MelonLogger.Msg("save manager: closed");
                return false;
            }
            ChangeCard(dx, click);
            if (click >= 0 && click < Rows) { _cursor = click; confirm = true; }
            if (dy != 0) _cursor = (_cursor + dy + Rows) % Rows;
            if (!confirm || !Loaded) return true;

            SaveInfo info = _rows[_cursor];
            MelonLogger.Msg("save manager: picked card " + (_bank + 1) + " " + SaveFolder.SlotName(_cursor));
            if (info == null || !info.Exists) { ShowMessage("This slot is empty."); return true; }
            _srcBank = _bank + 1;
            _srcSlot = _cursor;
            _srcInfo = info;
            bool canCopy = _cursor < Copyable && info.Readable;
            bool canDelete = _cursor < Deletable;
            string text = Describe(info, _srcBank, _srcSlot);
            if (_cursor == Deletable) text += "\nThe autosave can't be copied, moved or deleted yet.";
            else if (_cursor >= Copyable) text += "\nQuick saves can't be copied or moved yet.";
            else if (!info.Readable) text += "\nThis save can't be read, so it can't be copied or moved.";
            OpenPopup(Mode.Menu, text, new[] { "Copy", "Move", "Delete", "Cancel" }, new[] { canCopy, canCopy, canDelete, true }, canCopy ? 0 : 3);
            return true;
        }

        private void TickPick(int dx, int dy, bool confirm, bool cancel, int click)
        {
            if (cancel)
            {
                MelonLogger.Msg("save manager: " + (_moving ? "move" : "copy") + " cancelled");
                _mode = Mode.Browse;
                _cursor = _srcSlot;
                if (_bank + 1 != _srcBank) { _bank = _srcBank - 1; StartReading(); }
                return;
            }
            if (ChangeCard(dx, click)) _cursor = 0;
            if (click >= 0 && click < Rows) { _cursor = click; confirm = true; }
            if (dy != 0) _cursor = (_cursor + dy + Rows) % Rows;
            if (!confirm || !Loaded) return;
            if (!IsTarget(_cursor))
            {
                MelonLogger.Msg("save manager: card " + (_bank + 1) + " " + SaveFolder.SlotName(_cursor) + " is not an empty Slot 1-3");
                return;
            }

            _dstBank = _bank + 1;
            _dstSlot = _cursor;
            _deleting = false;
            MelonLogger.Msg("save manager: " + (_moving ? "move" : "copy") + " target card " + _dstBank + " " + SaveFolder.SlotName(_dstSlot));
            OpenPopup(Mode.Confirm,
                (_moving ? "Move " : "Copy ") + _srcInfo.Hero + " Lv " + _srcInfo.Level + " (Memory Card " + _srcBank + ", " + SaveFolder.SlotName(_srcSlot) + ")\nto Memory Card " + _dstBank + ", " + SaveFolder.SlotName(_dstSlot) + "?",
                new[] { _moving ? "Yes, move" : "Yes, copy", "No" }, new[] { true, true }, 1);
        }

        private void TickPopup(int dy, bool confirm, bool cancel, int click)
        {
            if (cancel) { ClosePopup(false); return; }
            if (click >= PopupClickBase && click < PopupClickBase + _popItems.Length)
            {
                _popCursor = click - PopupClickBase;
                confirm = true;
            }
            if (dy != 0)
            {
                for (int step = 0; step < _popItems.Length; step++)
                {
                    _popCursor = (_popCursor + dy + _popItems.Length) % _popItems.Length;
                    if (_popEnabled[_popCursor]) break;
                }
            }
            if (!confirm || !_popEnabled[_popCursor]) return;
            ClosePopup(true);
        }

        private void ClosePopup(bool chosen)
        {
            Mode was = _mode;
            string item = _popItems[_popCursor];
            if (was == Mode.Message) { _mode = Mode.Browse; return; }
            if (was == Mode.Menu)
            {
                if (chosen && (item == "Copy" || item == "Move"))
                {
                    _moving = item == "Move";
                    MelonLogger.Msg("save manager: " + (_moving ? "move" : "copy") + " from card " + _srcBank + " " + SaveFolder.SlotName(_srcSlot) + "; choosing a target");
                    _mode = Mode.Pick;
                    _cursor = FirstTarget();
                    return;
                }
                if (chosen && item == "Delete")
                {
                    _deleting = true;
                    MelonLogger.Msg("save manager: delete card " + _srcBank + " " + SaveFolder.SlotName(_srcSlot) + "?");
                    string who = _srcInfo.Readable ? _srcInfo.Hero + " Lv " + _srcInfo.Level + " " : "";
                    OpenPopup(Mode.Confirm,
                        "Delete " + who + "(Memory Card " + _srcBank + ", " + SaveFolder.SlotName(_srcSlot) + ")?\nIt is moved to the SaveManagerBackups folder, so it can be restored.",
                        new[] { "Yes, delete", "No" }, new[] { true, true }, 1);
                    return;
                }
                _mode = Mode.Browse;
                return;
            }
            if (was == Mode.Confirm && _deleting)
            {
                if (!chosen || item != "Yes, delete")
                {
                    MelonLogger.Msg("save manager: delete not confirmed");
                    _mode = Mode.Browse;
                    return;
                }
                string problem = FileOps.Delete(_srcBank, _srcSlot);
                StartReading();
                ShowMessage(problem ?? "Deleted. A backup is in the SaveManagerBackups folder.");
                return;
            }
            if (was == Mode.Confirm)
            {
                if (!chosen || (item != "Yes, copy" && item != "Yes, move"))
                {
                    MelonLogger.Msg("save manager: " + (_moving ? "move" : "copy") + " not confirmed");
                    _mode = Mode.Pick;
                    return;
                }
                string problem = _moving
                    ? FileOps.Move(_srcBank, _srcSlot, _dstBank, _dstSlot)
                    : FileOps.Copy(_srcBank, _srcSlot, _dstBank, _dstSlot);
                StartReading();
                _cursor = _dstSlot;
                string where = "Memory Card " + _dstBank + ", " + SaveFolder.SlotName(_dstSlot);
                ShowMessage(problem ?? (_moving ? "Moved to " + where + ". The original is kept in the SaveManagerBackups folder." : "Copied to " + where + "."));
            }
        }

        // Left/right or a tap on a card. Returns true when the card changed.
        private bool ChangeCard(int dx, int click)
        {
            if (click >= BankClickBase && click < BankClickBase + SaveFolder.Banks) dx = click - BankClickBase - _bank;
            if (dx == 0) return false;
            _bank = (_bank + dx + SaveFolder.Banks * 4) % SaveFolder.Banks;
            MelonLogger.Msg("save manager: memory card " + (_bank + 1));
            StartReading();
            return true;
        }

        // An empty Slot 1-3 is a place a copy may go.
        private bool IsTarget(int row)
        {
            return row < Copyable && _rows[row] != null && !_rows[row].Exists;
        }

        private int FirstTarget()
        {
            for (int i = 0; i < Copyable; i++)
            {
                if (IsTarget(i)) return i;
            }
            return 0;
        }

        private void OpenPopup(Mode mode, string text, string[] items, bool[] enabled, int cursor)
        {
            _mode = mode;
            _popText_ = text;
            _popItems = items;
            _popEnabled = enabled;
            _popCursor = cursor;
        }

        private void ShowMessage(string text)
        {
            MelonLogger.Msg("save manager: message: " + text);
            OpenPopup(Mode.Message, text, new[] { "OK" }, new[] { true }, 0);
        }

        private static string Describe(SaveInfo info, int bank, int slot)
        {
            return "Memory Card " + bank + ", " + SaveFolder.SlotName(slot) + "\n" + info.Hero + "   Lv " + info.Level + "   " + info.PlayTime;
        }

        // ---- drawing ----

        private void DrawInner(object skin)
        {
            EnsureStyles(skin);
            bool popup = _mode == Mode.Menu || _mode == Mode.Confirm || _mode == Mode.Message;
            ToolkitUi.DrawTexture(skin, new Rect(PanelX, PanelY, PanelW, PanelH), ToolkitUi.Texture(skin, "Panel"));
            GUI.Label(new Rect(PanelX, PanelY + 14f, PanelW, 32f), _mode == Mode.Pick ? (_moving ? "MOVE TO WHICH SLOT?" : "COPY TO WHICH SLOT?") : "SAVE MANAGER", ToolkitUi.Style(skin, "Title"));
            ToolkitUi.DrawBankSelector(skin, _clicks, RowX, PanelY + 56f, RowW, _bank, !popup);

            Texture2D cell = ToolkitUi.Texture(skin, "Cell");
            Texture2D focusCell = ToolkitUi.Texture(skin, "CellFocus");
            for (int i = 0; i < Rows; i++)
            {
                Rect r = new Rect(RowX, RowTop + i * RowStep, RowW, RowH);
                if (!popup) ToolkitUi.AddClick(_clicks, r, i);
                bool focus = !popup && i == _cursor;
                ToolkitUi.DrawTexture(skin, r, focus ? focusCell : cell);
                DrawRow(r, i, _rows[i], focus);
            }
            string hint = _mode == Mode.Pick
                ? "Choose an empty Slot 1-3 on any memory card.     Back: cancel"
                : "Confirm: options     Back: close";
            GUI.Label(new Rect(PanelX, PanelY + PanelH - 44f, PanelW, 28f), hint, ToolkitUi.Style(skin, "Hint"));

            if (popup) DrawPopup(skin);
        }

        private void DrawRow(Rect r, int slot, SaveInfo info, bool focus)
        {
            bool picking = _mode == Mode.Pick;
            bool isSource = picking && _bank + 1 == _srcBank && slot == _srcSlot;
            bool dim = (info != null && !info.Exists && !picking) || (picking && !IsTarget(slot));
            GUIStyle left = dim ? _leftOff : focus ? _leftDark : _left;
            GUIStyle right = dim ? _rightOff : focus ? _rightDark : _right;
            Rect topLeft = new Rect(r.x + 18f, r.y + 4f, r.width * 0.54f, 32f);
            Rect topRight = new Rect(r.x + r.width * 0.56f, r.y + 4f, r.width * 0.44f - 18f, 32f);
            Rect bottomLeft = new Rect(r.x + 18f, r.y + 36f, r.width * 0.55f - 18f, 32f);
            Rect bottomRight = new Rect(r.x + r.width * 0.56f, r.y + 36f, r.width * 0.44f - 18f, 32f);

            string title = SaveFolder.SlotName(slot);
            if (isSource) title += _moving ? "   (moving this)" : "   (copying this)";
            else if (info != null && info.Readable && info.Cleared) title += "   (Cleared)";
            GUI.Label(topLeft, title, left);

            if (info == null)
            {
                GUI.Label(bottomLeft, "Reading...", left);
                return;
            }
            if (!info.Exists)
            {
                GUI.Label(bottomLeft, picking && IsTarget(slot) ? (_moving ? "Empty: move here" : "Empty: copy here") : "Empty", left);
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

        // A dialog in the middle of the screen with big, easy-to-read choices.
        private void DrawPopup(object skin)
        {
            // Measure the wrapped text so long messages never run into the buttons.
            float textH = _popText.CalcHeight(new GUIContent(_popText_), PopW - 60f) + 16f;
            float h = 40f + textH + _popItems.Length * PopItemStep + 16f;
            float x = (1280f - PopW) / 2f;
            float y = (720f - h) / 2f;
            Texture2D dim = ToolkitUi.Texture(skin, "Dim");
            if (dim != null) ToolkitUi.DrawTexture(skin, new Rect(-200f, -200f, 1680f, 1120f), dim);
            ToolkitUi.DrawTexture(skin, new Rect(x, y, PopW, h), ToolkitUi.Texture(skin, "Panel"));
            GUI.Label(new Rect(x + 30f, y + 28f, PopW - 60f, textH), _popText_, _popText);

            Texture2D cell = ToolkitUi.Texture(skin, "Cell");
            Texture2D focusCell = ToolkitUi.Texture(skin, "CellFocus");
            float iy = y + 28f + textH;
            for (int i = 0; i < _popItems.Length; i++)
            {
                Rect r = new Rect(x + 40f, iy + i * PopItemStep, PopW - 80f, PopItemH);
                if (_popEnabled[i]) ToolkitUi.AddClick(_clicks, r, PopupClickBase + i);
                bool focus = i == _popCursor;
                ToolkitUi.DrawTexture(skin, r, focus ? focusCell : cell);
                GUI.Label(r, _popItems[i], !_popEnabled[i] ? _popItemOff : focus ? _popItemDark : _popItem);
            }
        }

        // Same text styles as the toolkit's Save screen rows, at its row font size; bigger and centred for the pop-ups.
        private void EnsureStyles(object skin)
        {
            if (_left != null) return;
            _left = Sized(ToolkitUi.Style(skin, "TextLeft"), 16, null);
            _right = Sized(ToolkitUi.Style(skin, "TextRight"), 16, null);
            _leftDark = Sized(ToolkitUi.Style(skin, "TextLeftDark"), 16, null);
            _rightDark = Sized(ToolkitUi.Style(skin, "TextRightDark"), 16, null);
            _leftOff = Sized(ToolkitUi.Style(skin, "TextLeftOff"), 16, null);
            _rightOff = Sized(ToolkitUi.Style(skin, "TextRightOff"), 16, null);
            _popText = Sized(ToolkitUi.Style(skin, "TextLeft"), 19, TextAnchor.UpperCenter);
            _popText.wordWrap = true;
            _popItem = Sized(ToolkitUi.Style(skin, "TextLeft"), 22, TextAnchor.MiddleCenter);
            _popItemDark = Sized(ToolkitUi.Style(skin, "TextLeftDark"), 22, TextAnchor.MiddleCenter);
            _popItemOff = Sized(ToolkitUi.Style(skin, "TextLeftOff"), 22, TextAnchor.MiddleCenter);
        }

        private static GUIStyle Sized(GUIStyle s, int size, TextAnchor? anchor)
        {
            GUIStyle copy = new GUIStyle(s);
            copy.fontSize = size;
            if (anchor.HasValue) copy.alignment = anchor.Value;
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
