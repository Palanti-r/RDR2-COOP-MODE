using System;

namespace RDR2Coop.Net
{
    // Conservative recovery: a persistent empty NPC outfit, never a transient
    // change during a native activity. No native calls in this policy.
    public sealed class GuestOutfitRecovery
    {
        public const long EmptyForMs = 2000, RetryMs = 10000;
        public const int MaxMenuPresets = 256;
        public static bool ValidPreset(int index, int count) => index >= 0 && index < count && index < MaxMenuPresets;
        // A preview can only equip the currently selected NPC's own model.
        public static bool CanWearModel(uint actual, uint preview, uint selected, bool npc) =>
            npc && preview != 0 && actual == preview && selected == preview;

        public static int CyclePreset(int index, int count, int direction)
        {
            count = Math.Min(MaxMenuPresets, count);
            if (count <= 0) return 0;
            if (!ValidPreset(index, count)) index = 0;
            return (index + count + Math.Sign(direction)) % count;
        }

        int _handle;
        uint _model;
        long _emptySince = -1, _retryAt;

        public bool ShouldRepair(int handle, uint model, bool safe, int components, long now)
        {
            if (handle != _handle || model != _model)
            {
                _handle = handle; _model = model; _emptySince = -1; _retryAt = 0;
            }
            if (!safe || handle == 0 || model == 0 || components < 0)
            { _emptySince = -1; return false; }
            if (components != 0) { _emptySince = -1; return false; }
            if (_emptySince < 0) _emptySince = now;
            if (now < _retryAt || now - _emptySince < EmptyForMs) return false;
            _emptySince = -1; _retryAt = now + RetryMs;
            return true;
        }

        public void Reset()
        { _handle = 0; _model = 0; _emptySince = -1; _retryAt = 0; }
    }
}
