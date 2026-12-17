using System;

namespace RDR2Coop.Net
{
    // Host-only presentation. Guest replay may fade the guest's own screen while
    // they are still connected and present in the mission party.
    public static class SceneObserverRules
    {
        public const int Limit = 3;
        public static bool Enabled(Ini ini) =>
            ini.Get("Gameplay", "CutsceneObservers", "No").Equals("Yes", StringComparison.OrdinalIgnoreCase);

        public static bool Eligible(PlayerState guest, long ageMs, float distance, bool member, uint puppetModel)
        {
            const StateFlags blocked = StateFlags.Dead | StateFlags.Downed | StateFlags.Mounted | StateFlags.Driving;
            return member && ageMs >= 0 && ageMs <= 2000 && distance >= 0 && distance <= 30f
                && puppetModel != 0 && guest.PedModel == puppetModel && (guest.Flags & blocked) == 0
                && guest.VehicleId == 0 && guest.RidingWith == 0 && guest.Carrying == 0;
        }

        public static Vec3 Position(Vec3 host, float heading, int slot)
        {
            if (slot < 0 || slot >= Limit) throw new ArgumentOutOfRangeException(nameof(slot));
            double angle = heading * Math.PI / 180;
            float side = slot == 0 ? -1.5f : slot == 1 ? 1.5f : 0f;
            float back = slot == 2 ? 2.8f : 1.7f;
            return host + new Vec3((float)(side * Math.Cos(angle) + back * Math.Sin(angle)),
                (float)(side * Math.Sin(angle) - back * Math.Cos(angle)), 0);
        }

        public static bool SafeSpot(Vec3 desired, Vec3 actual, bool occupied) =>
            !occupied && Math.Abs(actual.Z - desired.Z) <= 0.65f && Vec3.Distance(desired, actual) <= 0.8f;
    }
}
