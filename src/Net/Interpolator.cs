// Smooths the partner's movement: snapshots arrive on the local socket with
// jitter, so we draw them a little in the past and blend between the two
// snapshots either side of that moment.
using System;

namespace RDR2Coop.Net
{
    public sealed class Interpolator
    {
        struct Entry
        {
            public long ArrivedMs;
            public PlayerState State;
        }

        // At 120 Hz the configurable 500 ms delay needs up to 60 entries.
        readonly Entry[] _buffer = new Entry[128];
        int _first, _count;
        ref Entry At(int offset) => ref _buffer[(_first + offset) % _buffer.Length];
        readonly int _delayMs;
        readonly int _maxExtrapolateMs;
        uint _lastSeq;

        public Interpolator(int delayMs = 70, int maxExtrapolateMs = 250)
        {
            _delayMs = delayMs;
            _maxExtrapolateMs = maxExtrapolateMs;
        }

        public bool HasData => _count != 0;

        public void Clear()
        {
            _first = _count = 0;
            _lastSeq = 0;
        }

        // Returns false for duplicates and stale (out-of-order) snapshots.
        public bool Push(PlayerState s, long arrivedMs)
        {
            if (HasData && !Protocol.NewerSnapshot(s.Seq, _lastSeq)) return false;
            _lastSeq = s.Seq;
            if (_count == _buffer.Length)
                _first = (_first + 1) % _buffer.Length;
            else
                _count++;
            At(_count - 1) = new Entry { ArrivedMs = arrivedMs, State = s };
            return true;
        }

        public PlayerState Sample(long nowMs)
        {
            if (_count == 0) throw new InvalidOperationException("no snapshots yet");
            long t = nowMs - _delayMs;

            ref var last = ref At(_count - 1);
            if (t == last.ArrivedMs) return last.State;
            if (t <= At(0).ArrivedMs) return At(0).State;

            for (int i = _count - 1; t < last.ArrivedMs && i > 0; i--)
            {
                ref var a = ref At(i - 1);
                ref var b = ref At(i);
                if (t >= a.ArrivedMs && t <= b.ArrivedMs)
                {
                    float span = Math.Max(1, b.ArrivedMs - a.ArrivedMs);
                    return Blend(a.State, b.State, (t - a.ArrivedMs) / span);
                }
            }

            // Newer than anything we have: carry on along the last velocity,
            // but not for long, so a lost connection doesn't send them flying.
            float ahead = Math.Min(t - last.ArrivedMs, _maxExtrapolateMs) / 1000f;
            var s = last.State;
            s.Position = s.Position + s.Velocity * ahead;
            if (s.Mounted || (s.Flags & StateFlags.Driving) != 0) s.MountPosition = s.MountPosition + s.Velocity * ahead;
            return s;
        }

        static PlayerState Blend(PlayerState a, PlayerState b, float t)
        {
            // Mounting, dismounting or a model change can't be blended; snap
            // to whichever side we're closer to.
            if (a.Flags != b.Flags || a.PedModel != b.PedModel || a.MountModel != b.MountModel)
                return t < 0.5f ? a : b;

            var s = b;
            s.Position = Vec3.Lerp(a.Position, b.Position, t);
            s.Velocity = Vec3.Lerp(a.Velocity, b.Velocity, t);
            if ((a.Pose & b.Pose & PoseFlags.Aiming) != 0)
                s.AimAt = Vec3.Lerp(a.AimAt, b.AimAt, t);
            s.Heading = LerpAngle(a.Heading, b.Heading, t);
            s.MountPosition = Vec3.Lerp(a.MountPosition, b.MountPosition, t);
            s.MountHeading = LerpAngle(a.MountHeading, b.MountHeading, t);
            return s;
        }

        // Headings are degrees in [0, 360); go the short way round.
        public static float LerpAngle(float a, float b, float t)
        {
            float d = ((b - a) % 360f + 540f) % 360f - 180f;
            float r = a + d * t;
            return (r % 360f + 360f) % 360f;
        }
    }
}
