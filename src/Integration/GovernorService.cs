using System;
using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Assigns governors to the clan's settlements. Reversible - a governor can always be replaced -
    /// but not free: the hero leaves the party and has to travel there, so this never runs silently.
    /// It proposes, and applies only on an explicit command.
    /// </summary>
    public sealed class GovernorService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly GovernorAdvisor _advisor = new GovernorAdvisor();

        public GovernorService(CompanionSuiteBehavior behavior)
        {
            _behavior = behavior;
        }

        /// <summary>Settlements owned by the player's clan that can take a governor.</summary>
        public IReadOnlyList<Settlement> OwnedSettlements()
        {
            var settlements = new List<Settlement>();
            Clan clan = Clan.PlayerClan;
            if (clan == null)
            {
                return settlements;
            }

            foreach (Settlement settlement in clan.Settlements)
            {
                if (settlement?.Town != null)
                {
                    settlements.Add(settlement);
                }
            }

            return settlements;
        }

        public Hero CurrentGovernor(Settlement settlement)
        {
            return settlement?.Town?.Governor;
        }

        /// <summary>
        /// Heroes currently holding a party support role. Governing and quartermastering draw on the
        /// same administrative skills, so without protecting them the best quartermaster is the first
        /// hero sent off to a town - the party loses the function it just gained.
        /// </summary>
        private static HashSet<string> PartyRoleHolderIds()
        {
            var held = new HashSet<string>();
            foreach (PartySupportRole role in new[]
            {
                PartySupportRole.Scout, PartySupportRole.Quartermaster,
                PartySupportRole.Engineer, PartySupportRole.Surgeon,
            })
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                if (holder != null)
                {
                    held.Add(holder.StringId);
                }
            }

            return held;
        }

        /// <summary>Who should govern where, without changing anything.</summary>
        public IReadOnlyList<GovernorAssignment> Recommend()
        {
            var settlements = new List<string>();
            foreach (Settlement settlement in OwnedSettlements())
            {
                settlements.Add(settlement.StringId);
            }

            var candidates = new List<RoleCandidate>();
            var heroesById = new Dictionary<string, Hero>();
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                // The player cannot govern; nor can a prisoner, a fugitive, or a hero tied up leading
                // a party - handing any of those to ChangeGovernorAction would be nonsense at best.
                if (hero == Hero.MainHero || !HeroEligibility.CanGovern(hero))
                {
                    continue;
                }

                candidates.Add(new RoleCandidate(hero.StringId, new HeroStatsAdapter(hero)));
                heroesById[hero.StringId] = hero;
            }

            // Incumbents are passed in so a sitting governor is not swapped for a marginally better
            // one: both heroes would cross the map for almost no gain.
            var incumbents = new Dictionary<string, string>();
            var settlementCultures = new Dictionary<string, string>();
            foreach (Settlement settlement in OwnedSettlements())
            {
                Hero holder = CurrentGovernor(settlement);
                if (holder != null)
                {
                    incumbents[settlement.StringId] = holder.StringId;
                }

                if (settlement.Culture != null)
                {
                    settlementCultures[settlement.StringId] = settlement.Culture.StringId;
                }
            }

            var heroCultures = new Dictionary<string, string>();
            foreach (RoleCandidate candidate in candidates)
            {
                if (heroesById.TryGetValue(candidate.HeroId, out Hero hero) && hero.Culture != null)
                {
                    heroCultures[candidate.HeroId] = hero.Culture.StringId;
                }
            }

            return _advisor.Assign(settlements, candidates, incumbents,
                settlementCultures, heroCultures, PartyRoleHolderIds());
        }

        /// <summary>Apply the recommendation; returns how many settlements changed governor.</summary>
        public int ApplyRecommendation()
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            SuiteLog.Section("Governor assignment");
            try
            {
                var heroesById = new Dictionary<string, Hero>();
                foreach (Hero hero in _behavior.ManagedHeroes())
                {
                    heroesById[hero.StringId] = hero;
                }

                var settlementsById = new Dictionary<string, Settlement>();
                foreach (Settlement settlement in OwnedSettlements())
                {
                    settlementsById[settlement.StringId] = settlement;
                    SuiteLog.Detail("current governor of " + settlement.Name + ": "
                        + (CurrentGovernor(settlement)?.Name.ToString() ?? "(nobody)"));
                }

                int changed = 0;
                foreach (GovernorAssignment assignment in Recommend())
                {
                    if (!settlementsById.TryGetValue(assignment.SettlementId, out Settlement settlement)
                        || !heroesById.TryGetValue(assignment.HeroId, out Hero hero))
                    {
                        continue;
                    }

                    Hero before = CurrentGovernor(settlement);
                    if (before == hero)
                    {
                        SuiteLog.Detail(settlement.Name + ": already governed by " + hero.Name + " - no change");
                        continue;
                    }

                    ChangeGovernorAction.Apply(settlement.Town, hero);
                    changed++;
                    SuiteLog.Detail(settlement.Name + ": " + (before?.Name.ToString() ?? "(nobody)")
                        + "  ->  " + hero.Name + "   [" + assignment.Reason + "]");
                }

                SuiteLog.EndSection(changed + " governor(s) changed");
                return changed;
            }
            catch (Exception ex)
            {
                SuiteLog.Error("governor assignment", ex);
                SuiteLog.EndSection("aborted after error");
                return 0;
            }
        }
    }
}
