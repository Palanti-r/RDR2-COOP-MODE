using System;
using System.Collections.Generic;
using System.Drawing;
using RDR2.Native;
using RDR2Coop.Net;
using Keys = System.Windows.Forms.Keys;

namespace RDR2Coop.Mod
{
    // GUI only. ServerBrowser owns the frame and input; MoneyGifts owns all
    // transaction validation, inventory mutations, notices and settlement.
    sealed class MoneyTransferMenu
    {
        enum Page { Partner, Amount, Review }
        readonly IList<(byte id, string name)> _peers;
        readonly Func<bool> _ready;
        readonly Func<byte, bool> _available;
        readonly Func<int> _balance;
        readonly Action<byte, string, int> _send;
        Page _page;
        int _selected, _amount = MoneyTransferAmounts.StepCents, _reviewRow;
        bool _shown, _keyboard = true;
        static readonly Color Cream = Color.FromArgb(255, 237, 233, 223),
            Dim = Color.FromArgb(255, 148, 143, 134), Red = Color.FromArgb(255, 176, 26, 24),
            Rule = Color.FromArgb(255, 79, 75, 69), Chosen = Color.FromArgb(200, 58, 55, 50);

        public MoneyTransferMenu(IList<(byte id, string name)> peers, Func<bool> ready,
                                 Func<byte, bool> available, Func<int> balance,
                                 Action<byte, string, int> send)
        { _peers = peers; _ready = ready; _available = available; _balance = balance; _send = send; }

        bool Ready => _ready() && _peers.Count > 0;
        bool PartnerReady => Ready && _available(_peers[_selected].id);

        public bool OnKey(Keys key)
        {
            if (!Ready) return false;
            if (!_shown) return true;
            int cash = _balance();
            switch (key)
            {
                case Keys.Escape:
                    if (_page == Page.Review) { _page = Page.Amount; return true; }
                    if (_page == Page.Amount) { _page = Page.Partner; return true; }
                    return false;
                case Keys.Up:
                case Keys.Down:
                    int by = key == Keys.Up ? -1 : 1;
                    if (_page == Page.Partner) _selected = Math.Max(0, Math.Min(_peers.Count - 1, _selected + by));
                    if (_page == Page.Review) _reviewRow = Math.Max(0, Math.Min(1, _reviewRow + by));
                    return true;
                case Keys.Left:
                case Keys.Q:
                case Keys.Right:
                case Keys.E:
                    if (_page == Page.Amount)
                        _amount = MoneyTransferAmounts.Step(_amount, cash, key == Keys.Left || key == Keys.Q ? -1 : 1);
                    return true;
                case Keys.Enter:
                    if (!PartnerReady) { _page = Page.Partner; return true; }
                    if (_page == Page.Partner)
                    {
                        if (MoneyTransferAmounts.SelectorLimit(cash) == 0) return true;
                        _amount = MoneyTransferAmounts.ClampSelection(MoneyTransferAmounts.StepCents, cash);
                        _page = Page.Amount;
                        return true;
                    }
                    if (_page == Page.Amount)
                    {
                        int previous = _amount;
                        _amount = MoneyTransferAmounts.ClampSelection(_amount, cash);
                        if (_amount != previous || !MoneyTransferAmounts.ValidSelection(_amount, cash)) return true;
                        _reviewRow = 0;
                        _page = Page.Review;
                        return true;
                    }
                    if (_reviewRow == 1) { _page = Page.Amount; return true; }
                    if (!MoneyTransferAmounts.ValidSelection(_amount, cash)) { _page = Page.Amount; return true; }
                    var peer = _peers[_selected];
                    _send(peer.id, peer.name, _amount);
                    return false;
            }
            return true;
        }

        static bool Pressed(uint control) => PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0, control);

        public bool Tick()
        {
            if (!Ready) return false;
            PAD.DISABLE_ALL_CONTROL_ACTIONS(0);
            _keyboard = PAD.IS_USING_KEYBOARD_AND_MOUSE(0);
            if (_shown && !_keyboard)
            {
                if (Pressed(0x156F7119u)) return OnKey(Keys.Escape);
                if (Pressed(0xC7B5340Au)) return OnKey(Keys.Enter);
                if (Pressed(0x6319DB71u)) OnKey(Keys.Up);
                if (Pressed(0x05CA7C52u)) OnKey(Keys.Down);
                if (Pressed(0xA65EBAB4u)) OnKey(Keys.Left);
                if (Pressed(0xDEB34313u)) OnKey(Keys.Right);
            }
            if (_page == Page.Amount)
                _amount = MoneyTransferAmounts.ClampSelection(_amount, _balance());
            if (_page != Page.Partner && !PartnerReady) _page = Page.Partner;
            _shown = true;
            return true;
        }

