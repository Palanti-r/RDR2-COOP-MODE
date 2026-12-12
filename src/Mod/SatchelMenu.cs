using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using RDR2.Native;
using RDR2Coop.Net;
using Keys = System.Windows.Forms.Keys;

namespace RDR2Coop.Mod
{
    // A native-styled co-op satchel overlay, not a replacement or patch of the
    // Story Mode inventory app. All inventory mutation stays in ItemGifts.
    sealed class SatchelMenu
    {
        public sealed class Entry
        {
            public readonly string Label;
            public readonly Action Act;
            public readonly int Item, Count;
            public Entry(string label, Action act, int item = -1, int count = 0)
            { Label = label; Act = act; Item = item; Count = count; }
        }

        const float X = 110f, Y = 56f, W = 1060f, H = 608f;
        const string Icons = "inventory_items";
        static readonly string[] Categories = { "All", "Provisions", "Tonics", "Ammo" };
        static readonly Color Ink = Color.FromArgb(248, 8, 7, 6), Back = Color.FromArgb(238, 10, 9, 8),
            Cream = Color.FromArgb(255, 237, 233, 223), Dim = Color.FromArgb(255, 148, 143, 134),
            Red = Color.FromArgb(255, 176, 26, 24), Rule = Color.FromArgb(255, 79, 75, 69),
            Tile = Color.FromArgb(185, 36, 33, 30), Selected = Color.FromArgb(210, 80, 46, 37),
            IconColor = Color.FromArgb(255, 235, 230, 219);

        readonly string _title, _detail, _hint;
        readonly List<Entry> _all;
        List<Entry> _rows;
        readonly Func<bool> _canOpen;
        readonly Action _back;
        readonly bool _grid, _cash;
        readonly int _item, _count;
        readonly Func<int> _cashBalance;
        readonly Action<int> _cashConfirm;
        int _cashAmount, _liveBalance;
        readonly Func<int> _itemBalance;
        readonly Action<int> _itemConfirm;
        int _quantity, _liveOwned;
        bool ItemSelector => _itemConfirm != null;
        int _category, _selected;
        bool CashSelector => _cashConfirm != null;
        bool _shown;

        public SatchelMenu(string title, List<Entry> rows, Func<bool> canOpen, bool grid,
                           int item, int count, string detail, string hint, Action back, bool cash = false,
                           Func<int> cashBalance = null, Action<int> cashConfirm = null,
                           int initialCash = MoneyTransferAmounts.StepCents,
                           Func<int> itemBalance = null, Action<int> itemConfirm = null, int initialQuantity = 1)
        {
            _title = title; _all = rows; _canOpen = canOpen; _grid = grid;
            _item = item; _count = count; _detail = detail; _hint = hint; _back = back; _cash = cash;
            _cashBalance = cashBalance; _cashConfirm = cashConfirm;
            _cashAmount = initialCash;
            _itemBalance = itemBalance; _itemConfirm = itemConfirm; _quantity = initialQuantity;
            RefreshCash();
            RefreshQuantity();
            Filter();
        }

        void Filter()
        {
            _rows = _grid ? _all.Where(r => SatchelLayout.InCategory(r.Item, _category)).ToList() : _all;
            _selected = _rows.Count == 0 ? -1 : 0;
        }

        void Category(int by)
        {
            if (!_grid) return;
            _category = (_category + by + SatchelLayout.Categories) % SatchelLayout.Categories;
            Filter();
        }

        void RefreshCash()
        {
            if (!CashSelector) return;
            _liveBalance = Math.Max(0, _cashBalance());
            _cashAmount = MoneyTransferAmounts.ClampSelection(_cashAmount, _liveBalance);
        }

        void RefreshQuantity()
        {
            if (!ItemSelector) return;
            _liveOwned = Math.Max(0, _itemBalance());
            _quantity = SatchelLayout.ClampQuantity(_quantity, _liveOwned);
        }

        void Move(int dx, int dy)
        {
            if (ItemSelector)
            {
                if (dx == 0) return;
                RefreshQuantity();
                _quantity = SatchelLayout.StepQuantity(_quantity, _liveOwned, dx);
                return;
            }
            if (CashSelector)
            {
                RefreshCash();
                _cashAmount = MoneyTransferAmounts.Step(_cashAmount, _liveBalance, dx);
                return;
            }
            _selected = SatchelLayout.Move(_selected, _rows.Count, dx, dy, _grid);
        }

