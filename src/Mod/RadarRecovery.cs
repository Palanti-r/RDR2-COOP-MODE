// Experimental recovery for a compass-like blank radar in normal gameplay
// when the native satchel and full map still render correctly. No network state,
// permanent HUD contexts, map exploration, or saved game preferences are changed.
using System;
using RDR2.Native;

namespace RDR2Coop.Mod
{
    sealed class RadarRecovery
    {
        const uint RevealHud = 0xFBE3143F; // HUD context InputRevealHud
        const ulong SatchelActive = 0x25B7A0206BDFAC76UL; // IS_UIAPP_ACTIVE_BY_HASH
        const ulong RadarPreference = 0x81E47F0EE1F2B21EUL;
        const ulong RadarHidden = 0x1B82FD5FFA4D666EUL;
        const ulong RadarHiddenByScript = 0x66F35DD9D2B58579UL;
        const ulong InteriorFromEntity = 0xB417689857646F61UL;
        const ulong RadarAsExteriorThisFrame = 0xA8EBBAE986FB5457UL;
        const ulong EnableContextThisFrame = 0xC9CAEAEEC1256E54UL;

        public bool Enabled { get; private set; }
        string _lastState;

        public void Toggle()
        {
            Enabled = !Enabled;
            _lastState = null;
            CoopScript.Log("minimap recovery: " + (Enabled ? "enabled for this game session" : "disabled"));
        }

        public void Tick(bool safe, int ped)
        {
            if (!Enabled) return;
            try
            {
                if (!safe || ped == 0) { Report("paused: not safe free roam"); return; }
                if (Function.Call<bool>(SatchelActive, MISC.GET_HASH_KEY("satchel")))
                { Report("paused: native satchel"); return; }
                if (Function.Call<int>(InteriorFromEntity, ped) != 0)
                { Report("paused: interior"); return; }
                if (!Function.Call<bool>(RadarPreference))
                { Report("paused: game radar preference off"); return; }
                if (HUD.IS_HUD_HIDDEN())
                { Report("paused: game HUD hidden"); return; }

                bool hidden = Function.Call<bool>(RadarHidden);
                bool scriptHidden = Function.Call<bool>(RadarHiddenByScript);
                Report($"active: radar_hidden={hidden} script_hidden={scriptHidden}");

                // Frame-scoped overrides only. Turning the option off or
                // entering a blocked context immediately returns HUD control
                // to the game. Do not clear the game's fog or set a zoom.
                Function.Call(EnableContextThisFrame, RevealHud);
                Function.Call(RadarAsExteriorThisFrame);
            }
            catch (Exception ex) when (ex.GetType().Name != "ScriptAbortedException")
            {
                Enabled = false;
                CoopScript.Log("minimap recovery disabled after native failure: " + ex.Message);
            }
        }

        void Report(string state)
        {
            if (_lastState == state) return;
            _lastState = state;
            CoopScript.Log("minimap recovery: " + state);
        }
    }
}
