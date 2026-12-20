using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    public partial class CoopScript
    {
        sealed class Binding
        {
            public string Name, Title;
            public Func<Keys> Read;
            public Action<Keys> Apply;
        }

        readonly List<Binding> _bindings = new List<Binding>();
        readonly HashSet<Keys> _bindingKeysDown = new HashSet<Keys>();
        Binding _editing, _feedbackRow;
        string _bindingFeedback;

        void AddKeyBindings()
        {
            Bind("ShowStatus", "Show status", () => _statusKey, k => _statusKey = k);
            Bind("ServerBrowser", "Open session menu", () => _browserKey, k => _browserKey = k);
            Bind("Chat", "Text chat", () => _chat.Key, k => _chat.Key = k);
            Bind("PushToTalk", "Push to talk", () => _voice.Key, k => _voice.Key = k);
            Bind("EmoteMenu", "Emote wheel", () => _emotes.Key, k => _emotes.Key = k);
            Bind("CoopSatchel", "Co-op satchel", () => _coopSatchelKey, k => _coopSatchelKey = k);
            Bind("GiveMoney", "Give money", () => _giveMoneyKey, k => _giveMoneyKey = k);
            Bind("NameHighlight", "Friend names", () => _nameHighlightKey, k => { _nameHighlightKey = k; _nameHighlightHeld = false; });
            Bind("PartyList", "Party list", () => _partyList.Key, k => _partyList.Key = k);
            Bind("MissionParty", "Mission party", () => _partyKey, k => _partyKey = k);
            Bind("Revive", "Revive partner", () => _reviveKey, k => _reviveKey = k);
            Bind("RideDouble", "Ride together", () => _ride.Key, k => _ride.Key = k);
            Bind("TeleportToPartner", "Teleport / spectate", () => _teleportKey, k => _spectate.Key = _teleportKey = k);
            Bind("Nemeses", "Nemeses", () => _nemesisKey, k => _nemesisKey = k);
            Bind("Scoreboard", "Scoreboard", () => _scoreboard.Key, k => _scoreboard.Key = k);
        }

        void Bind(string name, string title, Func<Keys> read, Action<Keys> apply)
        {
            var row = new Binding { Name = name, Title = title, Read = read, Apply = apply };
            _bindings.Add(row);
            ServerBrowser.Extras.Add(new MenuExtra(
                () => title + ": " + (_editing == row ? "Press a key..." : Shortcut(read())),
                () =>
                {
                    _editing = row;
                    _feedbackRow = null;
                    _browser.CapturingBinding = true;
                }, MenuExtra.Bindings, () => BindingHelp(row), live: true));
        }

        string BindingHelp(Binding row)
        {
            string note = row == _feedbackRow ? _bindingFeedback + " " : "";
            if (_editing == row) return note + "Press one key. Esc cancels. Delete disables. F8 is reserved.";
            string hint = "";
            if (row.Name == "ShowStatus" || row.Name == "ServerBrowser")
                hint = _browserKey == Keys.None ? " Open the menu with " + _statusKey + " twice." : " Open the menu with " + _browserKey + ".";
            return note + "Enter to change. Saves and applies immediately." + hint;
        }

        // Capture before chat, menu toggles and gameplay shortcuts. Suppress repeats
        // until key-up so the newly assigned action cannot fire on the same press.
        bool HandleBindingKey(KeyEventArgs e)
        {
            Keys key = e.KeyCode;
            if (_bindingKeysDown.Contains(key)) return true;
            if (_editing == null) return false;
            if (!_browser.CapturingBinding) { _editing = null; return false; }
            _bindingKeysDown.Add(key);
            if (key == Keys.Enter) return true;
            if (key == Keys.Escape)
            {
                _feedbackRow = null;
                EndBinding();
                return true;
            }

            var row = _editing;
            _feedbackRow = row;
            Keys next = (int)key == 46 ? Keys.None : key; // VK_DELETE
            var other = _bindings.FirstOrDefault(b => b != row && b.Read() == next);
            string conflict = other?.Title;
            if (next != Keys.None && (next == _travelKey || next == _spawnWagonKey || next == _spawnTrainKey
                || next == _clockKey || next == _pokerFoldKey || next == _pokerDeckKey || next == _pokerAwayKey
                || next == _cutsceneTest.Key || next == _softsave.Key || next == _softsave.DumpKey || next == _softsave.InjectKey))
                conflict = "an INI shortcut";
            string error = ShortcutRules.Validate(row.Name, (int)next, e.Modifiers != Keys.None,
                _statusKey != Keys.None, _browserKey != Keys.None, conflict);
            if (error != null) { _bindingFeedback = error; return true; }

            try
            {
                Ini.Set(_iniPath, "Keys", new Dictionary<string, string> { { row.Name, next.ToString() } });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log("Key binding save failed: " + ex.Message);
                _bindingFeedback = "Save failed. Check INI permissions. Shortcut unchanged.";
                EndBinding();
                return true;
            }
            row.Apply(next);
            _lastStatusKeyMs = -3000;
            _bindingFeedback = "Saved.";
            EndBinding();
            return true;
        }

        void EndBinding()
        {
            _editing = null;
            _browser.CapturingBinding = false;
        }
    }
}
