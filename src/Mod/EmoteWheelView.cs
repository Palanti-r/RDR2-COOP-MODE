using System;
using System.Drawing;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    static class EmoteWheelView
    {
        const int OuterRadius = EmoteWheelLayout.OuterRadius;
        const float CenterX = 640f, CenterY = 342f;
        const string IconDictionary = "multiwheel_emotes";
        const string SlotDictionary = "hud_quick_select";
        const string CenterDictionary = "hud_radial_menu";
        static readonly Color Segment = Color.FromArgb(224, 8, 8, 9);
        static readonly Color Center = Color.FromArgb(205, 20, 20, 21);
        static readonly Color Highlight = Color.FromArgb(247, 34, 28, 27);
        static readonly Color Red = Color.FromArgb(255, 193, 26, 24);
        static readonly Color Ivory = Color.FromArgb(255, 245, 242, 232);
        static readonly Color Muted = Color.FromArgb(145, 185, 181, 173);
        static readonly Color Accent = Color.FromArgb(255, 255, 246, 225);

        // Same eight real game textures as the original wheel, in wire-ID order.
        // Reference: femga/rdr3_discoveries, multiwheel_emotes texture catalogue.
        static readonly string[] Icons =
        {
            "emote_greet_gentlewave", "emote_greet_tip_hat", "emote_action_point", "emote_greet_get_over_here",
            "emote_reaction_applause", "emote_reaction_jovial_laugh", "emote_reaction_nod_head", "emote_reaction_shake_head"
        };
        static readonly string[] Labels = { "Wave", "Tip hat", "Point", "Come here", "Clap", "Laugh", "Yes", "No" };

        public static void Draw(int selected, Func<int, bool> unavailable, string controls)
        {
            Ui.Centered(true, preserveAspect: true);
            try
            {
                var emotes = EmoteList.All;
                // Load the native dictionaries independently. Previously the wheel
                // submitted hundreds of DRAW_RECT calls before its icon sprites.
                // Native textured slots now take at most nine draws per frame.
                bool slotsReady = Ui.SpriteReady(SlotDictionary);
                bool iconsReady = Ui.SpriteReady(IconDictionary);
                bool centerReady = Ui.SpriteReady(CenterDictionary);

                for (int i = 0; i < EmoteWheelLayout.SlotCount; i++)
                {
                    var slot = EmoteWheelLayout.At(i);
                    float x = CenterX + slot.X, y = CenterY + slot.Y;
                    if (slotsReady)
                    {
                        DrawSlot(slot, x, y, 1f, i == selected ? Red : Segment);
                        if (i == selected)
                        {
                            // A dark inset leaves a narrow red outer accent.
                            DrawSlot(slot, x - slot.X * 0.018f, y - slot.Y * 0.018f, 0.94f, Highlight);
                        }
                    }
                    else
                    {
                        // Bounded loading fallback: never flood the HUD draw queue.
                        Ui.Box(x - 34f, y - 34f, 68f, 68f, i == selected ? Red : Segment);
                    }
                }

                if (centerReady)
                    Ui.SpriteLoaded(CenterDictionary, "radial_menu_center_bg", CenterX - 72f, CenterY - 72f, 144f, 144f, Center);
                else
                    Ui.Box(CenterX - 65f, CenterY - 57f, 130f, 114f, Center);

                Ui.Box(CenterX - 100f, CenterY - OuterRadius - 43f, 200f, 30f, Segment);
                TextCentered("EMOTES", CenterX, CenterY - OuterRadius - 39f, 0.39f, Ivory, Ui.TitleFont);
                Ui.Box(CenterX - 100f, CenterY - OuterRadius - 14f, 200f, 2f, Red);

                for (int i = 0; i < Math.Min(emotes.Length, EmoteWheelLayout.SlotCount); i++)
                {
                    var slot = EmoteWheelLayout.At(i);
                    float x = CenterX + slot.X, y = CenterY + slot.Y;
                    bool blocked = unavailable(i);
                    Color color = blocked ? Muted : i == selected ? Accent : Ivory;
                    float size = i == selected ? 56f : 50f;
                    if (iconsReady && i < Icons.Length)
                    {
                        Ui.SpriteLoaded(IconDictionary, Icons[i], x - size / 2f, y - size / 2f - 6f, size, size, color);
                        // A short label remains readable if a game build lacks a
                        // particular texture even though its dictionary is loaded.
                        TextCentered(Labels[i], x, y + 20f, 0.24f, color);
                    }
                    else
                        TextCentered(i < Labels.Length ? Labels[i] : emotes[i].Label, x, y - 9f, 0.29f, color);
                }

                string label = selected < 0 || selected >= emotes.Length ? "Choose an emote" : emotes[selected].Label;
                var lines = Ui.Wrap(label, 15);
                float yLabel = CenterY - 16f - (lines.Count - 1) * 9f;
                foreach (string line in lines)
                {
                    TextCentered(line, CenterX, yLabel, 0.35f, selected < 0 ? Ivory : Accent);
                    yLabel += 19f;
                }
                Ui.Box(CenterX - 25f, CenterY + 24f, 50f, 2f, selected < 0 ? Muted : Red);
                if (selected >= 0 && selected < emotes.Length && unavailable(selected))
                    TextCentered("Unavailable", CenterX, CenterY + 31f, 0.26f, Muted);
                float footerWidth = Math.Min(940f, Math.Max(360f, controls.Length * 7f));
                Ui.Box(CenterX - footerWidth / 2f, CenterY + OuterRadius + 12f, footerWidth, 32f, Segment);
                TextCentered(controls, CenterX, CenterY + OuterRadius + 18f, 0.30f, Ivory);
            }
            finally { Ui.Centered(false); }
        }

        static void DrawSlot(EmoteWheelLayout.Slot slot, float x, float y, float scale, Color color)
        {
            float w = slot.Width * scale, h = slot.Height * scale;
            Ui.SpriteLoaded(SlotDictionary, slot.Texture, x - w / 2f, y - h / 2f, w, h, color, slot.Rotation);
        }

        static void TextCentered(string text, float x, float y, float scale, Color color, string font = Ui.BodyFont)
        {
            Ui.TextAt(text, x - text.Length * 9f * scale, y, scale, color, font);
        }
    }
}
