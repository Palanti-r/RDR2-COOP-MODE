namespace RDR2Coop.Net
{
    // A native preset request can leave the old components visible while the
    // next outfit streams. Require consecutive samples from the same preset.
    public sealed class GuestOutfitPreview
    {
        public const int SettleMs = 500;
        int _preset = -1, _components;
        uint _outfit;
        long _since;

        public void Reset() => _preset = -1;

        public bool Observe(int preset, uint outfit, bool renderable, int components, long now)
        {
            if (preset < 0 || !renderable || components <= 1)
            {
                Reset();
                return false;
            }
            if (_preset != preset || _components != components || _outfit != outfit)
            {
                _preset = preset;
                _components = components;
                _outfit = outfit;
                _since = now;
            }
            return now - _since >= SettleMs;
        }

        // A remote puppet is reset before applying tags. Do not send a
        // truncated NPC snapshot that would strip its existing components.
        public static bool CompleteSnapshot(int components, int tags) =>
            components > 1 && components <= Appearance.MaxTags && tags == components;
    }
}
