using System;
using System.Globalization;
using System.IO;

namespace RDR2Coop.Net
{
    // Local file bridge, not a network command. A missing, malformed or expired
    // request cannot grant invincibility. Never persist it in the main INI.
    public enum TrainerAction { EnableGodMode, DisableAll, Heal }

    public struct LiveDebugRequest
    {
        public long GodUntil, HealAt;
        public bool GodRequested(long now) => GodUntil > now && GodUntil - now <= 600000;
        public bool HealRequested(long now) => HealAt > 0 && HealAt <= now && now - HealAt <= 15000;

        // Both the launcher and the game use the existing bounded local request.
        // Disable is always permitted; enabling/healing require the same safety gate.
        public bool TryTrainerAction(TrainerAction action, long now, bool allowed, out LiveDebugRequest next)
        {
            next = this;
            if (action == TrainerAction.DisableAll) { next = default; return true; }
            if (!allowed || now <= 0) return false;
            switch (action)
            {
                case TrainerAction.EnableGodMode:
                    if (now > long.MaxValue - 600000) return false;
                    next.GodUntil = now + 600000;
                    return true;
                case TrainerAction.Heal:
                    next.HealAt = now;
                    return true;
                default:
                    return false;
            }
        }
    }

    public static class LiveDebugConfig
    {
        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        public static string RequestPath(string ini) => Path.ChangeExtension(ini, ".debug-request");
        public static string StatusPath(string ini) => Path.ChangeExtension(ini, ".debug-status");

        public static LiveDebugRequest Read(string ini)
        {
            var values = Ini.Load(RequestPath(ini));
            long.TryParse(values.Get("Debug", "GodUntil", ""), NumberStyles.None, CultureInfo.InvariantCulture, out long god);
            long.TryParse(values.Get("Debug", "HealAt", ""), NumberStyles.None, CultureInfo.InvariantCulture, out long heal);
            return new LiveDebugRequest { GodUntil = god, HealAt = heal };
        }

        public static void Save(string ini, LiveDebugRequest request) =>
            Ini.WriteAtomic(RequestPath(ini), "[Debug]\nGodUntil=" + request.GodUntil.ToString(CultureInfo.InvariantCulture)
                + "\nHealAt=" + request.HealAt.ToString(CultureInfo.InvariantCulture) + "\n");

        public static void WriteStatus(string ini, string text) => Ini.WriteAtomic(StatusPath(ini), text);
        public static string ReadStatus(string ini)
        {
            string path = StatusPath(ini);
            if (!File.Exists(path) || DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromSeconds(5))
                return "No recent status. Start the updated mod in Story Mode (the game may also be paused).";
            return Ini.ReadText(path);
        }
    }
}
