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
        bool _failed;
        public void Reset() => _request.Reset();

        public unsafe void Tick(Ped ped, long now, GuestReloadMode mode, bool safe)
        {
            if (_failed || !safe)
            {
                Reset();
                return;
            }
            bool pressed = PAD.IS_CONTROL_JUST_PRESSED(0, Reload);
            if (!pressed && !_request.Active) return;
            try
            {
                int handle = ped.Handle;
                if (PED.IS_PED_SHOOTING(handle) || PED.IS_PED_USING_ANY_SCENARIO(handle) || PED.IS_PED_IN_MELEE_COMBAT(handle))
                { Reset(); return; }
                uint weapon = 0;
                // Do not touch holstered guns, bows or a dual-wield inventory.
                if (!WEAPON.GET_CURRENT_PED_WEAPON(handle, &weapon, true, 0, false)
                    || !WEAPON.IS_WEAPON_A_GUN(weapon) || WEAPON.IS_WEAPON_BOW(weapon)
                    || WEAPON.GET_CURRENT_PED_WEAPON_ENTITY_INDEX(handle, 1) != 0)
                { Reset(); return; }
                int entity = WEAPON.GET_CURRENT_PED_WEAPON_ENTITY_INDEX(handle, 0);
                if (entity == 0) { Reset(); return; }
                uint ammoType = WEAPON.GET_PED_AMMO_TYPE_FROM_WEAPON(handle, weapon);
                int clip = 0;
                if (!WEAPON.GET_AMMO_IN_CLIP(handle, &clip, weapon)) { Reset(); return; }
                int capacity = Function.Call<int>(0xA38DCFFCEA8962FAUL, handle, weapon, true); // GET_MAX_AMMO_IN_CLIP
                int total = Function.Call<int>(0x015A522136D7F951UL, handle, weapon); // GET_AMMO_IN_PED_WEAPON
                bool reloading = _request.Active && PED.IS_PED_RELOADING(handle);
                var action = _request.Update(handle, entity, weapon, ammoType, clip, capacity, total, now, pressed, reloading, mode);
                if (action == GuestReloadRecovery.Action.None) return;
                if (action == GuestReloadRecovery.Action.RequestNativeReload)
                {
                    TASK.TASK_RELOAD_WEAPON(handle, true);
                    CoopScript.Log($"guest_reload_retry model={ENTITY.GET_ENTITY_MODEL(handle):X8} weapon={weapon:X8} clip={clip} total={total} mode={mode}");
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
