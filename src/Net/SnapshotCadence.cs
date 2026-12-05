namespace RDR2Coop.Net
{
    // Frame-driven fractional cadence: retain the target phase rather than
    // rounding each interval to milliseconds or discarding frame overshoot.
    // Never catch up with bursts of stale snapshots after a stalled frame.
    public sealed class SnapshotCadence
    {
        readonly int _hz;
        long _next;
        bool _started;

        public SnapshotCadence(int hz) { _hz = System.Math.Max(1, hz); }

        public bool Due(long nowMs)
        {
            long scaled = nowMs * _hz;
            if (!_started)
            {
                _started = true;
                _next = scaled + 1000;
                return true;
            }
            if (scaled < _next) return false;
            _next = scaled + 1000 - (scaled - _next) % 1000;
            return true;
        }

        public void Reset() { _started = false; _next = 0; }
    }
}
