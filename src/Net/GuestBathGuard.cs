namespace RDR2Coop.Net
{
    // Keep model/appearance changes out of a native bath or barber interaction
    // and its exit fade. Independent instances prevent overlapping activities
    // from releasing each other's settling interval.
    // Pure state for deterministic tests; no game calls.
    public sealed class GuestBathGuard
    {
        public const long SettleMs = 3000;
        public bool Running { get; private set; }
        long _settleUntil = -1;

        public bool Observe(bool running, long now)
        {
            if (running == Running) return false;
            Running = running;
            if (!running) _settleUntil = now + SettleMs;
            return true;
        }

        public bool Blocked(long now) => Running || now < _settleUntil;
    }
}
