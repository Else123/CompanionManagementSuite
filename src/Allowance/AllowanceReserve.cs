using System;

namespace CompanionSuite.Allowance
{
    /// <summary>
    /// The gold the player keeps: a floor for every spender (main-party companions, leaders, governors, trips), not an
    /// allocation. The larger of the configured minimum reserve and a few days of the main party's wages.
    /// </summary>
    public static class AllowanceReserve
    {
        /// <summary>
        /// <c>max(max(0, minimum), max(0, wageDays) x max(0, dailyWage))</c>, computed in long arithmetic and clamped to
        /// <see cref="int.MaxValue"/>. Negative inputs count as 0.
        /// </summary>
        public static int Compute(int minimumReserve, int wageDays, int dailyWage)
        {
            long minimum = Math.Max(0, minimumReserve);
            long wages = (long)Math.Max(0, wageDays) * Math.Max(0, dailyWage);
            return (int)Math.Min(int.MaxValue, Math.Max(minimum, wages));
        }
    }
}
