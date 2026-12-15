using CompanionSuite.Allowance;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>Gives the UI layer access to the allowance accounts of eligible party leaders.</summary>
    public sealed class AllowanceService
    {
        private readonly AllowanceBehavior _behavior;

        public AllowanceService(AllowanceBehavior behavior)
        {
            _behavior = behavior;
        }

        /// <summary>
        /// Who may hold an allowance account: an own party leader, or a governor in place in a town of the
        /// player's clan (so the governor can shop at that town's market, see <see cref="AwayEquipService"/>).
        /// </summary>
        public bool IsEligible(Hero hero)
        {
            return HeroEligibility.IsOwnPartyLeader(hero)
                || (hero != Hero.MainHero && HeroEligibility.IsGovernorInPlace(hero) && HeroEligibility.IsManageable(hero));
        }

        /// <summary>The stored account of an eligible leader; false if none exists yet or the hero is not eligible.</summary>
        public bool TryGetAccount(Hero hero, out AllowanceAccount account)
        {
            account = null;
            return IsEligible(hero) && _behavior.TryGetAccount(hero, out account);
        }

        /// <summary>The leader's account, created with the default settings if missing; null if not eligible.</summary>
        public AllowanceAccount GetOrCreate(Hero hero)
        {
            return IsEligible(hero) ? _behavior.GetOrCreateAccount(hero) : null;
        }

        /// <summary>Removes the hero's stored account; false if none existed.</summary>
        public bool RemoveAccount(Hero hero)
        {
            return _behavior.RemoveAccount(hero);
        }

        /// <summary>Records today as the leader's last purchase day (the trip trigger counts from it).</summary>
        public void NotePurchase(Hero hero)
        {
            _behavior.SetLastPurchaseDay(hero, CampaignTime.Now.ToDays);
        }

        /// <summary>Writes a changed account back to the save store.</summary>
        public void Save(Hero hero, AllowanceAccount account)
        {
            _behavior.SetAccount(hero, account);
        }
    }
}
