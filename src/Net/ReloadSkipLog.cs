namespace RDR2Coop.Net
{
    // Decision for the guest_reload_skip lines in RDR2Coop.log: which gate blocked the
    // reload fix and whether to report it. A dropped reload press always reports,
    // a standing gate never repeats, and a gate that changes while idle reports
    // at most every two seconds, so a native flag that flickers cannot spam the log
    // and a change swallowed by the cooldown still reports once it expires.
    public sealed class ReloadSkipLog
    {
        const int CooldownMs = 2000;
        string _last;       // the gate of the last reported line
        long _loggedAt = long.MinValue / 2;   // the first gate change reports immediately

        // reason: the blocking gate, null when every gate is open and the memory clears.
        // Returns the reason to write, null when nothing should be logged.
        public string Record(long now, string reason, bool pressed)
        {
            if (reason == null) { _last = null; return null; }
            if (pressed || (reason != _last && now - _loggedAt >= CooldownMs))
            {
                _last = reason;
                _loggedAt = now;
                return reason;
            }
            return null;
        }
    }
}
