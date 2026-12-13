namespace RDR2Coop.Net
{
    // An on-screen walker can keep running into a fence indefinitely. Require
    // continuous fresh walking updates and a stationary copy before correcting it.
    public sealed class FollowProgress
    {
        Vec3 anchor;
        long since = -1, last;

        public bool Stuck(Vec3 here, PlayerState target, long now, long ageMs)
        {
            const StateFlags blocked = StateFlags.Mounted | StateFlags.Driving | StateFlags.Dead |
                StateFlags.Downed | StateFlags.ScreenFaded | StateFlags.InCutscene;
            if (ageMs > 300 || (target.Flags & blocked) != 0 || target.VehicleId != 0 ||
                target.RidingWith != 0 || Vec3.Distance(here, target.Position) < 6f)
            {
                since = -1;
                return false;
            }
            if (since < 0 || now - last > 250 || Vec3.Distance(here, anchor) > 0.5f)
            {
                since = now;
                anchor = here;
            }
            last = now;
            if (now - since < 2000) return false;
            since = -1;
            return true;
        }
    }
}
