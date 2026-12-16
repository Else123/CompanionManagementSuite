using CompanionSuite.Allowance;
using TaleWorlds.CampaignSystem.Party;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Connector for <see cref="AllowanceReserve"/>: reads the MCM values and the main party's daily wage bill.
    /// Every spender (main-party companions, leaders, governors, trips) uses this one number as the floor for the player's gold.
    /// </summary>
    public static class PlayerReserve
    {
        /// <summary>The gold the player keeps right now: the larger of the minimum reserve and the configured days of wages.</summary>
        public static int Current()
        {
            AllowanceSettings settings = AllowanceSettings.Current;
            MobileParty party = MobileParty.MainParty;
            int dailyWage = party != null ? party.TotalWage : 0;
            return AllowanceReserve.Compute(settings.PlayerMinimumReserve, settings.WageDays, dailyWage);
        }
    }
}
