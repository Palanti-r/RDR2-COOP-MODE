using System;
using System.Drawing;

namespace RDR2Coop.Mod
{
    // Shared presentation for money and item transfers. Each red link is one
    // selected unit; the caller owns quantity limits and transaction validation.
    static class TransferAmountPanel
    {
        static readonly Color Cream = Color.FromArgb(255, 237, 233, 223),
            Dim = Color.FromArgb(255, 148, 143, 134), Red = Color.FromArgb(255, 176, 26, 24),
            Rule = Color.FromArgb(255, 79, 75, 69), Panel = Color.FromArgb(155, 22, 18, 16);

        public static void Draw(float x, float y, float width, bool keyboard, string amount,
            string decrease, string increase, bool less, bool more,
            int count, int filled, int slots, string offset)
        {
            Ui.Box(x, y, width, 76f, Panel);
            Ui.TextAt((keyboard ? "Q  " : "<  ") + decrease, x + 14f, y + 16f, 0.34f, less ? Cream : Dim, Ui.TitleFont);
            Ui.TextAt(amount, x + width / 2f - amount.Length * 8f, y + 8f, 0.60f, Cream, Ui.TitleFont);
            Ui.TextAt(keyboard ? "E  " + increase : increase + "  >", x + width - 75f, y + 16f, 0.34f, more ? Cream : Dim, Ui.TitleFont);

            float pitch = (width - 28f) / Math.Max(1, slots);
            float gap = Math.Min(4f, pitch * 0.2f);
            for (int i = 0; i < count; i++)
                Ui.Box(x + 14f + i * pitch, y + 52f, pitch - gap, 9f, i < filled ? Red : Rule);
            if (!string.IsNullOrEmpty(offset))
                Ui.TextAt(offset, x + 14f, y + 65f, 0.24f, Dim, Ui.BodyFont);
        }
    }
}
