using System;
using System.Collections.Generic;
using System.Linq;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    // Offer -> acceptance -> debit -> commit -> receipt. Missing receipts
    // are not automatically refunded: the recipient may already have the items.
    sealed class ItemGifts
    {
        sealed class Transfer
        {
            public byte Peer;
            public string Id;
            public int Item, Count, Result = -1;
            public long Created, Sent;
            public bool Accepted, Debited;
        }
        readonly Dictionary<string, Transfer> _incoming = new Dictionary<string, Transfer>();
        Transfer _out;
        const int OfferMs = 20000, CommitMs = 30000, RetryMs = 2000, MaxIncoming = 256;
        long _now;
        Func<byte, bool> _near = _ => false;
        Func<bool> _safe = () => false;
        int _useItem = -1, _useBefore;
        long _useUntil;
        bool _useStarted;
        public void SetRangeCheck(Func<byte, bool> near, Func<bool> safe) { _near = near; _safe = safe; }
        bool Ready(ServerLink link) => link != null && link.State == LinkState.Connected && _safe();
        bool UseBusy => _useItem >= 0;
        bool AcceptedIncoming => _incoming.Values.Any(t => t.Accepted && t.Result == -1 && _now - t.Created <= CommitMs);
        bool Near(ServerLink link, byte id) => link != null && link.State == LinkState.Connected
            && id != link.MyId && link.Roster.Exists(e => e.Id == id) && _near(id);
        static string Plain(string name) => new string((name ?? "").Where(c => !char.IsControl(c) && c != '~' && c != '<' && c != '>').ToArray());
        static void Say(string s) => CoopScript.Say("Co-op: " + s);
        static string Key(byte peer, string id) => peer + ":" + id;
        static string Detail(Transfer t) => t.Count + " x " + ItemGift.Names[t.Item];
        static void Send(ServerLink link, Transfer t, string verb, string suffix = "") =>
            link.SendNotice(t.Peer, NoticeKind.ItemGift, verb + " " + t.Id + suffix);
        public string MenuLabel(ServerLink link) => Ready(link) ? "Satchel - use or transfer items" : null;
        public string ReceiveLabel(ServerLink link) => _incoming.Values.Any(t => !t.Accepted && t.Result == -1 && _now - t.Created < OfferMs && Near(link, t.Peer)) ? "Accept item gift" : null;

        void Screen(ServerLink link, string title, List<SatchelMenu.Entry> rows, bool grid = false,
                    int item = -1, int count = 0, string detail = null, string hint = null, Action back = null)
        {
            PickList.OpenSatchel(new SatchelMenu(title, rows, () => Ready(link),
                grid, item, count, detail, hint, back));
        }

        public void Open(ServerLink link)
        {
            if (!Ready(link)) { Say("Satchel is unavailable in this game state."); return; }
            var rows = new List<SatchelMenu.Entry>();
            for (int i = 0; i < ItemGift.Keys.Length; i++)
            {
                int item = i, owned = SatchelItems.Count(i);
                if (owned > 0) rows.Add(new SatchelMenu.Entry(ItemGift.Names[i], () => ItemActions(link, item), item, owned));
            }
            Screen(link, "SATCHEL", rows, grid: true,
                detail: "Choose an item to use or share, or ammo to transfer.",
                hint: "Stand within 2 metres of a partner to share items or ammo.");
        }

        void ItemActions(ServerLink link, int item)
        {
            if (!Ready(link) || SatchelItems.Count(item) <= 0) { Say("Item no longer available."); return; }
            bool busy = UseBusy || _out != null || AcceptedIncoming;
            bool canTransfer = !busy && link.Roster.Any(p => Near(link, p.Id));
            var rows = new List<SatchelMenu.Entry>();
            if (!ItemGift.IsAmmo(item))
                rows.Add(new SatchelMenu.Entry("Use item (1)", busy ? (Action)null : () => QueueUse(link, item)));
            rows.Add(new SatchelMenu.Entry("Transfer to partner", canTransfer ? (Action)(() => Partners(link, item)) : null));
            rows.Add(new SatchelMenu.Entry("Back to satchel", () => Open(link)));
            string hint = busy ? "Wait for the current item action to finish."
                : canTransfer ? "Select a nearby partner and quantity. They must accept."
                : "Stand within 2 metres of a partner to transfer.";
            Screen(link, "ITEM ACTIONS", rows, item: item, count: SatchelItems.Count(item),
                detail: ItemGift.IsAmmo(item) ? "Share up to 5 units of this ammo type." : "Choose an action for this item.", hint: hint, back: () => Open(link));
        }

        void Partners(ServerLink link, int item)
        {
            if (!Ready(link) || UseBusy || _out != null || AcceptedIncoming || SatchelItems.Count(item) <= 0)
            { Say("Item transfer unavailable."); return; }
            var peers = link.Roster.Where(p => Near(link, p.Id)).ToList();
            if (peers.Count == 0) { Say("Stand within 2 metres of a partner."); return; }
            var rows = peers.Select(p => new SatchelMenu.Entry(Plain(p.Name), () => Select(link, p.Id, item))).ToList();
            Screen(link, "GIVE TO PARTNER", rows, item: item, count: SatchelItems.Count(item),
                detail: "Only partners within 2 metres are listed.", hint: "Choose a recipient.",
                back: () => ItemActions(link, item));
        }

        void QueueUse(ServerLink link, int item)
        {
            if (!Ready(link) || UseBusy || _out != null || AcceptedIncoming || SatchelItems.Count(item) <= 0)
            { Say("Item use is not available right now."); return; }
            // Run once from the game tick, after the menu has closed.
            _useItem = item; _useStarted = false;
        }

        void TickUse(ServerLink link, long now)
        {
            if (!UseBusy) return;
            int item = _useItem;
            if (!_useStarted)
            {
                if (!Ready(link) || _out != null || AcceptedIncoming)
                { _useItem = -1; Say("Item use cancelled."); return; }
                _useBefore = SatchelItems.Count(item);
                _useStarted = true;
                _useUntil = now + 5000;
                try
                {
                    if (!SatchelItems.RequestUse(item)) { _useItem = -1; Say("Item no longer available."); return; }
                    Say("Requested use of " + ItemGift.Names[item] + ".");
                }
                catch (Exception ex)
                {
                    _useItem = -1;
                    CoopScript.Log("satchel use failed: " + ex.Message);
                    Say("Item use could not be confirmed.");
                }
                return;
            }
            // Observe inventory only. Never remove another item or synthesize effects
            // if the game declines/delays the native action.
            if (SatchelItems.Count(item) < _useBefore)
            { _useItem = -1; Say("Inventory count decreased for " + ItemGift.Names[item] + "."); }
            else if (now >= _useUntil)
            { _useItem = -1; Say("Use not confirmed; check your satchel."); }
        }

        void Select(ServerLink link, byte peer, int item, int initialQuantity = 1)
        {
            if (!Ready(link) || UseBusy || _out != null || AcceptedIncoming || !Near(link, peer))
            { Say("Transfer unavailable or partner moved away."); return; }
            int owned = SatchelItems.Count(item);
            int max = SatchelLayout.QuantityLimit(owned);
            if (max < 1) { Say("Item no longer available."); return; }
            // UI-only quantity selector. ReviewOffer and Offer still validate
            // the live inventory, range, role and transaction state.
            PickList.OpenSatchel(new SatchelMenu("GIVE ITEMS", new List<SatchelMenu.Entry>(),
                () => Ready(link) && !UseBusy && _out == null && !AcceptedIncoming && Near(link, peer),
                false, item, owned, Plain(link.NameOf(peer)), "Select the number of items to offer.",
                () => Partners(link, item), itemBalance: () => SatchelItems.Count(item),
                itemConfirm: n => ReviewOffer(link, peer, item, n), initialQuantity: initialQuantity));
        }
        void ReviewOffer(ServerLink link, byte peer, int item, int count)
        {
            if (!Ready(link) || UseBusy || _out != null || AcceptedIncoming || !Near(link, peer)
                || !ItemGift.Valid(item, count) || SatchelItems.Count(item) < count)
            { Say("Item or nearby partner no longer available."); return; }
            var rows = new List<SatchelMenu.Entry>
            {
                new SatchelMenu.Entry("Send offer", () => Offer(link, peer, item, count)),
                new SatchelMenu.Entry("Change quantity", () => Select(link, peer, item, count))
            };
            Screen(link, "CONFIRM TRANSFER", rows, item: item, count: count,
                detail: "Give to " + Plain(link.NameOf(peer)) + ".",
                hint: "Nothing is removed until the partner accepts the offer.",
                back: () => Select(link, peer, item, count));
        }

        void Offer(ServerLink link, byte peer, int item, int count)
        {
            if (!Ready(link) || UseBusy || _out != null || AcceptedIncoming || !Near(link, peer) || !ItemGift.Valid(item, count) || SatchelItems.Count(item) < count)
            { Say("Item or nearby partner no longer available."); return; }
            _out = new Transfer { Peer = peer, Id = Guid.NewGuid().ToString("N"), Item = item, Count = count, Created = _now, Sent = _now };
            OfferPacket(link, _out);
            Say("Offered " + Detail(_out) + "; waiting for acceptance.");
        }
        static void OfferPacket(ServerLink link, Transfer t) => Send(link, t, "offer", " " + t.Item + " " + t.Count);
        public void OpenReceive(ServerLink link)
        {
            var rows = _incoming.Values.Where(t => !t.Accepted && t.Result == -1 && _now - t.Created < OfferMs && Near(link, t.Peer))
                .Select(t => new SatchelMenu.Entry(Plain(link.NameOf(t.Peer)) + ": " + Detail(t),
                    () => Confirm(link, t), t.Item, t.Count)).ToList();
            if (rows.Count == 0) { Say("No nearby item offer."); return; }
            Screen(link, "INCOMING ITEMS", rows, detail: "Choose an offer to review.",
                hint: "The sender must still be nearby.");
        }
        void Confirm(ServerLink link, Transfer t)
        {
            var rows = new List<SatchelMenu.Entry> {
                new SatchelMenu.Entry("Accept", () => {
                    if (UseBusy) { Say("Wait for item use to finish, then accept the offer."); return; }
                    if (t.Result != -1 || t.Accepted || _now - t.Created >= OfferMs || !Near(link, t.Peer)) { Say("Offer expired or partner moved away."); return; }
                    t.Accepted = true; t.Created = _now; Send(link, t, "accept");
                }),
                new SatchelMenu.Entry("Decline", () => { if (!t.Accepted && t.Result == -1) { t.Result = 0; Send(link, t, "decline"); } })
            };
            Screen(link, "ACCEPT ITEM GIFT", rows, item: t.Item, count: t.Count,
                detail: "From " + Plain(link.NameOf(t.Peer)) + ".", hint: "Accept or decline the offer.",
                back: () => OpenReceive(link));
        }
        public void Hear(ServerLink link, byte peer, string text, long now)
        {
            _now = now;
            if (link.State != LinkState.Connected || peer == link.MyId || !link.Roster.Exists(p => p.Id == peer)) return;
            var f = (text ?? "").Split(' ');
            if (f.Length < 2 || !ItemGift.Nonce(f[1])) return;
            string key = Key(peer, f[1]);
            if (f[0] == "offer" && f.Length == 4 && ItemGift.Number(f[2], out int item) && ItemGift.Number(f[3], out int count) && ItemGift.Valid(item, count))
            {
                if (_incoming.TryGetValue(key, out var old))
                {
                    if (old.Item == item && old.Count == count && old.Accepted && old.Result == -1) Send(link, old, "accept");
                    return;
                }
                if (!Near(link, peer) || _incoming.Count >= MaxIncoming || _incoming.Values.Any(t => t.Peer == peer && t.Result == -1 && now - t.Created < OfferMs)) return;
                var offer = new Transfer { Peer = peer, Id = f[1], Item = item, Count = count, Created = now };
                _incoming[key] = offer;
                Say(Plain(link.NameOf(peer)) + " offers " + Detail(offer) + ". F10 twice > Session > Accept item gift.");
                return;
            }
            if (f[0] == "commit" && f.Length == 2 && _incoming.TryGetValue(key, out var incoming) && incoming.Accepted)
            {
                if (incoming.Result == -1)
                {
                    incoming.Result = -2; // native exception: do not retry an uncertain credit
                    if (!UseBusy && Near(link, peer) && now - incoming.Created <= CommitMs) incoming.Result = SatchelItems.Add(incoming.Item, incoming.Count);
                    else incoming.Result = 0;
                    if (incoming.Result > 0) Say("Received " + incoming.Result + " x " + ItemGift.Names[incoming.Item]);
                }
                if (incoming.Result >= 0) Send(link, incoming, "done", " " + incoming.Result);
                return;
            }
            var outgoing = _out;
            if (outgoing == null || outgoing.Peer != peer || outgoing.Id != f[1]) return;
            if (f[0] == "decline" && f.Length == 2 && !outgoing.Debited) { _out = null; Say("Item offer declined."); }
            if (f[0] == "accept" && f.Length == 2 && !UseBusy && !outgoing.Debited && Near(link, peer) && now - outgoing.Created < OfferMs)
            {
                outgoing.Debited = true;
                outgoing.Created = outgoing.Sent = now;
                int taken;
                try { taken = SatchelItems.Take(outgoing.Item, outgoing.Count); }
                catch { _out = null; CoopScript.Log("item gift debit uncertain: " + outgoing.Id); throw; }
                if (taken != outgoing.Count)
                {
                    _out = null;
                    if (taken > 0 && SatchelItems.Add(outgoing.Item, taken) != taken) CoopScript.Log("item gift partial debit restore failed: " + outgoing.Id);
                    Say("Could not remove the requested items.");
                    return;
                }
                Send(link, outgoing, "commit");
            }
            if (f[0] == "done" && f.Length == 3 && outgoing.Debited && ItemGift.Number(f[2], out int got) && got >= 0 && got <= outgoing.Count)
            {
                _out = null;
                int back = outgoing.Count - got;
                int restored = back > 0 ? SatchelItems.Add(outgoing.Item, back) : 0;
                CoopScript.Log("item gift " + outgoing.Id + ": delivered=" + got + " restored=" + restored);
                Say("Delivered " + got + " x " + ItemGift.Names[outgoing.Item] + (back > 0 ? "; returned " + restored + " of " + back : ""));
            }
        }
        public void Tick(ServerLink link, long now)
        {
            _now = now;
            TickUse(link, now);
            foreach (var t in _incoming.Values)
                if (t.Result == -1 && !t.Accepted && now - t.Created >= OfferMs) t.Result = 0;
            var o = _out;
            if (o == null) return;
            if (!link.Roster.Exists(p => p.Id == o.Peer) || now - o.Created >= (o.Debited ? CommitMs : OfferMs))
            {
                _out = null;
                if (o.Debited) { CoopScript.Log("item gift unresolved after debit: " + o.Id + " " + Detail(o)); Say("Item receipt missing; check log before retrying."); }
                else Say("Item offer expired; nothing removed.");
                return;
            }
            if (now - o.Sent < RetryMs) return;
            o.Sent = now;
            if (o.Debited) Send(link, o, "commit"); else OfferPacket(link, o);
        }
        public void Clear()
        {
            if (_out != null && _out.Debited) CoopScript.Log("item gift disconnected after debit: " + _out.Id + " " + Detail(_out));
            _out = null;
            _useItem = -1; _useStarted = false;
            _incoming.Clear();
        }
    }
}
