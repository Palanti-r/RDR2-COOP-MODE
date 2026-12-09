using System;
using System.Collections.Generic;
using System.Drawing;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class MissionTaskHud
    {
        // Read-only UILOG::_UILOG_GET_CACHED_OBJECTIVE (const char*).
        // https://noloxoyt.github.io/RRDR2/uilog.html
        const ulong GetCachedObjective = 0x15A4461BEB788096UL;
        const ulong DoesLabelExist = 0x73C258C68D6F55B6UL;
        const ulong GetLabelByHash = 0xBD5DD5EAE2B6CE14UL;
        const ulong GetMissionFlag = 0xB15CD1CF58771DE1UL; // MISC::GET_MISSION_FLAG
        const int ReadEvery = 250, RepeatEvery = 1000;
        readonly MissionTaskState _guest = new MissionTaskState();
        long _nextRead, _lastSend = -RepeatEvery;
        uint _seq;
        string _mission = "", _text = "";
        bool _wasHost, _readFailed;

        string ReadObjective()
        {
            try
            {
                string raw = Function.Call<string>(GetCachedObjective);
                if (string.IsNullOrWhiteSpace(raw)) return "";
                // Some scripts store a localization key instead of display text.
                // Resolve only a recognized label; otherwise retain literal text.
                if (MissionTask.MissionId(raw) && Function.Call<bool>(DoesLabelExist, raw))
                    raw = Function.Call<string>(GetLabelByHash, MISC.GET_HASH_KEY(raw));
                _readFailed = false;
                string cleaned = MissionTask.Clean(raw);
                // Unresolved localization tokens are not useful directions.
                if (cleaned == "NULL" || cleaned == "NULL_STRING" || cleaned == "UNDEFINED" ||
                    cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
                    System.Text.RegularExpressions.Regex.IsMatch(cleaned, @"\A[A-Z0-9]+(?:_[A-Z0-9]+)+\z")) return "";
                return cleaned;
            }
            catch (Exception ex) when (ex.GetType().Name != "ScriptAbortedException")
            {
                if (!_readFailed) CoopScript.Log("mission objective read failed: " + ex.Message);
                _readFailed = true;
                return "";
            }
        }

        public void Tick(ServerLink link, string running, long now, bool menuOpen)
        {
            if (link.IAmHost)
            {
                _guest.SetHost(0);
                if (!_wasHost) { _nextRead = 0; _lastSend = now - RepeatEvery; }
                _wasHost = true;
                if (now < _nextRead) return;
                _nextRead = now + ReadEvery;
                // Host's native mission flag includes missions absent from the
                // hard-coded story script list. Do not start local guest missions.
                bool nativeMission = Function.Call<bool>(GetMissionFlag);
                string mission = MissionTask.ActiveMission(running, MissionProbe.StoryMission, nativeMission);
                string text = mission.Length > 0 && !MissionProbe.InMissionScene ? ReadObjective() : "";
                bool changed = mission != _mission || text != _text;
                _mission = mission; _text = text;
                if (!changed && now - _lastSend < RepeatEvery) return;
                _lastSend = now;
                if (++_seq == 0) ++_seq;
                link.SendNotice(Protocol.Broadcast, NoticeKind.MissionTask, MissionTask.Encode(_seq, mission, text));
                return;
            }
            _wasHost = false;
            _guest.SetHost(link.HostId);
            if (!Visuals.MissionTasks || !_guest.Visible(now) || menuOpen || Activities.Busy ||
                MissionProbe.InMissionScene || Cutscenes.Playing || HUD.IS_PAUSE_MENU_ACTIVE() ||
                HUD.IS_HUD_HIDDEN() || !CAM.IS_SCREEN_FADED_IN()) return;
            // Show the actual host-supplied objective text (plain text without
            // control markup), not the mission script ID or a guessed task.
            // During a transition/scene there may be no cached objective.
            string objective = MissionTask.DisplayObjective(_guest.Text);
            if (objective.Length == 0) return;
            var lines = new List<(string, Color)> { ("HOST OBJECTIVE", Color.FromArgb(245, 220, 184, 107)) };
            foreach (string line in Ui.Wrap(objective, 64))
                lines.Add((line, Color.FromArgb(245, 245, 238, 219)));
            Ui.Panel(lines, 640f, 332f, 505f);
        }

        public void Hear(ServerLink link, byte from, string text, long now)
        {
            if (link.State == LinkState.Connected && !link.IAmHost)
                _guest.Accept(from, link.HostId, text, now);
        }

        public void Clear()
        {
            _guest.SetHost(0);
            _wasHost = false;
            _mission = _text = "";
            _nextRead = 0; _lastSend = -RepeatEvery;
            // Keep the local sequence monotonic for this mod instance.
        }
    }
}
