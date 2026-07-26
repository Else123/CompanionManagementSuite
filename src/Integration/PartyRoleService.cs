using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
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
            var unmanagedRoles = new Dictionary<string, int>();

            foreach (Hero hero in Heroes())
            {
                string id = hero.StringId;
                if (byId.ContainsKey(id))
                {
                    continue;
                }

                byId[id] = hero;
                candidates.Add(new RoleCandidate(id, new HeroStatsAdapter(hero)));
                unmanagedRoles[id] = PartyRoleGateway.UnmanagedRolesHeldBy(hero);
            }

            return _advisor.Assign(candidates, PartyRoleGateway.MaxRolesPerHero(), unmanagedRoles);
        }

        /// <summary>Apply the recommendation; returns how many roles actually changed hands.</summary>
        public int ApplyRecommendation()
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            SuiteLog.Section("Party role assignment");
            try
            {
                var byId = new Dictionary<string, Hero>();
                foreach (Hero hero in Heroes())
                {
                    byId[hero.StringId] = hero;
                }

                SuiteLog.Kv("candidates", byId.Count);
                SuiteLog.Kv("max roles per hero", PartyRoleGateway.MaxRolesPerHero());
                LogCurrentHolders();

                int changed = 0;
                foreach (RoleAssignment assignment in Recommend())
                {
                    if (!byId.TryGetValue(assignment.HeroId, out Hero hero))
                    {
                        SuiteLog.Warn(assignment.Role + ": recommended hero " + assignment.HeroId + " not found");
                        continue;
                    }

                    Hero before = PartyRoleGateway.GetHolder(assignment.Role);
                    if (PartyRoleGateway.Assign(assignment.Role, hero))
                    {
                        changed++;
                        SuiteLog.Detail(assignment.Role + ": "
                            + (before != null ? before.Name.ToString() : "(nobody)")
                            + "  ->  " + hero.Name + "   [" + assignment.Reason + "]");
                    }
                    else
                    {
                        SuiteLog.Detail(assignment.Role + ": already held by " + hero.Name
                            + " [" + assignment.Reason + "] - no change");
                    }
                }

                SuiteLog.EndSection(changed + " role(s) reassigned");
                return changed;
            }
            catch (Exception ex)
            {
                SuiteLog.Error("party role assignment", ex);
                SuiteLog.EndSection("aborted after error");
                return 0;
            }
        }

        private void LogCurrentHolders()
        {
            foreach (PartySupportRole role in new[]
            {
                PartySupportRole.Scout, PartySupportRole.Quartermaster,
                PartySupportRole.Engineer, PartySupportRole.Surgeon,
            })
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                SuiteLog.Detail("current " + role + ": " + (holder != null ? holder.Name.ToString() : "(nobody)"));
            }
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

        /// <summary>
        /// Only heroes actually travelling with the player can hold a party role - a governor in a
        /// distant town or a hero leading their own party would occupy a slot without contributing.
        /// </summary>
        private IEnumerable<Hero> Heroes()
        {
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (HeroEligibility.IsInMainParty(hero))
                {
                    yield return hero;
                }
            }

            if (HeroEligibility.IsInMainParty(Hero.MainHero))
            {
                yield return Hero.MainHero;
            }
        }
    }
}
