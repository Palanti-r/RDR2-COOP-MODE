namespace RDR2Coop.Net
{
    // Clip progress, an inventory change or a different weapon ends the request.
    public sealed class GuestReloadRecovery
    {
        public enum Action { None, RequestNativeReload, Refill }

        const int GraceMs = 2000, ExpiryMs = 5000;
        int _ped, _mount, _entity, _clip, _capacity, _total;
        uint _weapon, _ammoType;
        long _requestedAt;
        long? _nativeTaskAt;
        public bool Active { get; private set; }

        public void Reset() => Active = false;

        public Action Update(int ped, int entity, uint weapon, uint ammoType, int clip, int capacity, int total,
            long now, bool pressed, bool reloading, GuestReloadMode mode, int mount = 0)
        {
            long elapsed = now - _requestedAt;
            if (mode == GuestReloadMode.Off || ped == 0 || entity == 0 || weapon == 0 || ammoType == 0 ||
                clip < 0 || capacity <= clip || total <= clip)
            {
                Reset();
                return Action.None;
            }
            if (ped != _ped || mount != _mount || entity != _entity || weapon != _weapon || ammoType != _ammoType ||
                clip != _clip || capacity != _capacity || total != _total || elapsed < 0 || elapsed > ExpiryMs) Reset();
            if (!Active)
            {
                if (!pressed) return Action.None;
                _ped = ped; _mount = mount; _entity = entity; _weapon = weapon; _ammoType = ammoType;
                _clip = clip; _capacity = capacity; _total = total; _requestedAt = now;
                _nativeTaskAt = null;
                Active = true;
                return Action.None;
            }
            if (elapsed < GraceMs) return Action.None;
            if (!reloading && !_nativeTaskAt.HasValue)
            {
                _nativeTaskAt = now;
                return Action.RequestNativeReload;
            }
            // Riders may retry the native task once. Never clear a rider's
            // animation or modify inventory while the horse is under control.
            if (mount != 0) return Action.None;
            // Only the old full-clip fallback can edit ammo. Give a running
            // animation, including a task we just issued, time to advance.
            if (mode != GuestReloadMode.NativeTaskAndRefill || total < capacity || elapsed < 2 * GraceMs ||
                (_nativeTaskAt.HasValue && now - _nativeTaskAt.Value < GraceMs)) return Action.None;
            Reset();
            return Action.Refill;
        }
    }
}
