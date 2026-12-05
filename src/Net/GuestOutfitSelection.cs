namespace RDR2Coop.Net
{
    // A player's explicit preset outranks the automatic model default.
    // The signature guard recognizes a return to the previous outfit, not
    // arbitrary changes (e.g. hats, grooming or story wardrobe activity).
    public sealed class GuestOutfitSelection
    {
        public const long ResetDwellMs = 1000, RetryMs = 5000;
        uint _model, _previousLook;
        int _preset;
        bool _observedChange;
        long _resetSince = -1, _retryAt;

        public int PresetFor(uint model) =>
            model != 0 && model == _model ? _preset : CharacterPolicy.DefaultOutfitPreset;

        public bool HasSelection(uint model) => model != 0 && model == _model;

        public void Choose(uint model, int preset, uint previousLook, long now)
        {
            _model = model;
            _preset = preset;
            _previousLook = previousLook;
            _observedChange = false;
            _resetSince = -1;
            _retryAt = now + RetryMs;
        }

        public void KeepOnly(uint model)
        {
            if (_model != model) Clear();
        }

        public void SuspendLookGuard()
        {
            _previousLook = 0;
            _observedChange = false;
            _resetSince = -1;
        }

        public bool ShouldRestore(uint model, bool safe, uint signature, long now)
        {
            if (!safe || !HasSelection(model) || _previousLook == 0 || signature == 0)
            { _resetSince = -1; return false; }
            if (signature != _previousLook)
            {
                _observedChange = true;
                _resetSince = -1;
                return false;
            }
            if (!_observedChange) return false;
            if (_resetSince < 0) _resetSince = now;
            if (now < _retryAt || now - _resetSince < ResetDwellMs) return false;
            _observedChange = false; // re-arm only after a visible change
            _resetSince = -1;
            _retryAt = now + RetryMs;
            return true;
        }

        public void Clear()
        {
            _model = 0;
            _preset = CharacterPolicy.DefaultOutfitPreset;
            SuspendLookGuard();
            _retryAt = 0;
        }
    }
}
