using System;
using System.Collections.Generic;
using CompanionSuite.Diagnostics;
using CompanionSuite.Muster;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;

namespace CompanionSuite.Integration
{
    /// <summary>Gives the Muster window access to the troop tree, the leaders' plans, party counts and presets.</summary>
    public sealed class MusterService
    {
        private readonly AllowanceBehavior _behavior;
        private readonly CultureTroopTree _tree;
        private readonly MusterPresetStore _presets;

        public MusterService(AllowanceBehavior behavior, CultureTroopTree tree, MusterPresetStore presets)
        {
            _behavior = behavior;
            _tree = tree;
            _presets = presets;
        }

        public ITroopTree Tree
        {
            get { return _tree; }
        }

        /// <summary>Ids of all cultures with troops, in game order.</summary>
        public IReadOnlyList<string> CultureIds
        {
            get { return _tree.GetCultureIds(); }
        }

        public bool IsEligible(Hero hero)
        {
            return HeroEligibility.IsOwnPartyLeader(hero);
        }

        /// <summary>The hero's own culture when it has a troop tree, else the first culture; empty if none.</summary>
        public string DefaultCultureId(Hero hero)
        {
            string own = hero != null && hero.Culture != null ? hero.Culture.StringId : null;
            if (own != null && _tree.GetRoots(own).Count > 0)
            {
                return own;
            }

            IReadOnlyList<string> all = _tree.GetCultureIds();
            return all.Count > 0 ? all[0] : string.Empty;
        }

        /// <summary>The leader's plan with troop ids that are not in the tree dropped; false if none is stored or not eligible.</summary>
        public bool TryGetPlan(Hero hero, out MusterPlan plan)
        {
            plan = null;
            MusterPlan stored;
            if (!IsEligible(hero) || !_behavior.TryGetPlan(hero, out stored))
            {
                return false;
            }

            plan = MusterPlanCodec.Decode(stored.CultureId, MusterPlanCodec.EncodeTargets(stored), id => _tree.Get(id) != null);
            return true;
        }

        /// <summary>The leader's stored plan as saved (unknown troop ids kept); false if none is stored or not eligible.</summary>
        public bool TryGetStoredPlan(Hero hero, out MusterPlan plan)
        {
            plan = null;
            return IsEligible(hero) && _behavior.TryGetPlan(hero, out plan);
        }

        /// <summary>True when the troop id exists in the current troop tree.</summary>
        public bool IsKnownTroop(string troopId)
        {
            return _tree.Get(troopId) != null;
        }

        /// <summary>Stores the plan for an eligible leader. False if not eligible.</summary>
        public bool SetPlan(Hero hero, MusterPlan plan)
        {
            if (plan == null || !IsEligible(hero))
            {
                return false;
            }

            _behavior.SetPlan(hero, plan);
            return true;
        }

        public bool RemovePlan(Hero hero)
        {
            return _behavior.RemovePlan(hero);
        }

        /// <summary>Current non-hero troop counts (wounded included) of the leader's party by troop id; empty if none.</summary>
        public IReadOnlyDictionary<string, int> GetPartyCounts(Hero hero)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                MobileParty party = hero != null ? hero.PartyBelongedTo : null;
                if (party == null || party.MemberRoster == null)
                {
                    return counts;
                }

                foreach (TroopRosterElement element in party.MemberRoster.GetTroopRoster())
                {
                    if (element.Character == null || element.Character.IsHero || element.Number <= 0)
                    {
                        continue;
                    }

                    int existing;
                    counts.TryGetValue(element.Character.StringId, out existing);
                    counts[element.Character.StringId] = existing + element.Number;
                }
            }
            catch (Exception ex)
            {
                SuiteLog.Error("muster party counts", ex);
                SuiteLog.Count("muster", ProofOutcome.Failed);
            }

            return counts;
        }

        public IReadOnlyList<MusterPreset> LoadPresets()
        {
            return _presets.Load();
        }

        /// <summary>Saves the plan as a named preset (replaces one with the same name). False on failure.</summary>
        public bool SavePreset(string name, MusterPlan plan)
        {
            return plan != null && _presets.Upsert(new MusterPreset(name, plan));
        }

        public bool DeletePreset(string name)
        {
            return _presets.Delete(name);
        }
    }
}
