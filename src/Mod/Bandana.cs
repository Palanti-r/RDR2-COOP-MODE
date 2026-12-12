using RDR2.Native;

namespace RDR2Coop.Mod
{
    static class Bandana
    {
        public static bool TryWear(int ped, bool raised)
        {
            // femga/rdr3_discoveries, peds_customization/wearable_states.lua:
            // KIT_BANDANA is male SP. The female 401 item uses the MP catalogue.
            bool female = !PED.IS_PED_MALE(ped);
            bool mp = female;
            uint item = MISC.GET_HASH_KEY(female ? "CLOTHING_ITEM_F_NECKWEAR_401_TINT_000" : "KIT_BANDANA");
            uint up = MISC.GET_HASH_KEY("MASK_UP"), down = MISC.GET_HASH_KEY("BASE");
            // The net48 wrapper lacks the two wearable state queries.
            int count = Function.Call<int>(0xFFCC2DB2D9953401UL, item, female, mp);
            bool canRaise = false, canLower = false;
            for (int i = 0; i < count; i++)
            {
                uint state = Function.Call<uint>(0x6243635AF2F1B826UL, item, i, female, mp);
                canRaise |= state == up;
                canLower |= state == down;
            }
            if (!canRaise || !canLower) return false;

            // Match the story wardrobe's order. Never reset the guest's outfit.
            PED._APPLY_SHOP_ITEM_TO_PED(ped, item, false, mp, false);
            PED._UPDATE_SHOP_ITEM_WEARABLE_STATE(ped, item, raised ? up : down, 0, mp, 1);
            PED._0xAAB86462966168CE(ped, mp); // _SET_ACTIVE_META_PED_COMPONENTS_UPDATED
            PED._UPDATE_PED_VARIATION(ped, false, true, true, true, false);
            return true;
        }
    }
}
