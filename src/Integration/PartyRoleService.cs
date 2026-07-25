using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Applies party support role assignments. Reversible in full - a role can always be reassigned -
    /// so this facet is allowed to run automatically.
    /// </summary>
    public sealed class PartyRoleService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly PartyRoleAdvisor _advisor = new PartyRoleAdvisor();

        public PartyRoleService(CompanionSuiteBehavior behavior)
        {
            _behavior = behavior;
        }

        /// <summary>
        /// Work out the ideal role holders across all managed heroes. The player hero is included:
        /// unlike equipment and development, holding a party role costs the player nothing and vanilla
        /// itself defaults several roles to the main hero.
        /// </summary>
        public IReadOnlyList<RoleAssignment> Recommend()
        {
            var candidates = new List<RoleCandidate>();
            var byId = new Dictionary<string, Hero>();

            foreach (Hero hero in Heroes())
            {
                string id = hero.StringId;
                if (byId.ContainsKey(id))
                {
                    continue;
                }

                byId[id] = hero;
                candidates.Add(new RoleCandidate(id, new HeroStatsAdapter(hero)));
            }

            return _advisor.Assign(candidates, PartyRoleGateway.MaxRolesPerHero());
        }

        /// <summary>Apply the recommendation; returns how many roles actually changed hands.</summary>
        public int ApplyRecommendation()
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            var byId = new Dictionary<string, Hero>();
            foreach (Hero hero in Heroes())
            {
                byId[hero.StringId] = hero;
            }

            int changed = 0;
            foreach (RoleAssignment assignment in Recommend())
            {
                if (byId.TryGetValue(assignment.HeroId, out Hero hero)
                    && PartyRoleGateway.Assign(assignment.Role, hero))
                {
                    changed++;
                }
            }

            return changed;
        }

        /// <summary>
        /// Run the automatic pass for heroes whose party-role facet is set to Auto. The facet is
        /// party-wide rather than per hero, so a single hero opting in enables the pass.
        /// </summary>
        public int RunAutomaticPass()
        {
            if (Campaign.Current == null || !AnyHeroOptedIn())
            {
                return 0;
            }

            return ApplyRecommendation();
        }

        private bool AnyHeroOptedIn()
        {
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (_behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerable<Hero> Heroes()
        {
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                yield return hero;
            }

            if (Hero.MainHero != null)
            {
                yield return Hero.MainHero;
            }
        }
    }
}
