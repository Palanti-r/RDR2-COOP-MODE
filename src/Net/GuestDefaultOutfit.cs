namespace RDR2Coop.Net
{
    // One explicit default-outfit request per selection or completed model swap.
    // Wait for a stable, safe ped; do not continually replace populated clothes.
    public sealed class GuestDefaultOutfit
    {
        public enum Decision { Wait, Equip, Unavailable }
        public const long SettleMs = 500, PresetWaitMs = 5000;
        uint _model;
        int _handle;
        public int Preset { get; private set; }
        long _safeSince = -1;

        public bool PendingFor(uint model) => model != 0 && _model == model;

        public void Request(uint model, int preset = CharacterPolicy.DefaultOutfitPreset)
        {
            _model = model;
            Preset = preset;
            _handle = 0;
            _safeSince = -1;
        }

        public Decision Observe(int handle, uint actual, bool safe, int presets, long now)
        {
            if (!PendingFor(actual) || handle == 0 || !safe)
            {
                _handle = 0;
                _safeSince = -1;
                return Decision.Wait;
            }
            if (_handle != handle || _safeSince < 0)
            {
                _handle = handle;
                _safeSince = now;
            }
            long elapsed = now - _safeSince;
            if (elapsed < SettleMs) return Decision.Wait;
            if (GuestOutfitRecovery.ValidPreset(Preset, presets))
            {
                Clear();
                return Decision.Equip;
            }
            if (elapsed < PresetWaitMs) return Decision.Wait;
            Clear();
            return Decision.Unavailable;
        }

        public void Clear() => Request(0);
    }
}
