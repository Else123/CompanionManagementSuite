using System.Collections.Generic;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Small helpers shared by more than one roster screen, kept here so no single screen has to know
    /// about the others' internals.
    /// </summary>
    internal static class RosterContext
    {
        // Declared but currently unused by any screen; kept from the original single-file inquiry.
        internal const string ToggleIrreversibleId = "__toggle_irreversible__";

        internal static CompanionSuiteBehavior Behavior()
        {
            return Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
        }

        internal static string HeroName(string heroId)
        {
            foreach (Hero hero in AllRoleHeroes())
            {
                if (hero.StringId == heroId)
                {
                    return hero.Name.ToString();
                }
            }

            return heroId;
        }

        internal static IEnumerable<Hero> AllRoleHeroes()
        {
            CompanionSuiteBehavior behavior = Behavior();
            if (behavior != null)
            {
                foreach (Hero hero in behavior.ManagedHeroes())
                {
                    yield return hero;
                }
            }

            if (Hero.MainHero != null)
            {
                yield return Hero.MainHero;
            }
        }

        internal static Hero FindManagedHero(string heroId)
        {
            if (heroId == null)
            {
                return null;
            }

            foreach (Hero hero in AllRoleHeroes())
            {
                if (hero.StringId == heroId)
                {
                    return hero;
                }
            }

            return null;
        }
    }
}
