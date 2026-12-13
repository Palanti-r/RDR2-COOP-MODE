namespace RDR2Coop.Net
{
    // Clip progress, an inventory change or a different weapon ends the request.
    public sealed class GuestReloadRecovery
    {
        public enum Action { None, RequestNativeReload, Refill }

        const int NativeStartMs = 150, GraceMs = 2000, ExpiryMs = 5000;
        bool _moving;
        int _ped, _entity, _clip, _capacity, _total;
        uint _weapon, _ammoType;
        long _requestedAt;
        long? _retryAt;
        public bool Active { get; private set; }

        public void Reset() => Active = false;

        public Action Update(int ped, int entity, uint weapon, uint ammoType, int clip, int capacity, int total,
            long now, bool pressed, bool reloading, GuestReloadMode mode, bool moving = false)
        {
            long elapsed = now - _requestedAt;
            if (mode == GuestReloadMode.Off || ped == 0 || entity == 0 || weapon == 0 || ammoType == 0 ||
                clip < 0 || capacity <= clip || total <= clip)
            {
                Reset();
                return Action.None;
            }
            if (ped != _ped || entity != _entity || weapon != _weapon || ammoType != _ammoType ||
                clip != _clip || capacity != _capacity || total != _total || elapsed < 0 || elapsed > ExpiryMs) Reset();
            if (!Active)
            {
                if (!pressed) return Action.None;
                _ped = ped; _entity = entity; _weapon = weapon; _ammoType = ammoType;
                _clip = clip; _capacity = capacity; _total = total; _requestedAt = now;
                _retryAt = null;
                _moving = moving;
                Active = true;
                return Action.None;
            }
            // A moving guest can stop before the animation finishes. Keep the
            // entire request native even if the player releases movement.
            _moving |= moving;
            // Some models briefly enter reload then immediately drop out with
            // no progress. Wait for the active animation, not just its first frame.
            if (elapsed < NativeStartMs || (_moving && reloading)) return Action.None;
            if (!reloading && !_retryAt.HasValue)
            {
                _retryAt = now;
                if (_moving) Reset(); // the next manual press is a new request
                return Action.RequestNativeReload;
            }
            if (_moving) { Reset(); return Action.None; }
            // Only the old full-clip fallback can edit ammo. Give a running
            // animation, including a task we just issued, time to advance.
            if (mode != GuestReloadMode.NativeTaskAndRefill || total < capacity || elapsed < 2 * GraceMs ||
                (_retryAt.HasValue && now - _retryAt.Value < GraceMs)) return Action.None;
            Reset();
            return Action.Refill;
        }
    }
}
