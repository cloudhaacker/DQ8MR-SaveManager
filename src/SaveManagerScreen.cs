using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace DQ8MRSaveManager
{
    // The Save Manager screen, opened from the in-game Misc menu.
    //
    // Pages: Memory Card 0-3 (the game's own numbering) and Recently deleted (the newest saves kept in SaveManagerBackups).
    // Left/right switches pages; Recently deleted sits after Memory Card 3 and has its own button under the rows.
    //
    // Flow (0.6.1):
    //   Browse   pick a save, Confirm opens the pop-up menu
    //   Menu     Copy / Move / Delete / Cancel   (on the Deleted page: Restore / Cancel)
    //   Pick     choose an empty slot on any card for a copy, move or restore
    //   Confirm  "Copy/Move/Restore ... to ...?" or "Delete ...?"  Yes / No (No is selected first)
    //   Message  the result, OK closes it
    //
    // It plugs into the toolkit as an ISubScreen: the Misc menu calls Enter once, then Tick every frame until Tick
    // returns false (closed), and Draw from OnGUI. Every call is wrapped so a problem closes the screen and logs once
    // instead of disturbing the game's menu.
    internal class SaveManagerScreen : DQ8MR.Mods.Toolkit.ISubScreen
    {
        private enum Mode { Browse, Menu, Pick, Confirm, Message }
        private enum Action { None, Copy, Move, Delete, Restore }

        private const int Rows = 5;          // Slot 1-3, quick save, autosave. Slot 5 rides along with the autosave.
        private const int Copyable = 3;      // Slots 1-3 can be copied and moved
        private const int Deletable = 4;     // Slots 1-3 and the quick save can be deleted
        private const int DeletedPage = 4;   // page index after the four memory cards
        private const int Pages = 5;
        private const int DeletedShown = 10; // newest backups listed on the Deleted page
        private const int BankClickBase = 20; // ids the toolkit's memory card selector reports (SaveScreen.MemoryCardId)
        private const int DeletedTabClick = 24;
        private const int PopupClickBase = 100;
        private const float PanelX = 260f, PanelY = 83f, PanelW = 760f, PanelH = 554f;
        private const float RowX = PanelX + 40f, RowW = 680f, RowH = 70f, RowStep = 80f, RowTop = PanelY + 106f;
        private const float ButtonY = PanelY + 504f, ButtonH = 36f; // the "Recently deleted" button under the rows
        private const float PopW = 460f, PopItemH = 60f, PopItemStep = 68f;

        private object _nav;
        private object _clicks;
        private int _page;   // 0-3 = memory card _page + 1, 4 = Deleted
        private int _cursor; // row on a card page, or index into _deleted on the Deleted page
        private int _scroll; // first _deleted entry shown
        private readonly SaveInfo[] _rows = new SaveInfo[Rows];
        private int _nextRead = Rows;
        private List<BackupEntry> _deleted = new List<BackupEntry>();
        private int _nextDeletedRead;
        private bool _failed;
        private int _keptCount; // saves in SaveManagerBackups, shown on the Recently deleted button
        private readonly string[][] _text = new string[Rows][]; // the game's own row text per card row: line1, line2, place
        private GUIStyle _left, _right, _leftDark, _rightDark, _leftOff, _rightOff, _popText, _popItem, _popItemDark, _popItemOff, _tab, _tabDark;

        private Mode _mode;
        private Action _action;
        private int _popCursor;
        private string[] _popItems;
        private bool[] _popEnabled;
        private string _popTextValue;
        private bool _confirmFromPick;   // "No" at the confirm goes back to choosing a slot
        private int _srcBank, _srcSlot;  // the save being copied, moved or deleted (card 1-4, slot 0-3)
        private SaveInfo _srcInfo;
        private BackupEntry _srcBackup;  // the backup being restored
        private int _dstBank, _dstSlot;

        public void Enter()
        {
            try
            {
                if (_nav == null) _nav = ToolkitUi.NewNav();
                if (_clicks == null) _clicks = ToolkitUi.NewClicks();
                ToolkitUi.ResetNav(_nav);
                ToolkitUi.TakeClick(_clicks);
                _page = Mathf.Clamp(ToolkitUi.CurrentBank(), 1, SaveFolder.Banks) - 1;
                _cursor = 0;
                _failed = false;
                _mode = Mode.Browse;
                _action = Action.None;
                MelonLogger.Msg("save manager: opened on " + SaveFolder.CardLabel(_page + 1));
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

        private bool OnDeletedPage
        {
            get { return _page == DeletedPage; }
        }

        private void StartReading()
        {
            for (int i = 0; i < Rows; i++) { _rows[i] = null; _text[i] = null; }
            _nextRead = Rows;
            _scroll = 0;
            List<BackupEntry> all = BackupStore.List();
            _keptCount = all.Count;
            if (OnDeletedPage)
            {
                _deleted = all.Count > DeletedShown ? all.GetRange(0, DeletedShown) : all;
                _nextDeletedRead = 0;
                MelonLogger.Msg("save manager: deleted page, " + all.Count + " kept save(s), showing " + _deleted.Count);
            }
            else
            {
                _nextRead = 0;
            }
        }

        // One file per frame, so switching pages never makes the menu stutter.
        private void ReadNext()
        {
            if (!OnDeletedPage && _nextRead < Rows)
            {
                string path = SaveFolder.SlotFile(_page + 1, _nextRead);
                SaveInfo info = SaveReader.Read(path);
                _text[_nextRead] = GameText(path, info);
                _rows[_nextRead] = info;
                MelonLogger.Msg("save manager: " + SaveFolder.CardLabel(_page + 1) + " " + SaveFolder.SlotName(_nextRead) + ": " + SaveReader.Describe(info));
                _nextRead++;
            }
            else if (OnDeletedPage && _nextDeletedRead < _deleted.Count)
            {
                BackupEntry e = _deleted[_nextDeletedRead];
                e.Info = SaveReader.Read(e.Path);
                e.Text = GameText(e.Path, e.Info);
                MelonLogger.Msg("save manager: kept (" + e.Reason + " " + e.When.ToString("yyyy-MM-dd HH:mm:ss") + ", from " + SaveFolder.CardLabel(e.Bank) + " " + SaveFolder.SlotName(e.Slot) + (e.Restored ? ", restored before" : "") + "): " + SaveReader.Describe(e.Info));
                _nextDeletedRead++;
            }
        }

        // The game's own preview text for a file (the same lines its Save screen shows), or ours if that fails.
        private static string[] GameText(string path, SaveInfo info)
        {
            try
            {
                string l1, l2, place;
                ToolkitUi.Describe(path, out l1, out l2, out place);
                return new[] { l1, l2, place };
            }
            catch (Exception)
            {
                if (!info.Exists) return new[] { "Empty", "", "" };
                return new[] { info.Hero + "   Lv " + info.Level + "   " + info.PlayTime, "Saved " + info.Modified.ToString("yyyy-MM-dd HH:mm"), info.Place };
            }
        }

        private bool Loaded
        {
            get { return OnDeletedPage ? _nextDeletedRead >= _deleted.Count : _nextRead >= Rows; }
        }

        private int RowCount
        {
            get { return OnDeletedPage ? _deleted.Count : Rows; }
        }

        // ---- input ----

        private bool TickInner()
        {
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
            if (ChangePage(dx, click, true)) _cursor = 0;
            if (click >= 0 && click < Rows) { _cursor = _scroll + click; confirm = true; }
            if (dy != 0 && RowCount > 0) _cursor = (_cursor + dy + RowCount) % RowCount;
            KeepCursorVisible();
            if (!confirm || !Loaded) return true;
            if (OnDeletedPage) { PickBackup(); return true; }

            SaveInfo info = _rows[_cursor];
            MelonLogger.Msg("save manager: picked " + SaveFolder.CardLabel(_page + 1) + " " + SaveFolder.SlotName(_cursor));
            if (info == null || !info.Exists) { ShowMessage("This slot is empty."); return true; }
            _srcBank = _page + 1;
            _srcSlot = _cursor;
            _srcInfo = info;
            _srcBackup = null;
            bool canCopy = _cursor < Copyable && info.Readable;
            bool canDelete = _cursor < Deletable;
            string text = Describe(info, ToolkitUi.SlotTitle(_srcBank - 1, _srcSlot));
            if (_cursor == Deletable) text += "\nThe autosave can't be copied, moved or deleted yet.";
            else if (_cursor >= Copyable) text += "\nQuick saves can't be copied or moved yet.";
            else if (!info.Readable) text += "\nThis save can't be read, so it can't be copied or moved.";
            OpenPopup(Mode.Menu, text, new[] { "Copy", "Move", "Delete", "Cancel" }, new[] { canCopy, canCopy, canDelete, true }, canCopy ? 0 : 3);
            return true;
        }

        private void PickBackup()
        {
            if (_deleted.Count == 0) { ShowMessage("Nothing has been deleted yet."); return; }
            BackupEntry e = _deleted[_cursor];
            MelonLogger.Msg("save manager: picked kept save " + e.Path);
            _srcBackup = e;
            _srcBank = -1;
            _srcSlot = e.Slot;
            _srcInfo = e.Info;
            bool canRestore = e.Info != null && e.Info.Readable && e.Slot <= 3;
            string text = Describe(e.Info, e.Reason + " " + e.When.ToString("yyyy-MM-dd HH:mm") + "\nfrom " + ToolkitUi.SlotTitle(e.Bank - 1, e.Slot));
            if (e.Restored) text += "\nRestored before; restoring again makes another copy.";
            if (!canRestore) text += "\nThis save can't be read, so it can't be restored.";
            OpenPopup(Mode.Menu, text, new[] { "Restore", "Cancel" }, new[] { canRestore, true }, canRestore ? 0 : 1);
        }

        private void TickPick(int dx, int dy, bool confirm, bool cancel, int click)
        {
            if (cancel)
            {
                MelonLogger.Msg("save manager: " + Verb(false) + " cancelled");
                LeavePick();
                return;
            }
            if (ChangePage(dx, click, false)) _cursor = FirstTarget();
            if (click >= 0 && click < Rows) { _cursor = click; confirm = true; }
            if (dy != 0) _cursor = (_cursor + dy + Rows) % Rows;
            if (!confirm || !Loaded) return;
            if (!IsTarget(_cursor))
            {
                MelonLogger.Msg("save manager: " + SaveFolder.CardLabel(_page + 1) + " " + SaveFolder.SlotName(_cursor) + " can't take this save");
                return;
            }
            AskToConfirm(_page + 1, _cursor);
        }

        // Back from choosing a slot: to the save (or kept save) that was being handled.
        private void LeavePick()
        {
            _mode = Mode.Browse;
            if (_action == Action.Restore)
            {
                _page = DeletedPage;
                StartReading();
                _cursor = Math.Max(0, _deleted.FindIndex(x => x.Path == _srcBackup.Path));
            }
            else
            {
                if (_page != _srcBank - 1) { _page = _srcBank - 1; StartReading(); }
                _cursor = _srcSlot;
            }
            KeepCursorVisible();
        }

        private void AskToConfirm(int bank, int slot)
        {
            _confirmFromPick = _mode == Mode.Pick;
            _dstBank = bank;
            _dstSlot = slot;
            string who = _srcInfo != null && _srcInfo.Readable ? _srcInfo.Hero + " Lv " + _srcInfo.Level + " " : "";
            string from = _action == Action.Restore
                ? "(kept " + _srcBackup.When.ToString("yyyy-MM-dd HH:mm") + ")"
                : "(" + SaveFolder.CardLabel(_srcBank) + ", " + SaveFolder.SlotName(_srcSlot) + ")";
            MelonLogger.Msg("save manager: " + Verb(false) + " target " + SaveFolder.CardLabel(bank) + " " + SaveFolder.SlotName(slot));
            OpenPopup(Mode.Confirm, Verb(true) + " " + who + from + "\nto " + SaveFolder.CardLabel(bank) + ", " + SaveFolder.SlotName(slot) + "?",
                new[] { "Yes, " + Verb(false), "No" }, new[] { true, true }, 1);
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
                if (!chosen || item == "Cancel") { _mode = Mode.Browse; return; }
                if (item == "Delete")
                {
                    _action = Action.Delete;
                    _confirmFromPick = false;
                    MelonLogger.Msg("save manager: delete " + SaveFolder.CardLabel(_srcBank) + " " + SaveFolder.SlotName(_srcSlot) + "?");
                    string who = _srcInfo.Readable ? _srcInfo.Hero + " Lv " + _srcInfo.Level + " " : "";
                    OpenPopup(Mode.Confirm,
                        "Delete " + who + "(" + SaveFolder.CardLabel(_srcBank) + ", " + SaveFolder.SlotName(_srcSlot) + ")?\nIt goes to Recently deleted, so it can be restored.",
                        new[] { "Yes, delete", "No" }, new[] { true, true }, 1);
                    return;
                }
                _action = item == "Copy" ? Action.Copy : item == "Move" ? Action.Move : Action.Restore;
                if (_action == Action.Restore)
                {
                    BackupEntry e = _srcBackup;
                    if (!System.IO.File.Exists(SaveFolder.SlotFile(e.Bank, e.Slot)))
                    {
                        AskToConfirm(e.Bank, e.Slot); // its own slot is free: put it straight back
                        return;
                    }
                    if (e.Slot == 3)
                    {
                        ShowMessage("The quick save slot on " + SaveFolder.CardLabel(e.Bank) + " is in use, so this quick save can't go back yet.");
                        return;
                    }
                    MelonLogger.Msg("save manager: " + SaveFolder.CardLabel(e.Bank) + " " + SaveFolder.SlotName(e.Slot) + " is in use; choosing another slot");
                    _page = e.Bank - 1;
                    StartReading();
                }
                else
                {
                    MelonLogger.Msg("save manager: " + Verb(false) + " from " + SaveFolder.CardLabel(_srcBank) + " " + SaveFolder.SlotName(_srcSlot) + "; choosing a target");
                }
                _mode = Mode.Pick;
                _cursor = FirstTarget();
                return;
            }
            if (was == Mode.Confirm)
            {
                if (!chosen || !item.StartsWith("Yes"))
                {
                    MelonLogger.Msg("save manager: " + Verb(false) + " not confirmed");
                    _mode = _confirmFromPick ? Mode.Pick : Mode.Browse;
                    return;
                }
                Run();
            }
        }

        private void Run()
        {
            string problem;
            string done;
            string where = SaveFolder.CardLabel(_dstBank) + ", " + SaveFolder.SlotName(_dstSlot);
            switch (_action)
            {
                case Action.Delete:
                    problem = FileOps.Delete(_srcBank, _srcSlot);
                    StartReading();
                    ShowMessage(problem ?? "Deleted. You can restore it from Recently deleted.");
                    return;
                case Action.Move:
                    problem = FileOps.Move(_srcBank, _srcSlot, _dstBank, _dstSlot);
                    done = "Moved to " + where + ". The original is kept in Recently deleted.";
                    break;
                case Action.Restore:
                    problem = FileOps.Restore(_srcBackup.Path, _srcBackup.Slot, _dstBank, _dstSlot);
                    done = "Restored to " + where + ".";
                    break;
                default:
                    problem = FileOps.Copy(_srcBank, _srcSlot, _dstBank, _dstSlot);
                    done = "Copied to " + where + ".";
                    break;
            }
            _page = _dstBank - 1;
            StartReading();
            _cursor = _dstSlot;
            ShowMessage(problem ?? done);
        }

        // Left/right or a tap on a tab. Returns true when the page changed. The Deleted page is only offered while browsing.
        private bool ChangePage(int dx, int click, bool allowDeleted)
        {
            int pages = allowDeleted ? Pages : SaveFolder.Banks;
            int target = _page;
            if (click >= BankClickBase && click < BankClickBase + SaveFolder.Banks) target = click - BankClickBase;
            else if (click == DeletedTabClick && allowDeleted) target = OnDeletedPage ? Math.Max(0, ToolkitUi.CurrentBank() - 1) : DeletedPage;
            else if (dx != 0) target = (_page + dx + pages * 4) % pages;
            if (target == _page) return false;
            _page = target;
            MelonLogger.Msg("save manager: " + (OnDeletedPage ? "deleted page" : SaveFolder.CardLabel(_page + 1)));
            StartReading();
            return true;
        }

        private void KeepCursorVisible()
        {
            if (!OnDeletedPage) { _scroll = 0; return; }
            if (_cursor < _scroll) _scroll = _cursor;
            if (_cursor >= _scroll + Rows) _scroll = _cursor - Rows + 1;
            _scroll = Mathf.Clamp(_scroll, 0, Math.Max(0, _deleted.Count - Rows));
        }

        // Where the save being handled may go: an empty Slot 1-3. (A kept quick save only goes back to its own slot,
        // which is handled before choosing.)
        private bool IsTarget(int row)
        {
            return !OnDeletedPage && row < Copyable && _rows[row] != null && !_rows[row].Exists;
        }

        private int FirstTarget()
        {
            for (int i = 0; i < Copyable; i++)
            {
                if (IsTarget(i)) return i;
            }
            return 0;
        }

        private string Verb(bool capital)
        {
            string v = _action == Action.Move ? "move" : _action == Action.Restore ? "restore" : _action == Action.Delete ? "delete" : "copy";
            return capital ? char.ToUpper(v[0]) + v.Substring(1) : v;
        }

        private void OpenPopup(Mode mode, string text, string[] items, bool[] enabled, int cursor)
        {
            _mode = mode;
            _popTextValue = text;
            _popItems = items;
            _popEnabled = enabled;
            _popCursor = cursor;
        }

        private void ShowMessage(string text)
        {
            MelonLogger.Msg("save manager: message: " + text);
            OpenPopup(Mode.Message, text, new[] { "OK" }, new[] { true }, 0);
        }

        private static string Describe(SaveInfo info, string where)
        {
            if (info == null || !info.Readable) return where;
            return where + "\n" + info.Hero + "   Lv " + info.Level + "   " + info.PlayTime;
        }

        // ---- drawing ----

        private void DrawInner(object skin)
        {
            EnsureStyles(skin);
            bool popup = _mode == Mode.Menu || _mode == Mode.Confirm || _mode == Mode.Message;
            bool picking = _mode == Mode.Pick;
            ToolkitUi.DrawTexture(skin, new Rect(PanelX, PanelY, PanelW, PanelH), ToolkitUi.Texture(skin, "Panel"));
            string title = picking ? Verb(false).ToUpper() + " TO WHICH SLOT?" : OnDeletedPage ? "RECENTLY DELETED" : "SAVE MANAGER";
            GUI.Label(new Rect(PanelX, PanelY + 14f, PanelW, 32f), title, ToolkitUi.Style(skin, "Title"));
            // The game's own four memory card tabs, full width, exactly as on its Save and Load screens.
            ToolkitUi.DrawBankSelector(skin, _clicks, RowX, PanelY + 56f, RowW, OnDeletedPage ? -1 : _page, !popup);

            Texture2D cell = ToolkitUi.Texture(skin, "Cell");
            Texture2D focusCell = ToolkitUi.Texture(skin, "CellFocus");
            if (OnDeletedPage)
            {
                if (_deleted.Count == 0)
                    ToolkitUi.DrawLabel(new Rect(RowX + 18f, RowTop + 8f, RowW - 36f, 32f), "Nothing has been deleted yet.", _leftOff, true);
                for (int i = 0; i < Rows && _scroll + i < _deleted.Count; i++)
                {
                    Rect r = new Rect(RowX, RowTop + i * RowStep, RowW, RowH);
                    if (!popup) ToolkitUi.AddClick(_clicks, r, i);
                    bool focus = !popup && _scroll + i == _cursor;
                    ToolkitUi.DrawTexture(skin, r, focus ? focusCell : cell);
                    DrawBackupRow(r, _deleted[_scroll + i], focus);
                }
            }
            else
            {
                for (int i = 0; i < Rows; i++)
                {
                    Rect r = new Rect(RowX, RowTop + i * RowStep, RowW, RowH);
                    if (!popup) ToolkitUi.AddClick(_clicks, r, i);
                    bool focus = !popup && i == _cursor;
                    ToolkitUi.DrawTexture(skin, r, focus ? focusCell : cell);
                    DrawRow(r, i, focus);
                }
            }
            DrawDeletedButton(skin, popup, picking);
            if (popup) DrawPopup(skin);
        }

        // Under the rows: the way to Recently deleted (and back). While choosing a slot it says what to do instead.
        private void DrawDeletedButton(object skin, bool popup, bool picking)
        {
            Rect b = new Rect(RowX, ButtonY, RowW, ButtonH);
            if (picking)
            {
                GUI.Label(b, "Choose an empty slot on any memory card.     Back: cancel", ToolkitUi.Style(skin, "Hint"));
                return;
            }
            string label = OnDeletedPage
                ? (_deleted.Count > Rows ? (_scroll + 1) + "-" + Math.Min(_scroll + Rows, _deleted.Count) + " of " + _deleted.Count + "     " : "") + "Back to memory cards"
                : "Recently deleted (" + _keptCount + ")";
            if (!popup) ToolkitUi.AddClick(_clicks, b, DeletedTabClick);
            ToolkitUi.DrawTexture(skin, b, ToolkitUi.Texture(skin, OnDeletedPage ? "CellFocus" : "Cell"));
            GUI.Label(b, label, OnDeletedPage ? _tabDark : _tab);
        }

        // A memory card row, laid out and worded like the game's Save screen (SaveScreen.Draw).
        private void DrawRow(Rect r, int slot, bool focus)
        {
            SaveInfo info = _rows[slot];
            string[] text = _text[slot];
            bool picking = _mode == Mode.Pick;
            bool isSource = picking && _action != Action.Restore && _page + 1 == _srcBank && slot == _srcSlot;
            bool dim = picking ? !IsTarget(slot) : (info != null && !info.Exists);
            GUIStyle left = dim ? _leftOff : focus ? _leftDark : _left;
            GUIStyle right = dim ? _rightOff : focus ? _rightDark : _right;

            string title = ToolkitUi.SlotTitle(_page, slot);
            if (slot == Rows - 1) title += "  " + ToolkitUi.Loc("(read-only)");
            if (isSource) title += _action == Action.Move ? "   (moving this)" : "   (copying this)";
            else if (info != null && info.Readable && info.Cleared) title += "   (Cleared)";
            string line1 = text == null ? "Reading..." : text[0];
            string line2 = text == null ? "" : text[1];
            string place = text == null ? "" : text[2];
            if (picking && IsTarget(slot)) line1 = "Empty: " + Verb(false) + " here";
            DrawLines(r, title, place, line1, line2, left, right);
        }

        private void DrawBackupRow(Rect r, BackupEntry e, bool focus)
        {
            GUIStyle left = focus ? _leftDark : _left;
            GUIStyle right = focus ? _rightDark : _right;
            string title = ToolkitUi.SlotTitle(e.Bank - 1, e.Slot);
            string line1 = e.Text == null ? "Reading..." : e.Text[0];
            string place = e.Text == null ? "" : e.Text[2];
            string line2 = e.Reason + " " + e.When.ToString("yyyy-MM-dd HH:mm") + (e.Restored ? "  (restored)" : "");
            DrawLines(r, title, place, line1, line2, left, right);
        }

        // The four labels of a row at the game's own positions.
        private static void DrawLines(Rect r, string title, string place, string line1, string line2, GUIStyle left, GUIStyle right)
        {
            ToolkitUi.DrawLabel(new Rect(r.x + 18f, r.y + 4f, r.width * 0.54f, 32f), title, left, true);
            ToolkitUi.DrawLabel(new Rect(r.x + r.width * 0.56f, r.y + 4f, r.width * 0.44f - 18f, 32f), place, left, false);
            ToolkitUi.DrawLabel(new Rect(r.x + 18f, r.y + 36f, r.width * 0.55f - 18f, 32f), line1, left, true);
            ToolkitUi.DrawLabel(new Rect(r.x + r.width * 0.56f, r.y + 36f, r.width * 0.44f - 18f, 32f), line2, right, false);
        }

        // A dialog in the middle of the screen with big, easy-to-read choices.
        private void DrawPopup(object skin)
        {
            // Measure the wrapped text so long messages never run into the buttons.
            float textH = _popText.CalcHeight(new GUIContent(_popTextValue), PopW - 60f) + 16f;
            float h = 40f + textH + _popItems.Length * PopItemStep + 16f;
            float x = (1280f - PopW) / 2f;
            float y = (720f - h) / 2f;
            Texture2D dim = ToolkitUi.Texture(skin, "Dim");
            if (dim != null) ToolkitUi.DrawTexture(skin, new Rect(-200f, -200f, 1680f, 1120f), dim);
            ToolkitUi.DrawTexture(skin, new Rect(x, y, PopW, h), ToolkitUi.Texture(skin, "Panel"));
            GUI.Label(new Rect(x + 30f, y + 28f, PopW - 60f, textH), _popTextValue, _popText);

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
            _tab = Sized(ToolkitUi.Style(skin, "TextLeft"), 16, TextAnchor.MiddleCenter);
            _tabDark = Sized(ToolkitUi.Style(skin, "TextLeftDark"), 16, TextAnchor.MiddleCenter);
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
