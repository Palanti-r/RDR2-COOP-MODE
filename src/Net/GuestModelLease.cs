using System;

namespace RDR2Coop.Net
{
    // Tracks ownership of a temporary expected-model override. No game calls.
    public sealed class GuestModelLease
    {
        public const long GraceMs = 60000;
        public bool Active { get; private set; }
        public uint Original { get; private set; }
        public uint Expected { get; private set; }
        public long ReleaseAt { get; private set; } = -1;

        public bool CanApply(uint current, uint actual, uint requested)
        {
            return requested != 0 && current != 0 &&
                (Active ? current == Expected || (current == Original && actual == Original) : current == actual);
        }

        // Both independently verified model slots must agree with the live story
        // or with values we own. Never overwrite an unrelated pending story change.
        public bool CanApplyPair(uint saved, uint desired, uint actual, uint requested)
        {
            return CanApply(saved, actual, requested) && CanApply(desired, actual, requested);
        }

        public void Applied(uint previous, uint requested)
        {
            if (!Active) Original = previous;
            Active = true;
            Expected = requested;
            ReleaseAt = -1;
        }

        public bool ShouldRelease(bool connectedGuest, bool connectedHost, long now)
        {
            if (!Active) return false;
            if (connectedHost) return true;
            if (connectedGuest) { ReleaseAt = -1; return false; }
            if (ReleaseAt < 0) ReleaseAt = now + GraceMs;
            return now >= ReleaseAt;
        }

        public bool Owns(uint current) => Active && current == Expected;

        public void Clear()
        {
            Active = false;
            Original = Expected = 0;
            ReleaseAt = -1;
        }
    }

    // Nonblocking request to the vanilla model-switch routine. Completion means
    // both model globals, actual ped model and the game's player handle agree.
    public sealed class GuestModelTransition
    {
        public const long TimeoutMs = 5000;
        public enum Result { Waiting, Applied, Timeout, ExternalChange }
        public uint Requested { get; private set; }
        public uint PreviousSaved { get; private set; }
        public uint PreviousDesired { get; private set; }
        public long Deadline { get; private set; }
        public bool Active => Requested != 0;

        public void Begin(uint saved, uint desired, uint model, long now)
        {
            PreviousSaved = saved;
            PreviousDesired = desired;
            Requested = model;
            Deadline = now + TimeoutMs;
        }

        public Result Observe(long now, uint actual, uint saved, uint desired, bool pedHandleMatches)
        {
            if (!Active || saved != Requested || desired != Requested) return Result.ExternalChange;
            if (actual == Requested && pedHandleMatches) return Result.Applied;
            return now >= Deadline ? Result.Timeout : Result.Waiting;
        }

        public void Clear()
        {
            Requested = PreviousSaved = PreviousDesired = 0;
            Deadline = 0;
        }
    }

}