        void Confirm()
        {
            if (ItemSelector)
            {
                int previous = _quantity;
                RefreshQuantity();
                if (previous != _quantity || !SatchelLayout.ValidQuantity(_quantity, _liveOwned)) return;
                int count = _quantity;
                PickList.Close();
                if (_canOpen()) _itemConfirm(count);
                return;
            }
            if (CashSelector)
            {
                int previous = _cashAmount;
                RefreshCash();
                if (previous != _cashAmount || !MoneyTransferAmounts.ValidSelection(_cashAmount, _liveBalance)) return;
                int cents = _cashAmount;
                PickList.Close();
                if (_canOpen()) _cashConfirm(cents);
                return;
            }
            if (_selected < 0 || _selected >= _rows.Count || _rows[_selected].Act == null) return;
            Action act = _rows[_selected].Act;
            PickList.Close();
            if (_canOpen()) act();
        }

        void BackOut()
        {
            PickList.Close();
            if (_canOpen()) _back?.Invoke();
        }

        public void OnKey(Keys key)
        {
            if (!_canOpen()) { PickList.Close(); return; }
            // Ignore the key edge that opened this page.
            if (!_shown) return;
            switch (key)
            {
                case Keys.Up: Move(0, -1); break;
                case Keys.Down: Move(0, 1); break;
                case Keys.Left: Move(-1, 0); break;
                case Keys.Right: Move(1, 0); break;
                case Keys.Q: if (ItemSelector) Move(-1, 0); else Category(-1); break;
                case Keys.E: if (ItemSelector) Move(1, 0); else Category(1); break;
                case Keys.Enter: Confirm(); break;
                case Keys.Escape: BackOut(); break;
            }
        }

        static bool Pressed(uint control) => PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0, control);

        public void Tick()
        {
            if (!_canOpen()) { PickList.Close(); return; }
            PAD.DISABLE_ALL_CONTROL_ACTIONS(0);
            bool keyboard = PAD.IS_USING_KEYBOARD_AND_MOUSE(0);
            // The documented INPUT_FRONTEND controls (femga RDR3 controls).
            // Keyboard uses the existing KeyDown path; don't count it twice.
            if (_shown && !keyboard)
            {
                if (Pressed(0x156F7119u)) { BackOut(); return; }
                if (Pressed(0xC7B5340Au)) { Confirm(); return; }
                if (Pressed(0x6319DB71u)) Move(0, -1);
                if (Pressed(0x05CA7C52u)) Move(0, 1);
                if (Pressed(0xA65EBAB4u)) Move(-1, 0);
                if (Pressed(0xDEB34313u)) Move(1, 0);
                if (Pressed(0xE885EF16u)) Category(-1);
                if (Pressed(0x17BEC168u)) Category(1);
            }
            _shown = true;
            RefreshCash();
            RefreshQuantity();
            Draw(keyboard);
        }

        static void Line(float x, float y, float w) => Ui.Box(x, y, w, 1f, Rule);
        static void Text(string s, float x, float y, float scale, Color c, string font = Ui.BodyFont)
            => Ui.TextAt(s, x, y, scale, c, font);
        static string Clip(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n - 3) + "...";
        static void Border(float x, float y, float w, float h, Color c)
        {
            Ui.Box(x, y, w, 2f, c); Ui.Box(x, y + h - 2f, w, 2f, c);
            Ui.Box(x, y, 2f, h, c); Ui.Box(x + w - 2f, y, 2f, h, c);
        }

        static void ItemIcon(int item, float x, float y, float size, bool ready)
        {
            if (ready && ItemGift.Valid(item, 1))
                Ui.SpriteLoaded(Icons, ItemGift.Icon(item), x, y, size, size, IconColor);
        }

