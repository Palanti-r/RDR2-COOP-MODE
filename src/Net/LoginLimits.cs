using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace RDR2Coop.Net
{
    public sealed class LoginLimits
    {
        public readonly int Attempts, Window, Ban;

        public LoginLimits(int attempts = 10, int window = 300, int ban = 900)
        {
            if (attempts < 1 || attempts > 100) throw new ArgumentOutOfRangeException(nameof(attempts), "Login attempts must be 1..100.");
            if (window < 1 || window > 86400) throw new ArgumentOutOfRangeException(nameof(window), "Login window must be 1..86400 seconds.");
            if (ban < 1 || ban > 86400) throw new ArgumentOutOfRangeException(nameof(ban), "Login ban must be 1..86400 seconds.");
            Attempts = attempts;
            Window = window;
            Ban = ban;
        }
    }

    // One instance per relay, accessed on the relay thread with monotonic seconds.
    internal sealed class LoginFailures
    {
        sealed class History
        {
            internal readonly Queue<double> Times = new Queue<double>();
            internal double Until, RepeatUntil;
        }

        readonly Dictionary<IPAddress, History> _ips = new Dictionary<IPAddress, History>();
        readonly LoginLimits _limits;

        internal LoginFailures(LoginLimits limits) { _limits = limits ?? new LoginLimits(); }

        internal int Remaining(IPAddress ip, double now) =>
            _ips.TryGetValue(ip, out var h) && h.Until > now ? (int)Math.Ceiling(h.Until - now) : 0;

        internal void Success(IPAddress ip) => _ips.Remove(ip);

        void Trim(History h, double now)
        {
            while (h.Times.Count > 0 && now - h.Times.Peek() >= _limits.Window) h.Times.Dequeue();
        }

        internal int Failed(IPAddress ip, double now)
        {
            if (!_ips.TryGetValue(ip, out var h))
            {
                // Keep existing restrictions and the independent Hello limiter under pressure.
                if (_ips.Count >= 4096) return 0;
                _ips[ip] = h = new History();
            }
            Trim(h, now);
            h.Times.Enqueue(now);
            if (h.Times.Count >= _limits.Attempts)
            {
                h.Times.Clear();
                int duration = now < h.RepeatUntil ? Math.Max(3600, _limits.Ban) : _limits.Ban;
                h.Until = now + duration;
                h.RepeatUntil = h.Until + 3600;
            }
            else if (h.Times.Count >= 5) h.Until = now + 5;
            return Remaining(ip, now);
        }

        internal void Expire(double now)
        {
            foreach (var pair in _ips.ToArray())
            {
                var h = pair.Value;
                Trim(h, now);
                if (h.Times.Count == 0 && now >= h.Until && now >= h.RepeatUntil) _ips.Remove(pair.Key);
            }
        }
    }
}
