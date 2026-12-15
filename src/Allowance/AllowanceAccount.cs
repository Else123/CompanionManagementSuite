using System;

namespace CompanionSuite.Allowance
{
    /// <summary>
    /// Virtual per-leader allowance ledger. No gold moves when it is credited: the balance is only the
    /// amount the leader may spend from the player's purse. Engine-free so it can be unit-tested.
    /// </summary>
    public sealed class AllowanceAccount
    {
        public const int MaxWeeklyAmount = 50000;

        public int WeeklyAmount { get; private set; }

        /// <summary>Unlimited leaders spend from the player's purse without a balance.</summary>
        public bool Unlimited { get; private set; }

        public int Balance { get; private set; }

        /// <summary>Whether the leader may shop for gear on their own when entering a town.</summary>
        public bool ShopsOnOwn { get; private set; }

        public AllowanceAccount(int weeklyAmount, bool unlimited, int balance, bool shopsOnOwn)
        {
            WeeklyAmount = ClampWeekly(weeklyAmount);
            Unlimited = unlimited;
            Balance = Math.Max(0, balance);
            ShopsOnOwn = shopsOnOwn;
        }

        public void SetWeeklyAmount(int amount)
        {
            WeeklyAmount = ClampWeekly(amount);
        }

        public void SetUnlimited(bool unlimited)
        {
            Unlimited = unlimited;
        }

        public void SetShopsOnOwn(bool shopsOnOwn)
        {
            ShopsOnOwn = shopsOnOwn;
        }

        /// <summary>
        /// Adds the weekly amount, but never lifts the balance above <paramref name="cap"/> (0 or less =
        /// no cap). A balance already above a lowered cap is left alone. Returns the amount credited.
        /// </summary>
        public int CreditWeekly(int cap)
        {
            if (Unlimited || WeeklyAmount <= 0)
            {
                return 0;
            }

            int credit = WeeklyAmount;
            if (cap > 0)
            {
                credit = Math.Min(credit, Math.Max(0, cap - Balance));
            }

            Balance += credit;
            return credit;
        }

        /// <summary>
        /// What the leader may spend right now: the balance (or unlimited) bounded by the player's gold
        /// above the minimum reserve.
        /// </summary>
        public int AvailableBudget(int playerGold, int minimumReserve)
        {
            int spendable = Math.Max(0, Math.Max(0, playerGold) - Math.Max(0, minimumReserve));
            return Unlimited ? spendable : Math.Min(Balance, spendable);
        }

        /// <summary>Books a purchase; a negative net cost (net sale) increases the balance. Unlimited accounts are unaffected.</summary>
        public void Spend(int netCost)
        {
            if (Unlimited)
            {
                return;
            }

            long next = (long)Balance - netCost;
            Balance = (int)Math.Max(0, Math.Min(int.MaxValue, next));
        }

        /// <summary>Zeroes the balance and returns what it was. Gold never left the player, so nothing else moves.</summary>
        public int HandBack()
        {
            int previous = Balance;
            Balance = 0;
            return previous;
        }

        private static int ClampWeekly(int amount)
        {
            return Math.Max(0, Math.Min(MaxWeeklyAmount, amount));
        }
    }
}
