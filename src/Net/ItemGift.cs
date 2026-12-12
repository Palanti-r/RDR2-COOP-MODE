using System;
using System.Globalization;

namespace RDR2Coop.Net
{
    // Stable wire IDs: append new items; never reorder.
    public static class ItemGift
    {
        public const int MaxQuantity = 5;
        public const float TransferRange = 2f;
        static readonly (string Name, string Key, string Icon)[] Catalog =
        {
            ("Canned corned beef", "CONSUMABLE_CORNEDBEEF_CAN", null),
            ("Baked beans", "CONSUMABLE_BAKED_BEANS_CAN", null),
            ("Bread", "CONSUMABLE_BREAD_CHUNK", null),
            ("Canned peaches", "CONSUMABLE_PEACHES_CAN", null),
            ("Canned pineapple", "CONSUMABLE_PINEAPPLES_CAN", null),
            ("Canned salmon", "CONSUMABLE_SALMON_CAN", null),
            ("Health cure", "CONSUMABLE_MEDICINE", null),
            ("Snake oil", "CONSUMABLE_SNAKE_OIL", null),
            ("Carrot", "CONSUMABLE_CARROT", null),
            ("Crackers", "CONSUMABLE_CRACKERS", null),
            ("Revolver regular", "AMMO_REVOLVER", "ammo_bullet_normal"),
            ("Revolver express", "AMMO_REVOLVER_EXPRESS", "ammo_bullet_express"),
            ("Revolver high velocity", "AMMO_REVOLVER_HIGH_VELOCITY", "ammo_bullet_high_velocity"),
            ("Revolver split point", "AMMO_REVOLVER_SPLIT_POINT", "ammo_bullet_split_point"),
            ("Revolver explosive", "AMMO_REVOLVER_EXPRESS_EXPLOSIVE", "ammo_bullet_explosive"),
            ("Pistol regular", "AMMO_PISTOL", "ammo_bullet_normal"),
            ("Pistol express", "AMMO_PISTOL_EXPRESS", "ammo_bullet_express"),
            ("Pistol high velocity", "AMMO_PISTOL_HIGH_VELOCITY", "ammo_bullet_high_velocity"),
            ("Pistol split point", "AMMO_PISTOL_SPLIT_POINT", "ammo_bullet_split_point"),
            ("Pistol explosive", "AMMO_PISTOL_EXPRESS_EXPLOSIVE", "ammo_bullet_explosive"),
            ("Repeater regular", "AMMO_REPEATER", "ammo_bullet_normal"),
            ("Repeater express", "AMMO_REPEATER_EXPRESS", "ammo_bullet_express"),
            ("Repeater high velocity", "AMMO_REPEATER_HIGH_VELOCITY", "ammo_bullet_high_velocity"),
            ("Repeater split point", "AMMO_REPEATER_SPLIT_POINT", "ammo_bullet_split_point"),
            ("Repeater explosive", "AMMO_REPEATER_EXPRESS_EXPLOSIVE", "ammo_bullet_explosive"),
            ("Rifle regular", "AMMO_RIFLE", "ammo_bullet_normal"),
            ("Rifle express", "AMMO_RIFLE_EXPRESS", "ammo_bullet_express"),
            ("Rifle high velocity", "AMMO_RIFLE_HIGH_VELOCITY", "ammo_bullet_high_velocity"),
            ("Rifle split point", "AMMO_RIFLE_SPLIT_POINT", "ammo_bullet_split_point"),
            ("Rifle explosive", "AMMO_RIFLE_EXPRESS_EXPLOSIVE", "ammo_bullet_explosive"),
            ("Varmint (.22)", "AMMO_22", "ammo_bullet_normal"),
            ("Shotgun shells", "AMMO_SHOTGUN", null),
            ("Shotgun slugs", "AMMO_SHOTGUN_SLUG", null),
            ("Incendiary shells", "AMMO_SHOTGUN_BUCKSHOT_INCENDIARY", null),
            ("Explosive slugs", "AMMO_SHOTGUN_SLUG_EXPLOSIVE", null),
            ("Arrows", "AMMO_ARROW", null),
            ("Improved arrows", "AMMO_ARROW_IMPROVED", null),
            ("Small game arrows", "AMMO_ARROW_SMALL_GAME", null),
            ("Fire arrows", "AMMO_ARROW_FIRE", null),
            ("Poison arrows", "AMMO_ARROW_POISON", null),
            ("Dynamite arrows", "AMMO_ARROW_DYNAMITE", null),
        };

        public static readonly string[] Names = Array.ConvertAll(Catalog, entry => entry.Name);
        public static readonly string[] Keys = Array.ConvertAll(Catalog, entry => entry.Key);
        public static string Icon(int item) => Catalog[item].Icon ?? Keys[item].ToLowerInvariant();
        public static bool IsAmmo(int item) => Valid(item, 1) && Keys[item].StartsWith("AMMO_", StringComparison.Ordinal);
        public static bool Valid(int item, int count) => item >= 0 && item < Keys.Length && count > 0 && count <= MaxQuantity;
        public static bool Near(Vec3 a, Vec3 b) => Vec3.Distance(a, b) <= TransferRange;
        public static bool Nonce(string s) => Guid.TryParseExact(s, "N", out _);
        public static bool Number(string s, out int n) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
    }
}
