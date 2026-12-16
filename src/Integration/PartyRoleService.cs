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
        /// <param name="automaticOnly">
        /// The automatic pass: only heroes whose party-role facet is Auto (never the player hero) are
        /// candidates, and a role currently held by anyone else - the player hero, a hero whose facet is
        /// not Auto, a role the player set by hand - is left alone. Vacant roles and roles held by Auto
        /// heroes are free. The explicit player command (false) plans over everyone.
        /// </param>
        public IReadOnlyList<RoleAssignment> Recommend(bool automaticOnly = false)
        {
            var candidates = new List<RoleCandidate>();
            var byId = new Dictionary<string, Hero>();
            var unmanagedRoles = new Dictionary<string, int>();

            foreach (Hero hero in Heroes())
            {
                string id = hero.StringId;
                if (byId.ContainsKey(id) || (automaticOnly && !IsAutoRoleHolder(hero)))
                {
                    continue;
                }

                byId[id] = hero;
                candidates.Add(new RoleCandidate(id, new HeroStatsAdapter(hero)));
                unmanagedRoles[id] = PartyRoleGateway.UnmanagedRolesHeldBy(hero);
            }

            return _advisor.Assign(candidates, PartyRoleGateway.MaxRolesPerHero(), unmanagedRoles,
                automaticOnly ? RolesHeldByNonAutoHeroes() : null);
        }

        /// <summary>A hero the automatic pass may give roles to and take roles from.</summary>
        private bool IsAutoRoleHolder(Hero hero)
        {
            return hero != null
                && hero != Hero.MainHero
                && _behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto;
        }

        /// <summary>Roles somebody who is not an Auto hero holds right now; the automatic pass leaves them be.</summary>
        private HashSet<PartySupportRole> RolesHeldByNonAutoHeroes()
        {
            var locked = new HashSet<PartySupportRole>();
            foreach (PartySupportRole role in new[]
            {
                PartySupportRole.Scout, PartySupportRole.Quartermaster,
                PartySupportRole.Engineer, PartySupportRole.Surgeon,
            })
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                if (holder != null && !IsAutoRoleHolder(holder))
                {
                    locked.Add(role);
                }
            }

            return locked;
        }

        /// <summary>Apply the recommendation; returns how many roles actually changed hands.</summary>
        public int ApplyRecommendation(bool automaticOnly = false)
        {
            return ApplyRecommendation(automaticOnly, false);
        }

        private int ApplyRecommendation(bool automaticOnly, bool quietWhenUnchanged)
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            using (PassScope scope = SuiteLog.Pass("Party role assignment", quietWhenUnchanged))
            {
                try
                {
                    var byId = new Dictionary<string, Hero>();
                    foreach (Hero hero in Heroes())
                    {
                        byId[hero.StringId] = hero;
                    }

                    SuiteLog.Trace("candidates: " + byId.Count);
                    SuiteLog.Trace("max roles per hero: " + PartyRoleGateway.MaxRolesPerHero());
                    LogCurrentHolders();

                    int changed = 0;
                    foreach (RoleAssignment assignment in Recommend(automaticOnly))
                    {
                        if (!byId.TryGetValue(assignment.HeroId, out Hero hero))
                        {
                            SuiteLog.Warn(assignment.Role + ": recommended hero " + assignment.HeroId + " not found");
                            SuiteLog.Count("party-role", ProofOutcome.Failed);
                            continue;
                        }

                        Hero before = PartyRoleGateway.GetHolder(assignment.Role);
                        if (PartyRoleGateway.Assign(assignment.Role, hero))
                        {
                            changed++;
                            SuiteLog.Decision("party-role", hero.Name.ToString(), assignment.Reason,
                                "assign " + assignment.Role,
                                before != null ? before.Name.ToString() : "(nobody)", hero.Name.ToString());
                            SuiteLog.Count("party-role", ProofOutcome.Changed);
                        }
                        else
                        {
                            // The role is part of the key: a hero holding two roles must not alternate
                            // reasons under one key, which would repeat the line every day.
                            SuiteLog.Skip("party-role", hero.Name + " " + assignment.Role,
                                "already held (" + assignment.Reason + ")");
                        }
                    }

                    scope.Complete(changed > 0, changed + " role(s) reassigned");
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error("party role assignment", ex);
                    SuiteLog.Count("party-role", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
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
                SuiteLog.Trace("current " + role + ": " + (holder != null ? holder.Name.ToString() : "(nobody)"));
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

            return ApplyRecommendation(true, true);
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
