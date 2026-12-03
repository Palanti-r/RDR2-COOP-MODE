using System;
using System.Globalization;

namespace RDR2Coop.Net
{
    // Stable wire IDs: append new items; never reorder.
    public static class ItemGift
    {
        public const int MaxQuantity = 5;
        public const float TransferRange = 2f;
        public static readonly string[] Names = { "Canned corned beef", "Baked beans", "Bread", "Canned peaches", "Canned pineapple", "Canned salmon", "Health cure", "Snake oil", "Carrot", "Crackers" };
        public static readonly string[] Keys = { "CONSUMABLE_CORNEDBEEF_CAN", "CONSUMABLE_BAKED_BEANS_CAN", "CONSUMABLE_BREAD_CHUNK", "CONSUMABLE_PEACHES_CAN", "CONSUMABLE_PINEAPPLES_CAN", "CONSUMABLE_SALMON_CAN", "CONSUMABLE_MEDICINE", "CONSUMABLE_SNAKE_OIL", "CONSUMABLE_CARROT", "CONSUMABLE_CRACKERS" };
        public static bool Valid(int item, int count) => item >= 0 && item < Keys.Length && count > 0 && count <= MaxQuantity;
        public static bool Near(Vec3 a, Vec3 b) => Vec3.Distance(a, b) <= TransferRange;
        public static bool Nonce(string s) => Guid.TryParseExact(s, "N", out _);
        public static bool Number(string s, out int n) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
    }
}
