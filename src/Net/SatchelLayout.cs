using System;

namespace RDR2Coop.Net
{
    // Presentation only; item wire IDs and inventory rules stay in ItemGift.
    public static class SatchelLayout
    {
        public const int Columns = 5, All = 0, Provisions = 1, Tonics = 2, Categories = 3;

        public static bool InCategory(int item, int category)
        {
            if (!ItemGift.Valid(item, 1)) return false;
            bool tonic = item == 6 || item == 7;
            return category == All || (category == Tonics && tonic) || (category == Provisions && !tonic);
        }

        public static int QuantityLimit(int owned) => Math.Max(0, Math.Min(ItemGift.MaxQuantity, owned));

        public static bool ValidQuantity(int quantity, int owned) =>
            quantity > 0 && quantity <= QuantityLimit(owned);

        public static int ClampQuantity(int quantity, int owned)
        {
            int cap = QuantityLimit(owned);
            return cap == 0 ? 0 : Math.Max(1, Math.Min(cap, quantity));
        }

        public static int StepQuantity(int quantity, int owned, int direction)
        {
            int current = ClampQuantity(quantity, owned);
            if (current == 0) return 0;
            return ClampQuantity(current + Math.Sign(direction), owned);
        }

        // Keep navigation inside a row; vertical movement clamps to the last
        // existing cell in an incomplete final row. Empty lists select nothing.
        public static int Move(int index, int count, int dx, int dy, bool grid)
        {
            if (count <= 0) return -1;
            index = Math.Max(0, Math.Min(count - 1, index));
            if (!grid) return Math.Max(0, Math.Min(count - 1, index + dy));
            int row = index / Columns, col = index % Columns;
            int lastRow = (count - 1) / Columns;
            row = Math.Max(0, Math.Min(lastRow, row + dy));
            col = Math.Max(0, Math.Min(Columns - 1, col + dx));
            return Math.Min(count - 1, row * Columns + col);
        }
    }
}
