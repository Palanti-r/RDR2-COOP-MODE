using System;

namespace RDR2Coop.Net
{
    // Pure UI policy; integer cents on the wire and whole dollars in the selector.
    public static class MoneyTransferAmounts
    {
        public const int StepCents = 100;
        public const int LinksPerPage = 100;

        public static int Limit(int balance) => Math.Max(0, Math.Min(balance, GiftLedger.MaxCents));
        public static bool Valid(int cents, int balance) => cents > 0 && cents <= Limit(balance);
        public static int SelectorLimit(int balance) => Limit(balance) / StepCents * StepCents;
        public static bool ValidSelection(int cents, int balance) =>
            Valid(cents, balance) && cents % StepCents == 0;

        public static int ClampSelection(int cents, int balance)
        {
            int cap = SelectorLimit(balance);
            if (cap == 0) return 0;
            return Math.Max(StepCents, Math.Min(cap, cents / StepCents * StepCents));
        }

        // start is the number of dollars already represented by full pages.
        // At an exact page boundary keep the filled page visible until +$1.
        public static (int start, int count, int filled) Links(int cents, int balance)
        {
            int maximum = SelectorLimit(balance) / StepCents;
            int dollars = ClampSelection(cents, balance) / StepCents;
            int start = dollars == 0 ? 0 : (dollars - 1) / LinksPerPage * LinksPerPage;
            return (start, Math.Min(LinksPerPage, maximum - start), dollars - start);
        }

        public static int Step(int cents, int balance, int direction)
        {
            int current = ClampSelection(cents, balance);
            if (current == 0) return 0;
            int delta = direction < 0 ? -StepCents : direction > 0 ? StepCents : 0;
            return ClampSelection(current + delta, balance);
        }
    }
}
