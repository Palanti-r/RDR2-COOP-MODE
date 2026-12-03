using System;
using System.Drawing;

namespace RDR2Coop.Mod
{
    // Shared top-right navigation for the co-op browser and satchel.
    // No input handling here: the caller owns its current tab and key bindings.
    static class MenuTabStrip
    {
        const float Gap = 30f, KeyGap = 14f, Scale = 0.40f;
        static readonly Color Cream = Color.FromArgb(255, 237, 233, 223),
            Dim = Color.FromArgb(255, 148, 143, 134),
            Red = Color.FromArgb(255, 176, 26, 24),
            KeyCap = Color.FromArgb(255, 214, 211, 204),
            KeyText = Color.FromArgb(255, 22, 21, 19);

        static float Width(string text, float scale, float em) => text.Length * scale * em;
        static float KeyScale(string key) => key.Length == 1 ? 0.34f : 0.26f;
        static float KeyEm => Visuals.GameFont ? 22f : 27.5f;
        static float TabEm => Visuals.GameFont ? 19f : 23.75f;
        static float CapWidth(string key) => Math.Max(26f, 12f + Width(key, KeyScale(key), KeyEm));

        static void Cap(string key, float x, float y)
        {
            float scale = KeyScale(key), width = CapWidth(key);
            Ui.Box(x, y, width, 24f, KeyCap);
            Ui.TextAt(key, x + (width - Width(key, scale, KeyEm)) / 2f,
                y + (key.Length == 1 ? 0f : 2f), scale, KeyText, Ui.TitleFont);
        }

        public static void Draw(string[] tabs, int selected, float right, float y, string previous, string next)
        {
            if (tabs == null || tabs.Length == 0) return;
            float total = CapWidth(previous) + CapWidth(next) + 2f * KeyGap + (tabs.Length - 1) * Gap;
            foreach (string tab in tabs) total += Width(tab, Scale, TabEm);
            float x = right - total;
            Cap(previous, x, y + 4f);
            x += CapWidth(previous) + KeyGap;
            for (int i = 0; i < tabs.Length; i++)
            {
                float width = Width(tabs[i], Scale, TabEm);
                Ui.TextAt(tabs[i], x, y, Scale, i == selected ? Cream : Dim, Ui.TitleFont);
                if (i == selected) Ui.Box(x, y + 31f, width, 3f, Red);
                x += width + (i == tabs.Length - 1 ? KeyGap : Gap);
            }
            Cap(next, x, y + 4f);
        }
    }
}
