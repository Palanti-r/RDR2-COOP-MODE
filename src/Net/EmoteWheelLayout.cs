using System;

namespace RDR2Coop.Net
{
    // Geometry shared by the renderer and pure tests. Slots match WheelSlot:
    // zero at twelve o'clock, then clockwise. Rim IDs follow normal slot IDs.
    public static class EmoteWheelLayout
    {
        public const int OuterRadius = 184, InnerRadius = 76, HubRadius = 70;
        public const int RimWidth = 8, Outside = -2, Hub = -1;
        public const float HalfGap = 4.5f;

        public struct Slot
        {
            public readonly string Texture;
            public readonly float X, Y, Width, Height, Rotation;
            public Slot(string texture, float x, float y, float width, float height, float rotation)
            { Texture = texture; X = x; Y = y; Width = width; Height = height; Rotation = rotation; }
        }

        // Native hud_quick_select textures are individual cropped slots, not
        // full-wheel images. Place their centres in the same clockwise order
        // as the input selector. Reuse matching lower-half textures by rotation.
        // Geometry based on the 1280x720 game HUD grid, before aspect correction.
        static readonly Slot[] Slots =
        {
            new Slot("radial_slot_bg_8_4", 0, -143, 128, 82, 180),
            new Slot("radial_slot_bg_8_3", 104, -104, 112, 112, -90),
            new Slot("radial_slot_bg_8_2", 143, 0, 80, 126, 0),
            new Slot("radial_slot_bg_8_3", 104, 104, 112, 112, 0),
            new Slot("radial_slot_bg_8_4", 0, 143, 128, 82, 0),
            new Slot("radial_slot_bg_8_5", -104, 104, 112, 112, 0),
            new Slot("radial_slot_bg_8_6", -143, 0, 80, 126, 0),
            new Slot("radial_slot_bg_8_5", -104, -104, 112, 112, 90)
        };
        public static int SlotCount => Slots.Length;
        public static Slot At(int index) => Slots[index];
        public static int Region(float x, float y)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (!(r < OuterRadius)) return Outside;
            if (r <= HubRadius) return Hub;
            if (r < InnerRadius) return Outside;
            int count = EmoteList.All.Length;
            double sector = 2.0 * Math.PI / count;
            double angle = Math.Atan2(x, -y) / sector;
            int slot = (int)Math.Floor(angle + 0.5);
            double distance = Math.Sin((0.5 - Math.Abs(angle - slot)) * sector) * r;
            if (distance < HalfGap) return Outside;
            int id = (slot + count) % count;
            return r >= OuterRadius - RimWidth ? id + count : id;
        }
    }
}