        void Draw(bool keyboard)
        {
            Ui.Centered(true);
            try
            {
                if (!Ui.Sprite("pausemenu_textures", "menu_ink_large1", X - 24f, Y - 16f, W + 48f, H + 32f, Ink))
                    Ui.Box(X, Y, W, H, Back);
                Text("CO-OP", X + 30f, Y + 10f, 0.32f, Dim, Ui.TitleFont);
                Text(_title, X + 30f, Y + 31f, 0.66f, Cream, Ui.TitleFont);
                if (_grid)
                    MenuTabStrip.Draw(Categories, _category, X + W - 30f, Y + 24f,
                        keyboard ? "Q" : "LB", keyboard ? "E" : "RB");
                Line(X + 30f, Y + 91f, W - 60f);
                bool icons = Ui.SpriteReady(Icons);
                if (ItemSelector) DrawItemSelector(keyboard);
                else if (CashSelector) DrawCashSelector();
                else if (_grid) DrawGrid(icons);
                else DrawList(icons);
                DrawDetails(icons);
                float footer = Y + H - 65f;
                Line(X + 30f, footer, W - 60f);
                Text(Clip(_hint, 105), X + 30f, footer + 8f, 0.31f, Dim);
                string controls = keyboard ? (_grid ? "Arrows: select    ENTER: confirm    ESC: back" :
                    "Up / Down: select    ENTER: confirm    ESC: back")
                    : "D-pad: select    A: confirm    B: back";
                if (CashSelector) controls = keyboard
                    ? "LEFT / RIGHT: -$1 / +$1    ENTER: review    ESC: back"
                    : "D-pad left / right: -$1 / +$1    A: review    B: back";
                if (ItemSelector) controls = keyboard
                    ? "Q / E or LEFT / RIGHT: -1 / +1    ENTER: review    ESC: back"
                    : "D-pad left / right: -1 / +1    A: review    B: back";
                Text(controls, X + 30f, footer + 34f, 0.30f, Cream);
            }
            finally { Ui.Centered(false); }
        }

        void DrawItemSelector(bool keyboard)
        {
            float x = X + 30f, y = Y + 117f;
            int limit = SatchelLayout.QuantityLimit(_liveOwned);
            Text("TO: " + Clip(_detail, 42), x, y, 0.39f, Cream, Ui.TitleFont);
            Text("TRANSFER AMOUNT", x, y + 58f, 0.31f, Dim);
            TransferAmountPanel.Draw(x, y + 92f, 606f, keyboard, "x" + _quantity, "-1", "+1",
                _quantity > 1, _quantity < limit, limit, _quantity, ItemGift.MaxQuantity, null);
            Text(limit > 0 ? "Maximum: " + limit : "Item no longer available.",
                x, y + 182f, 0.32f, Dim);
            Text("AFTER TRANSFER", x, y + 238f, 0.31f, Dim);
            Text("x" + Math.Max(0, _liveOwned - _quantity), x, y + 266f, 0.48f, Cream, Ui.TitleFont);
        }

        void DrawCashSelector()
        {
            float x = X + 30f, y = Y + 117f;
            int max = MoneyTransferAmounts.SelectorLimit(_liveBalance);
            Text("TRANSFER AMOUNT", x, y, 0.42f, Cream, Ui.TitleFont);
            float top = y + 50f;
            Ui.Box(x, top, 606f, 100f, Tile);
            Border(x, top, 606f, 100f, Rule);
            bool less = _cashAmount > MoneyTransferAmounts.StepCents;
            bool more = _cashAmount < max;
            Ui.Box(x + 8f, top + 8f, 100f, 84f, less ? Selected : Tile);
            Ui.Box(x + 498f, top + 8f, 100f, 84f, more ? Selected : Tile);
            Text("<", x + 39f, top + 8f, 0.72f, less ? Cream : Dim, Ui.TitleFont);
            Text(">", x + 531f, top + 8f, 0.72f, more ? Cream : Dim, Ui.TitleFont);
            Text("-$1", x + 33f, top + 58f, 0.32f, less ? Cream : Dim);
            Text("+$1", x + 522f, top + 58f, 0.32f, more ? Cream : Dim);
            string amount = Money.Dollars(_cashAmount);
            Text(amount, x + 303f - amount.Length * 10f, top + 20f, 0.77f, Cream, Ui.TitleFont);
            Text("YOUR CASH", x, y + 181f, 0.34f, Dim);
            Text(Money.Dollars(_liveBalance), x + 340f, y + 177f, 0.44f, Cream);
            Line(x, y + 221f, 606f);
            Text("REMAINING AFTER TRANSFER", x, y + 239f, 0.34f, Dim);
            Text(Money.Dollars(_liveBalance - _cashAmount), x + 340f, y + 235f, 0.44f, Cream);
            Text(max > 0 ? "Maximum: " + Money.Dollars(max) : "You need at least $1 to transfer.",
                x, y + 297f, 0.32f, Dim);
        }

