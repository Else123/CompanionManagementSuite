using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Who each facet may act on. Being alive is not enough: a hero sitting in an enemy dungeon, a
    /// child, or a governor on the far side of Calradia must not be handed gear out of the main party's
    /// saddlebags or made its scout.
    /// </summary>
    public static class HeroEligibility
    {
        /// <summary>Baseline: a real, active adult clan hero the suite may consider at all.</summary>
        public static bool IsManageable(Hero hero)
        {
            return hero != null
                && hero.IsAlive
                && hero.IsActive
                && !hero.IsChild
                && !hero.IsPrisoner;
        }

        /// <summary>
        /// Equipment and party roles only make sense for heroes actually travelling with the player:
        /// gear comes out of the main party's inventory, and a role bonus applies to that party.
        /// </summary>
        public static bool IsInMainParty(Hero hero)
        {
            return IsManageable(hero) && hero.PartyBelongedTo == MobileParty.MainParty;
        }

        /// <summary>
        /// A governor has to be free to travel and take up residence, and must not already be tied up
        /// leading a party.
        /// </summary>
        public static bool CanGovern(Hero hero)
        {
            return IsManageable(hero)
                && !hero.IsFugitive
                && hero.PartyBelongedTo?.LeaderHero != hero;
        }
    }
}
