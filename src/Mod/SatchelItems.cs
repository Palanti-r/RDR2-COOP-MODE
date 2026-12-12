using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    // Story-mode inventory. Four eight-byte slots per script GUID.
    // Native signatures: https://noloxoyt.github.io/RRDR2/inventory.html
    static class SatchelItems
    {
        const int Inventory = 1;
        static uint Hash(string s) => MISC.GET_HASH_KEY(s);
        static uint Key(int item) => Hash(ItemGift.Keys[item]);
        public static int Count(int item)
        {
            if (!ItemGift.Valid(item, 1)) return 0;
            if (ItemGift.IsAmmo(item)) return WEAPON.GET_PED_AMMO_BY_TYPE(PLAYER.PLAYER_PED_ID(), Key(item));
            return Function.Call<int>(0xE787F05DFC977BDEUL, Inventory, Key(item), false);
        }
        // Story Mode native _INVENTORY_USE_SATCHEL_ITEM. It returns void:
        // requesting use is not proof of consumption or an applied core effect.
        // Leave the native game's own consumption/effects to the game.
        public static bool RequestUse(int item)
        {
            if (!ItemGift.Valid(item, 1) || ItemGift.IsAmmo(item) || Count(item) <= 0) return false;
            Function.Call(0x46743BBFEDBC859EUL, Inventory, Key(item), false);
            return true;
        }

        public static int Take(int item, int count)
        {
            if (!ItemGift.Valid(item, count)) return 0;
            int before = Count(item);
            if (before < count) return 0;
            if (ItemGift.IsAmmo(item))
                WEAPON._REMOVE_AMMO_FROM_PED_BY_TYPE(PLAYER.PLAYER_PED_ID(), Key(item), count, 0xAD5377D4u);
            else
                Function.Call<bool>(0xB4158C8C9A3B5DCEUL, Inventory, Key(item), count, 0xAD5377D4u);
            return System.Math.Max(0, System.Math.Min(count, before - Count(item)));
        }

        public static unsafe int Add(int item, int count)
        {
            if (!ItemGift.Valid(item, count)) return 0;
            if (ItemGift.IsAmmo(item))
            {
                int owned = Count(item);
                WEAPON._ADD_AMMO_TO_PED_BY_TYPE(PLAYER.PLAYER_PED_ID(), Key(item), count, 0x2CD419DCu);
                return System.Math.Max(0, System.Math.Min(count, Count(item) - owned));
            }
            uint key = Key(item), slot = Hash("SLOTID_SATCHEL");
            if (!Function.Call<bool>(0x780C5B9AE2819807UL, key, slot)) return 0;
            ulong* empty = stackalloc ulong[4];
            ulong* parent = stackalloc ulong[4];
            ulong* guid = stackalloc ulong[4];
            for (int i = 0; i < 4; i++) empty[i] = parent[i] = guid[i] = 0;
            if (!Function.Call<bool>(0x886DFD3E185C8A89UL, Inventory, new InputArgument((ulong)empty), Hash("CHARACTER"), Hash("SLOTID_NONE"), new InputArgument((ulong)parent))) return 0;
            if (!Function.Call<bool>(0xB881CA836CC4B6D4UL, new InputArgument((ulong)parent))) return 0;
            Function.Call<bool>(0x886DFD3E185C8A89UL, Inventory, new InputArgument((ulong)parent), key, slot, new InputArgument((ulong)guid));
            int before = Count(item);
            Function.Call<bool>(0xCB5D11F9508A928DUL, Inventory, new InputArgument((ulong)guid), new InputArgument((ulong)parent), key, slot, count, 0x2CD419DCu);
            return System.Math.Max(0, System.Math.Min(count, Count(item) - before));
        }
    }
}
