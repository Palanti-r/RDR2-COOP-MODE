using System;
using RDR2;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    // An NPC player may drop a reload input before starting the game task.
    // Native reference: https://www.rdr2mods.com/nativedb/index/_namespace83/_0x0a2ab7b7abc055f4/
    sealed class GuestReloadFix
    {
        const uint Reload = 0xE30CD707; // INPUT_RELOAD (respects the player's mapping)
        readonly GuestReloadRecovery _request = new GuestReloadRecovery();
        readonly ReloadSkipLog _skip = new ReloadSkipLog();
        bool _failed;

        public void Reset() => _request.Reset();

        // guest_reload_skip names the gate that dropped the attempt: every dropped
        // reload press logs once, idle gate changes at most every two seconds.
        // blocked is the caller's first failing guest-role gate (see CoopScript.GuestBlockReason).
        void NoteSkip(long now, string reason, bool pressed)
        {
            var log = _skip.Record(now, reason, pressed);
            if (log != null) CoopScript.Log("guest_reload_skip reason=" + log);
        }

        public unsafe void Tick(Ped ped, long now, GuestReloadMode mode, string blocked, string model)
        {
            if (_failed) { Reset(); NoteSkip(now, "disabled_this_session", false); return; }
            bool pressed = PAD.IS_CONTROL_JUST_PRESSED(0, Reload);
            if (blocked != null) { Reset(); NoteSkip(now, blocked, pressed); return; }
            // Some NPC profiles suppress the mapped reload control. Read it only
            // after the free-roam checks and never consume chat input.
            if (Chat.Typing)
            { Reset(); NoteSkip(now, "text_input", pressed); return; }
            if (!pressed && PAD.IS_DISABLED_CONTROL_JUST_PRESSED(0, Reload))
            {
                if (MISC.UPDATE_ONSCREEN_KEYBOARD() == 0)
                { Reset(); NoteSkip(now, "text_input", true); return; }
                pressed = true;
                CoopScript.Log("guest_reload_input model=" + model + " source=disabled_control");
            }
            if (!pressed && !_request.Active) return;
            try
            {
                int handle = ped.Handle;
                int mount = 0;
                if (PED.IS_PED_ON_MOUNT(handle))
                {
                    mount = PED.GET_MOUNT(handle);
                    if (!Peds.Exists(mount) || !PED.IS_PED_FULLY_ON_MOUNT(handle, false))
                    { Reset(); NoteSkip(now, "mount_transition", pressed); return; }
                    if (RideDouble.With != 0 || PED._GET_RIDER_OF_MOUNT(mount, false) != handle)
                    { Reset(); NoteSkip(now, "mount_passenger", pressed); return; }
                }
                if (PED.IS_PED_SHOOTING(handle)) { Reset(); NoteSkip(now, "ped_shooting", pressed); return; }
                if (PED.IS_PED_USING_ANY_SCENARIO(handle)) { Reset(); NoteSkip(now, "scenario_active", pressed); return; }
                if (PED.IS_PED_IN_MELEE_COMBAT(handle)) { Reset(); NoteSkip(now, "melee_combat", pressed); return; }
                uint weapon = 0;
                // Do not touch holstered guns, bows or a dual-wield inventory.
                if (!WEAPON.GET_CURRENT_PED_WEAPON(handle, &weapon, true, 0, false) || !WEAPON.IS_WEAPON_A_GUN(weapon))
                { Reset(); NoteSkip(now, "no_drawn_gun", pressed); return; }
                if (WEAPON.IS_WEAPON_BOW(weapon)) { Reset(); NoteSkip(now, "bow_drawn", pressed); return; }
                if (WEAPON.GET_CURRENT_PED_WEAPON_ENTITY_INDEX(handle, 1) != 0) { Reset(); NoteSkip(now, "offhand_weapon", pressed); return; }
                int entity = WEAPON.GET_CURRENT_PED_WEAPON_ENTITY_INDEX(handle, 0);
                if (entity == 0) { Reset(); NoteSkip(now, "no_weapon_entity", pressed); return; }
                uint ammoType = WEAPON.GET_PED_AMMO_TYPE_FROM_WEAPON(handle, weapon);
                int clip = 0;
                if (!WEAPON.GET_AMMO_IN_CLIP(handle, &clip, weapon)) { Reset(); NoteSkip(now, "clip_read_failed", pressed); return; }
                int capacity = Function.Call<int>(0xA38DCFFCEA8962FAUL, handle, weapon, true); // GET_MAX_AMMO_IN_CLIP
                int total = Function.Call<int>(0x015A522136D7F951UL, handle, weapon); // GET_AMMO_IN_PED_WEAPON
                // Same gate as GuestReloadRecovery.Update: a full clip or no spare ammo needs nothing.
                if (capacity <= clip || total <= clip)
                { Reset(); NoteSkip(now, $"ammo clip={clip} capacity={capacity} total={total}", pressed); return; }
                bool reloading = _request.Active && PED.IS_PED_RELOADING(handle);
                bool wasActive = _request.Active;
                var action = _request.Update(handle, entity, weapon, ammoType, clip, capacity, total, now, pressed, reloading, mode, mount);
                if (action == GuestReloadRecovery.Action.None)
                {
                    if (pressed && !wasActive && _request.Active)   // the press was accepted: proves input detection works
                        CoopScript.Log($"guest_reload_request model={ENTITY.GET_ENTITY_MODEL(handle):X8} weapon={weapon:X8} clip={clip} total={total} capacity={capacity} mode={mode} mount={mount}");
                    NoteSkip(now, null, false);   // every gate open: the skip memory clears
                    return;
                }
                if (action == GuestReloadRecovery.Action.RequestNativeReload)
                {
                    TASK.TASK_RELOAD_WEAPON(handle, true);
                    CoopScript.Log($"guest_reload_retry model={ENTITY.GET_ENTITY_MODEL(handle):X8} weapon={weapon:X8} entity={entity} clip={clip} total={total} mode={mode} mount={mount}");
                    return;
                }

                // Cancel only the stalled secondary reload task; never clear all
                // tasks or replace the ped. Let the native manage its inventory.
                int pool = WEAPON.GET_PED_AMMO_BY_TYPE(handle, ammoType);
                if (pool < 0) return;
                if (reloading)
                    Function.Call(0x176CECF6F920D707UL, handle); // CLEAR_PED_SECONDARY_TASK
                Function.Call(0x0A2AB7B7ABC055F4UL, handle); // _REFILL_AMMO_IN_CURRENT_PED_WEAPON

                int afterTotal = Function.Call<int>(0x015A522136D7F951UL, handle, weapon);
                int afterPool = WEAPON.GET_PED_AMMO_BY_TYPE(handle, ammoType);
                if (afterTotal > total || afterPool > pool)
                {
                    // Unexpected native ammo creation: restore the previous ammo
                    // pool and stop trying for this session rather than grant ammo.
                    WEAPON.SET_PED_AMMO_BY_TYPE(handle, ammoType, pool);
                    _failed = true;
                    CoopScript.Log("guest_reload_recovery disabled: native increased ammunition");
                }
                int afterClip = 0;
                bool read = WEAPON.GET_AMMO_IN_CLIP(handle, &afterClip, weapon);
                CoopScript.Log($"guest_reload_recovery weapon={weapon:X8} clip_before={clip} clip_after={(read ? afterClip : -1)} total_before={total} total_after={afterTotal} pool_before={pool} pool_after={afterPool} disabled={_failed}");
            }
            catch (Exception ex)
            {
                Reset();
                _failed = true;
                CoopScript.Log("guest_reload_recovery disabled: " + ex.GetType().Name);
            }
        }
    }
}
