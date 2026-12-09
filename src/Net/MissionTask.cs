using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RDR2Coop.Net
{
    // Full snapshots, including an explicit inactive snapshot. No game handles
    // or script globals cross the network. The host owns the objective.
    public static class MissionTask
    {
        public const int FreshMs = 7000;
        public const string UnlistedMission = "active_mission";

        // The script list is only an identification hint. Native mission state
        // also covers missions the current build has not catalogued.
        public static string ActiveMission(string running, bool storyMission, bool nativeMission)
        {
            if (storyMission && MissionId(running)) return running;
            return nativeMission || storyMission ? UnlistedMission : "";
        }

        // Script identifiers (e.g. saloon1) are routing metadata, never a HUD title.
        public static string DisplayObjective(string text) => Clean(text);
        public static string Clean(string text)
        {
            string s = Regex.Replace(text ?? "", "~[^~]*~|<[^>]*>", "");
            s = Regex.Replace(s, @"[\p{Cc}<>~]", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length > 220) s = s.Substring(0, 220);
            if (s.Length > 0 && char.IsHighSurrogate(s[s.Length - 1])) s = s.Substring(0, s.Length - 1);
            return s;
        }

        public static bool MissionId(string id) => id != null && Regex.IsMatch(id, @"\A[A-Za-z0-9_]{1,48}\z");

        public static string Encode(uint sequence, string mission, string text)
        {
            if (!MissionId(mission)) { mission = ""; text = ""; }
            return sequence.ToString(CultureInfo.InvariantCulture) + "\n" + mission + "\n" + Clean(text);
        }

        public static bool TryParse(string wire, out uint sequence, out string mission, out string text)
        {
            sequence = 0; mission = text = "";
            if (wire == null || wire.Length > NoticeMsg.MaxBytes || Encoding.UTF8.GetByteCount(wire) > NoticeMsg.MaxBytes) return false;
            var parts = wire.Split('\n');
            if (parts.Length != 3 || !uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out sequence) || sequence == 0) return false;
            if (parts[1].Length == 0) return parts[2].Length == 0;
            if (!MissionId(parts[1])) return false;
            mission = parts[1]; text = Clean(parts[2]);
            return true;
        }

        public static bool Newer(uint candidate, uint previous) => candidate != previous && unchecked((int)(candidate - previous)) > 0;
    }

    public sealed class MissionTaskState
    {
        public byte Host { get; private set; }
        public string Mission { get; private set; } = "";
        public string Text { get; private set; } = "";
        uint _seq;
        long _heard;
        public void SetHost(byte host)
        {
            if (Host == host) return;
            Host = host; _seq = 0; _heard = 0; Mission = Text = "";
        }
        public bool Accept(byte from, byte currentHost, string wire, long now)
        {
            SetHost(currentHost);
            if (from == 0 || from != Host || !MissionTask.TryParse(wire, out uint seq, out string mission, out string text)
                || (_seq != 0 && !MissionTask.Newer(seq, _seq))) return false;
            _seq = seq; _heard = now; Mission = mission; Text = text;
            return true;
        }
        public bool Visible(long now) => Host != 0 && Mission.Length > 0 && now >= _heard && now - _heard <= MissionTask.FreshMs;
    }
}
