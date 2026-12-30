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
            public long TimelineMs;
            public PlayerState State;
        }

        // At 120 Hz the configurable 500 ms delay needs up to 60 entries.
        readonly Entry[] _buffer = new Entry[128];
        int _first, _count;
        ref Entry At(int offset) => ref _buffer[(_first + offset) % _buffer.Length];
        readonly int _delayMs;
        readonly int _maxExtrapolateMs;
        uint _lastSeq;
        readonly bool _adaptive;
        double _intervalMs, _jitterMs;
        const int MaxTimingGapMs = 500;
        long _lastArrivalMs;
        double _timelineMs;
        long _playbackMs = long.MinValue, _sampleMs;
        // Correct small prediction errors over a bounded window, without
        // smoothing across a model/seat/death transition or a large teleport.
        public const int ReconcileMs = 180;
        public const float MaxReconcileDistance = 3f;
        const StateFlags Stationary = StateFlags.Dead | StateFlags.Downed | StateFlags.InCutscene | StateFlags.ScreenFaded;
        Entry _predictionSource;
        bool _predicted, _hasOutput;
        PlayerState _lastOutput;
        Vec3 _positionCorrection, _mountCorrection;
        long _correctionAt;

        // Configured delay is a floor; adapt to roughly two snapshot intervals plus jitter.
        public int EffectiveDelayMs => !_adaptive || _intervalMs == 0 ? _delayMs :
            Math.Max(_delayMs, (int)Math.Min(200, Math.Ceiling(2 * _intervalMs + 2 * _jitterMs)));

        public Interpolator(int delayMs = 70, int maxExtrapolateMs = 250, bool adaptive = false)
        {
            _delayMs = delayMs;
            _maxExtrapolateMs = maxExtrapolateMs;
            _adaptive = adaptive && delayMs > 0;
        }

        public bool HasData => _count != 0;

        public void Clear()
        {
            _first = _count = 0;
            _lastSeq = 0;
            _intervalMs = _jitterMs = 0;
            _playbackMs = long.MinValue;
            _predicted = _hasOutput = false;
            _predictionSource = default(Entry);
            _lastOutput = default(PlayerState);
            _positionCorrection = _mountCorrection = default(Vec3);
            _correctionAt = 0;
        }

        // Returns false for duplicates and stale (out-of-order) snapshots.
        public bool Push(PlayerState s, long arrivedMs)
        {
            if (HasData && !Protocol.NewerSnapshot(s.Seq, _lastSeq)) return false;
            // After a prolonged outage do not interpolate through stale positions.
            // Reject stale sequences before resetting any timing state.
            if (_adaptive && HasData && arrivedMs - _lastArrivalMs > MaxTimingGapMs) Clear();
            if (!HasData) _timelineMs = arrivedMs;
            else
            {
                ref var previous = ref At(_count - 1);
                // Keep socket time separate from the reconstructed movement timeline.
                arrivedMs = Math.Max(_lastArrivalMs, arrivedMs);
                long gap = arrivedMs - _lastArrivalMs;
                int sent = unchecked(s.TimeMs - previous.State.TimeMs);
                if (_adaptive && sent > 0 && sent <= MaxTimingGapMs)
                {
                    // Relative timestamps survive clock offsets and signed timer wrap.
                    // Follow clock drift slowly, bounding the effect of a bad timestamp.
                    double predicted = _timelineMs + sent;
                    double error = arrivedMs - predicted;
                    double limit = Math.Min(50, _delayMs / 2.0);
                    double mapped = predicted + error / 16;
                    _timelineMs = Math.Max(previous.TimelineMs,
                        Math.Max(arrivedMs - limit, Math.Min(arrivedMs + limit, mapped)));

                    // Lost snapshots increase the covered time, not the sender's cadence.
                    uint steps = unchecked(s.Seq - _lastSeq);
                    ObserveInterval(sent / (double)steps, Math.Abs(error));
                }
                else
                {
                    // Fixed playback, legacy timestamps and clock jumps use socket spacing.
                    _timelineMs = Math.Max(previous.TimelineMs, arrivedMs);
                    if (_adaptive && gap > 0)
                        ObserveInterval(gap, _intervalMs == 0 ? 0 : Math.Abs(gap - _intervalMs));
                }
            }
            _lastArrivalMs = arrivedMs;
            _lastSeq = s.Seq;
            if (_count == _buffer.Length)
                _first = (_first + 1) % _buffer.Length;
            else
                _count++;
            At(_count - 1) = new Entry { TimelineMs = (long)Math.Round(_timelineMs), State = s };
            return true;
        }

        void ObserveInterval(double interval, double jitter)
        {
            _intervalMs = _intervalMs == 0 ? interval : _intervalMs + (interval - _intervalMs) / 8;
            _jitterMs += (jitter - _jitterMs) / 8;
        }

        public PlayerState Sample(long nowMs)
        {
            if (_count == 0) throw new InvalidOperationException("no snapshots yet");
            long t = nowMs - EffectiveDelayMs;
            // Grow the jitter buffer gradually. Clamping to the last playback time
            // froze moving players for the whole delay increase after a late packet.
            if (_adaptive)
            {
                if (_playbackMs != long.MinValue)
                {
                    long elapsed = Math.Max(0, nowMs - _sampleMs);
                    // Limit catch-up too, so a shrinking buffer cannot skip a movement frame.
                    long normal = _playbackMs + elapsed;
                    long adjustment = (elapsed + 3) / 4;
                    t = Math.Max(normal - adjustment, Math.Min(normal + adjustment, t));
                }
                _sampleMs = nowMs;
                _playbackMs = t;
            }

            var last = At(_count - 1);
            var raw = SampleAt(t);
            if (!_adaptive) return raw;

            // When new snapshots replace a prediction already shown on screen,
            // retain the old predicted trajectory at this playback time and
            // decay the discrepancy. Normal interpolation is unaffected.
            if (!_hasOutput || !CanReconcile(_lastOutput, raw))
                _positionCorrection = _mountCorrection = default(Vec3);
            else if (_predicted && last.State.Seq != _predictionSource.State.Seq)
            {
                var old = Extrapolate(_predictionSource, t);
                float weight = CorrectionWeight(nowMs);
                var pos = old.Position + _positionCorrection * weight + raw.Position * -1f;
                var mount = UsesMount(raw) ? old.MountPosition + _mountCorrection * weight + raw.MountPosition * -1f : default(Vec3);
                if (CanReconcile(old, raw) && pos.Length <= MaxReconcileDistance && mount.Length <= MaxReconcileDistance)
                {
                    _positionCorrection = pos;
                    _mountCorrection = mount;
                    _correctionAt = nowMs;
                }
                else _positionCorrection = _mountCorrection = default(Vec3);
            }
            float remaining = CorrectionWeight(nowMs);
            raw.Position = raw.Position + _positionCorrection * remaining;
            if (UsesMount(raw)) raw.MountPosition = raw.MountPosition + _mountCorrection * remaining;
            _lastOutput = raw;
            _hasOutput = true;
            _predicted = t > last.TimelineMs;
            _predictionSource = last;
            return raw;
        }

        float CorrectionWeight(long now) =>
            Math.Max(0f, 1f - Math.Max(0L, now - _correctionAt) / (float)ReconcileMs);

        static bool UsesMount(PlayerState s) => s.Mounted || (s.Flags & StateFlags.Driving) != 0;

        static bool CanReconcile(PlayerState a, PlayerState b) =>
            Continuous(a, b) && ((a.Flags | b.Flags) & Stationary) == 0;

        PlayerState SampleAt(long t)
        {
            ref var last = ref At(_count - 1);
            if (t == last.TimelineMs) return last.State;
            if (t <= At(0).TimelineMs) return At(0).State;

            for (int i = _count - 1; t < last.TimelineMs && i > 0; i--)
            {
                ref var a = ref At(i - 1);
                ref var b = ref At(i);
                if (t >= a.TimelineMs && t <= b.TimelineMs)
                {
                    float span = Math.Max(1, b.TimelineMs - a.TimelineMs);
                    return Blend(a.State, b.State, (t - a.TimelineMs) / span, span);
                }
            }

            // Newer than anything we have: carry on along the last velocity,
            // but not for long, so a lost connection doesn't send them flying.
            return Extrapolate(last, t);
        }

        PlayerState Extrapolate(Entry last, long t)
        {
            long elapsed = Math.Max(0, t - last.TimelineMs);
            float ahead = Math.Min(elapsed, _maxExtrapolateMs) / 1000f;
            var s = last.State;
            if ((s.Flags & Stationary) != 0) ahead = 0;
            s.Position = s.Position + s.Velocity * ahead;
            if (s.Mounted || (s.Flags & StateFlags.Driving) != 0) s.MountPosition = s.MountPosition + s.Velocity * ahead;
            // Do not feed stale velocity to the game AI: it adds its own look-ahead.
            if (elapsed >= _maxExtrapolateMs || (s.Flags & Stationary) != 0)
            {
                s.Velocity = default(Vec3);
                s.Pose &= ~(PoseFlags.Aiming | PoseFlags.Jumping | PoseFlags.Climbing | PoseFlags.Falling | PoseFlags.Ragdoll | PoseFlags.Diving | PoseFlags.Evading);
            }
            return s;
        }

        static bool Continuous(PlayerState a, PlayerState b)
        {
            const StateFlags discontinuous = StateFlags.Mounted | StateFlags.Driving | Stationary;
            return ((a.Flags ^ b.Flags) & discontinuous) == 0 && a.PedModel == b.PedModel && a.MountModel == b.MountModel
                && a.VehicleId == b.VehicleId && a.VehicleOwner == b.VehicleOwner && a.Seat == b.Seat && a.RidingWith == b.RidingWith
                && (a.VehicleId == 0 || a.Following == b.Following);
        }

        // Protocol 14 has no teleport bit. Allow a generous 20 m correction
        // plus 40 m/s of travel so a dropped update alone isn't a teleport.
        internal static bool Jumped(Vec3 a, Vec3 b, float spanMs)
        {
            float limit = 20f + 0.04f * spanMs;
            float x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z;
            return x*x + y*y + z*z > limit * limit;
        }

        static PlayerState Blend(PlayerState a, PlayerState b, float t, float spanMs)
        {
            // Sample discrete fields together; do not start a later pose or
            // weapon action on the earlier half of an interpolation interval.
            var s = t < 0.5f ? a : b;
            if (!Continuous(a, b) || Jumped(a.Position, b.Position, spanMs) ||
                (UsesMount(a) && Jumped(a.MountPosition, b.MountPosition, spanMs))) return s;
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
