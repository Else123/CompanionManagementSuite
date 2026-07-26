using System;
using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Suggests companions who could lead a clan party while slots are free. It never creates one on
    /// its own: a party costs gold up front and wages forever after, so the player confirms - and sees
    /// what it will cost before doing so.
    /// </summary>
    public sealed class ClanPartyService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly PartyLeaderAdvisor _advisor = new PartyLeaderAdvisor();

        public ClanPartyService(CompanionSuiteBehavior behavior)
        {
            _behavior = behavior;
        }

        /// <summary>Parties the clan currently fields, excluding the player's own.</summary>
        public int ActivePartyCount()
        {
            Clan clan = Clan.PlayerClan;
            return clan?.WarPartyComponents?.Count ?? 0;
        }

        /// <summary>How many parties the clan may field at its current tier.</summary>
        public int PartyLimit()
        {
            Clan clan = Clan.PlayerClan;
            if (clan == null)
            {
                return 0;
            }

            return Campaign.Current?.Models?.ClanTierModel?.GetPartyLimitForTier(clan, clan.Tier) ?? 0;
        }

        public int FreeSlots()
        {
            return Math.Max(0, PartyLimit() - ActivePartyCount());
        }

        /// <summary>
        /// Companions who could take a free slot, best first. Governors and party-role holders are
        /// left alone - they are already doing something the clan depends on.
        /// </summary>
        public IReadOnlyList<GovernorScore> Suggestions()
        {
            var candidates = new List<RoleCandidate>();
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (!CanLead(hero))
                {
                    continue;
                }

                candidates.Add(new RoleCandidate(hero.StringId, new HeroStatsAdapter(hero)));
            }

            return _advisor.Suggest(candidates, FreeSlots(), CommittedHeroIds());
        }

        /// <summary>
        /// A hero can take over a party only if they are free to do so: with the main party, not
        /// already leading, not governing, not a prisoner or a child.
        /// </summary>
        public static bool CanLead(Hero hero)
        {
            return HeroEligibility.IsInMainParty(hero)
                && hero != Hero.MainHero
                && hero.GovernorOf == null;
        }

        /// <summary>Create the party for a hero the player picked. Returns whether it worked.</summary>
        public bool CreatePartyFor(Hero hero)
        {
            if (Campaign.Current == null || !CanLead(hero))
            {
                return false;
            }

            SuiteLog.Section("Create clan party for " + hero.Name);
            try
            {
                SuiteLog.Kv("parties before", ActivePartyCount() + " / " + PartyLimit());
                MobileParty party = MobilePartyHelper.CreateNewClanMobileParty(hero, Clan.PlayerClan);
                bool created = party != null;
                SuiteLog.EndSection(created
                    ? "created; parties now " + ActivePartyCount() + " / " + PartyLimit()
                    : "vanilla declined to create the party");
                return created;
            }
            catch (Exception ex)
            {
                SuiteLog.Error("create clan party for " + hero.Name, ex);
                SuiteLog.EndSection("aborted after error");
                return false;
            }
        }

        /// <summary>Heroes already committed to a role the clan depends on.</summary>
        private HashSet<string> CommittedHeroIds()
        {
            var committed = new HashSet<string>();
            foreach (PartySupportRole role in new[]
            {
                PartySupportRole.Scout, PartySupportRole.Quartermaster,
                PartySupportRole.Engineer, PartySupportRole.Surgeon,
            })
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                if (holder != null)
                {
                    committed.Add(holder.StringId);
                }
            }

            return committed;
        }
    }
}