        void DrawGrid(bool icons)
        {
            if (_rows.Count == 0)
                Text("No supported items in this category.", X + 30f, Y + 117f, 0.36f, Dim);
            const float size = 114f, height = 136f, gap = 9f;
            int first = SatchelLayout.FirstVisible(_selected, _rows.Count);
            int end = Math.Min(first + SatchelLayout.VisibleItems, _rows.Count);
            if (_rows.Count > SatchelLayout.VisibleItems)
                Text($"{first + 1}-{end} of {_rows.Count}", X + 30f, Y + 92f, 0.26f, Dim);
            for (int i = first; i < end; i++)
            {
                var r = _rows[i];
                float x = X + 30f + (i % SatchelLayout.Columns) * (size + gap);
                float y = Y + 117f + ((i - first) / SatchelLayout.Columns) * (height + gap);
                bool selected = i == _selected;
                Ui.Box(x, y, size, height, selected ? Selected : Tile);
                Border(x, y, size, height, selected ? Red : Rule);
                ItemIcon(r.Item, x + 17f, y + 7f, 80f, icons);
                Text("x" + r.Count, x + 6f, y + 3f, 0.28f, Cream);
                float ly = y + 94f;
                foreach (string line in Ui.Wrap(r.Label, 16).Take(2))
                { Text(line, x + 6f, ly, 0.25f, Cream); ly += 17f; }
            }
        }

        void DrawList(bool icons)
        {
            const int maxRows = 8;
            int first = Math.Max(0, Math.Min(_selected - maxRows / 2, _rows.Count - maxRows));
            for (int i = first; i < Math.Min(first + maxRows, _rows.Count); i++)
            {
                var r = _rows[i];
                float x = X + 30f, y = Y + 117f + (i - first) * 47f;
                bool selected = i == _selected;
                Ui.Box(x, y, 606f, 42f, selected ? Selected : Tile);
                if (selected) Ui.Box(x, y, 3f, 42f, Red);
                if (r.Item >= 0) ItemIcon(r.Item, x + 8f, y + 3f, 36f, icons);
                Text(Clip(r.Label, 65), x + (r.Item >= 0 ? 53f : 15f), y + 8f, 0.35f, r.Act == null ? Dim : Cream);
            }
        }

        void DrawDetails(bool icons)
        {
            float x = X + 680f, y = Y + 111f;
            Ui.Box(x - 15f, y, 1f, H - 190f, Rule);
            Entry selected = _selected >= 0 && _selected < _rows.Count ? _rows[_selected] : null;
            int item = _item >= 0 ? _item : selected?.Item ?? -1;
            int count = ItemSelector ? _liveOwned : _item >= 0 ? _count : selected?.Count ?? 0;
            if (_cash)
            {
                if (icons) Ui.SpriteLoaded(Icons, "money_billstack", x + 84f, y + 4f, 142f, 142f, IconColor);
                y += 154f;
                Text("CASH TRANSFER", x, y, 0.48f, Cream, Ui.TitleFont);
                y += 39f;
            }
            else if (ItemGift.Valid(item, 1))
            {
                ItemIcon(item, x + 84f, y + 4f, 142f, icons);
                y += 154f;
                foreach (string line in Ui.Wrap(ItemGift.Names[item], 25))
                { Text(line, x, y, 0.48f, Cream, Ui.TitleFont); y += 29f; }
                Text((_grid || ItemSelector ? "OWNED: " : "QUANTITY: ") + count, x, y + 8f, 0.34f, Cream);
                y += 48f;
            }
            foreach (string line in Ui.Wrap(ItemSelector ? "No items are removed before the partner accepts." : _detail ?? "", 36).Take(_cash ? 7 : 4))
            { Text(line, x, y, 0.32f, Dim); y += 22f; }
        }
    }
}