        static void Text(string s, float x, float y, float scale, Color c, string font = Ui.BodyFont)
            => Ui.TextAt(s, x, y, scale, c, font);
        static void Line(float x, float y, float w) => Ui.Box(x, y, w, 1f, Rule);
        static string Clip(string s, int max) => s.Length > max ? s.Substring(0, max - 3) + "..." : s;

        static void Row(string s, float x, float y, float w, bool selected, bool enabled = true)
        {
            if (selected)
            {
                Ui.Box(x, y - 4f, w, 32f, Chosen);
                Ui.Box(x, y - 4f, 3f, 32f, Red);
            }
            Text(s, x + 14f, y, 0.36f, enabled ? Cream : Dim);
        }

        public void Draw(float x0, float y0, float width, float height)
        {
            float x = x0 + 30f, y = y0 + 104f, w = width - 60f;
            float left = 560f, dx = x + left + 34f;
            int cash = Math.Max(0, _balance());
            Text("SESSION  /  GIVE MONEY", x, y, 0.42f, Cream, Ui.TitleFont);
            Line(x, y + 34f, w);
            float top = y + 61f;
            Ui.Box(dx - 18f, top, 1f, height - 250f, Rule);
            Text("YOUR CASH", dx, top, 0.31f, Dim);
            Text(Money.Dollars(cash), dx, top + 26f, 0.54f, Cream, Ui.TitleFont);

            if (_page == Page.Partner)
            {
                Text("Choose a partner", x, top, 0.40f, Cream, Ui.TitleFont);
                int first = Math.Max(0, Math.Min(_selected - 4, _peers.Count - 8));
                for (int i = first; i < Math.Min(first + 8, _peers.Count); i++)
                    Row(Clip(_peers[i].name, 40), x, top + 45f + (i - first) * 37f, left,
                        i == _selected, _available(_peers[i].id));
                Text(MoneyTransferAmounts.SelectorLimit(cash) == 0 ? "You need at least $1." :
                    "Select a player in your session.", dx, top + 100f, 0.31f, Dim);
            }
            else
            {
                Text("TO: " + Clip(_peers[_selected].name, 36), x, top, 0.39f, Cream, Ui.TitleFont);
                if (_page == Page.Amount)
                {
                    Text("TRANSFER AMOUNT", x, top + 58f, 0.31f, Dim);
                    float ay = top + 92f;
                    int limit = MoneyTransferAmounts.SelectorLimit(cash);
                    var links = MoneyTransferAmounts.Links(_amount, cash);
                    TransferAmountPanel.Draw(x, ay, left, _keyboard, Money.Dollars(_amount), "-$1", "+$1",
                        _amount > MoneyTransferAmounts.StepCents, _amount < limit, links.count, links.filled,
                        MoneyTransferAmounts.LinksPerPage,
                        links.start > 0 ? Money.Dollars(links.start * MoneyTransferAmounts.StepCents) + " +" : null);
                    Text("Maximum: " + Money.Dollars(limit), x, ay + 90f, 0.32f, Dim);
                }
                else
                {
                    Text("Confirm transfer", x, top + 55f, 0.40f, Cream, Ui.TitleFont);
                    Row("Send " + Money.Dollars(_amount), x, top + 105f, left, _reviewRow == 0,
                        MoneyTransferAmounts.ValidSelection(_amount, cash));
                    Row("Change amount", x, top + 142f, left, _reviewRow == 1);
                }
                Text("AFTER TRANSFER", dx, top + 100f, 0.31f, Dim);
                Text(Money.Dollars(Math.Max(0, cash - _amount)), dx, top + 126f, 0.48f, Cream, Ui.TitleFont);
                Text("No cash is taken before confirmation.", dx, top + 192f, 0.29f, Dim);
            }

            float footer = y0 + height - 62f;
            Line(x, footer, w);
            string controls = _page == Page.Amount
                ? (_keyboard ? "Q / E or LEFT / RIGHT: -$1 / +$1   ENTER: Review   ESC: Back" : "D-pad left / right: -$1 / +$1   A: Review   B: Back")
                : (_keyboard ? "UP / DOWN: Select   ENTER: Confirm   ESC: Back" : "D-pad: Select   A: Confirm   B: Back");
            Text(controls, x, footer + 11f, 0.32f, Cream);
        }
    }
}
