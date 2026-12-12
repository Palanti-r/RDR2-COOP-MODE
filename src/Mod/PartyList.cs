// The party list (0.8.0, [Convenience] PartyList): everyone in the session with
// their health, who's down, how far away and which way (src/Net/PartyLines.cs
// words it). It shows for a few seconds with the status key (F10) and when
// someone joins, leaves or goes down; [Keys] PartyList= sets a key that keeps it
// on (and off again). Never over a story cutscene, the pause menu or map, or a
// black screen. It creates nothing in the world: it only draws.
// Where it sits, on the 1280x720 layout Ui.Panel uses: the top right, its box's
// right edge 28 px from the screen's edge, from y 50 down (22 px a line, at most
// five lines). The co-op menu and the enRage nemeses list are top left and
// subtitles bottom centre, so the top right stays ours: chat goes elsewhere.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using RDR2;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class PartyList
    {
        const int ShowMs = 6000, RefreshMs = 250;
        static readonly Color Title = Color.FromArgb(255, 200, 40, 40);

        public Keys Key;                  // [Keys] PartyList: keeps it on, or off again
        bool _on;
        long _until, _refreshedMs = -RefreshMs, _healthMs = -RefreshMs;
        byte _health;
        HashSet<byte> _down = new HashSet<byte>();
        List<(string text, Color color)> _lines = new List<(string, Color)>();
        float _width;
        readonly List<byte> _playerIds = new List<byte>();

        // For a few seconds: the status key, someone joining or leaving.
        public void Show(long now) => _until = now + ShowMs;

        public bool OnKey(Keys key)
        {
            if (!Extras.PartyList || Key == Keys.None || key != Key) return false;
            _on = !_on;
            _until = 0;   // off means off now, not after the few seconds
            return true;
        }

        // Our own health for PlayerState.Health (0, "unknown", with the switch off). Read every 250 ms at most.
        public byte Health(int ped, long now)
        {
            if (!Extras.PartyList) return 0;
            if (now - _healthMs >= RefreshMs)
            {
                _healthMs = now;
                _health = PartyLines.HealthByte(ENTITY.GET_ENTITY_HEALTH(ped), PED.GET_PED_MAX_HEALTH(ped));
            }
            return _health;
        }

        // Every tick while connected: the lines are made every 250 ms (also to notice
        // someone going down while it's hidden), drawn every frame while it shows.
        public void Tick(ServerLink link, Func<byte, PlayerState?> stateOf, Ped me, bool meDown, long now, VoiceChat voice, Func<byte, bool> needsHelp)
        {
            if (!Extras.PartyList) return;
            if (now - _refreshedMs >= RefreshMs) { _refreshedMs = now; Refresh(link, stateOf, me, meDown, now); }
            if (!_on && now >= _until) return;
            if (MissionProbe.InMissionScene || HUD.IS_PAUSE_MENU_ACTIVE() || CAM.IS_SCREEN_FADED_OUT() || CAM.IS_SCREEN_FADING_OUT()) return;
            float extra = _playerIds.Any(needsHelp) ? 22f : 0f;
            float left = 1264f - _width - extra;
            Ui.Panel(_lines, _width + extra, left, bodyInset: 23f + extra);
            for (int row = 0; row < _playerIds.Count; row++)
            {
                float top = 85f + row * 22f;
                voice.DrawPlayer(_playerIds[row], left, top, 18f);
                if (needsHelp(_playerIds[row])) NameTags.DrawHelp(left + 23f, top + 1f, 16f);
            }
        }

        void Refresh(ServerLink link, Func<byte, PlayerState?> stateOf, Ped me, bool meDown, long now)
        {
            var at = CoopScript.ToNet(me.Position);
            var mine = new PlayerState { Position = at, Health = Health(me.Handle, now),
                                         Flags = me.IsDead ? StateFlags.Dead : meDown ? StateFlags.Downed : StateFlags.None };
            var lines = new List<(string text, Color color)> { ("Co-op party", Title) };
            var down = new HashSet<byte>();
            _playerIds.Clear();
            foreach (var e in link.Roster.OrderBy(e => e.Id != link.MyId))   // us first
            {
                _playerIds.Add(e.Id);
                bool you = e.Id == link.MyId;
                var s = you ? mine : stateOf(e.Id);
                var flags = s?.Flags ?? StateFlags.None;
                if ((flags & StateFlags.Downed) != 0) down.Add(e.Id);
                var rgb = PlayerIdentity.ColorOf(e.Id);
                lines.Add((PartyLines.Line(e.Name, e.Id == link.HostId, you, s, at),
                           Color.FromArgb(255, rgb.r, rgb.g, rgb.b)));
            }
            if (down.Except(_down).Any()) Show(now);   // someone just went down
            _down = down;
            _lines = lines;
            // About 9 px a character at the panel's text size, plus room: the box grows with the longest line.
            _width = Math.Min(583f, 55f + 10f * lines.Max(l => l.text.Length));
        }
    }
}
