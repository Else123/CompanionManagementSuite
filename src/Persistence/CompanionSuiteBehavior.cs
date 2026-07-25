using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.Suitability;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Persistence
{
    /// <summary>
    /// Owns the per-hero companion profiles: persists them across save/load and keeps their
    /// suggested combat archetype up to date. Slice 0 only reads/suggests; equip, development,
    /// party-role and task automation attach to this same store in later slices.
    /// </summary>
    public sealed class CompanionSuiteBehavior : CampaignBehaviorBase
    {
        private Dictionary<Hero, CompanionProfileData> _profiles = new Dictionary<Hero, CompanionProfileData>();
        private readonly CombatArchetypeAdvisor _advisor = new CombatArchetypeAdvisor();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            bool saving = dataStore.IsSaving;
            int before = _profiles != null ? _profiles.Count : 0;

            dataStore.SyncData("CompanionManagementSuite_Profiles", ref _profiles);
            if (_profiles == null)
            {
                _profiles = new Dictionary<Hero, CompanionProfileData>();
            }

            SuiteLog.Line(saving
                ? "save: wrote " + before + " companion profile(s)"
                : "load: read " + _profiles.Count + " companion profile(s)");
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            SuiteLog.Section("Campaign session launched");
            try
            {
                SuiteLog.Kv("player clan", Clan.PlayerClan != null ? Clan.PlayerClan.Name.ToString() : "(none)");
                SuiteLog.Kv("stored profiles", _profiles.Count);
                RefreshSuggestions();
                LogRoster();
                SuiteLog.EndSection();
            }
            catch (Exception ex)
            {
                SuiteLog.Error("session launch", ex);
                SuiteLog.EndSection("aborted after error");
            }
        }

        /// <summary>Dump the managed roster and each hero's facet settings - the baseline for review.</summary>
        private void LogRoster()
        {
            foreach (Hero hero in ManagedHeroes())
            {
                CompanionProfile profile = GetProfile(hero);
                ArchetypeSuggestion suggestion = SuggestArchetype(hero);
                SuiteLog.Detail(hero.Name + " [" + hero.StringId + "]"
                    + " archetype=" + profile.Archetype + " (" + profile.ArchetypeSource + ")"
                    + ", suggestion=" + suggestion.Archetype + " (" + suggestion.Reason + ")"
                    + ", equip=" + profile.EquipAutomation
                    + ", roles=" + profile.PartyRoleAutomation
                    + ", development=" + profile.DevelopmentAutomation);
            }
        }

        /// <summary>Clan companions and family members the suite manages (alive heroes only).</summary>
        public IEnumerable<Hero> ManagedHeroes()
        {
            Clan clan = Clan.PlayerClan;
            if (clan == null)
            {
                yield break;
            }

            var seen = new HashSet<Hero>();
            foreach (Hero hero in clan.Heroes)
            {
                if (hero != null && hero.IsAlive && seen.Add(hero))
                {
                    yield return hero;
                }
            }

            foreach (Hero hero in clan.Companions)
            {
                if (hero != null && hero.IsAlive && seen.Add(hero))
                {
                    yield return hero;
                }
            }
        }

        /// <summary>Current stored profile for a hero, or a fresh default if none is stored yet.</summary>
        public CompanionProfile GetProfile(Hero hero)
        {
            if (hero != null && _profiles.TryGetValue(hero, out CompanionProfileData data))
            {
                return data.ToDomain();
            }

            return new CompanionProfile();
        }

        /// <summary>The archetype the suite currently suggests for a hero, with its justification.</summary>
        public ArchetypeSuggestion SuggestArchetype(Hero hero)
        {
            return _advisor.Suggest(new HeroStatsAdapter(hero));
        }

        public void SetProfile(Hero hero, CompanionProfile profile)
        {
            if (hero == null || profile == null)
            {
                return;
            }

            _profiles[hero] = CompanionProfileData.FromDomain(profile);
        }

        /// <summary>Refresh the suggested archetype for every managed hero, respecting manual overrides.</summary>
        public void RefreshSuggestions()
        {
            foreach (Hero hero in ManagedHeroes())
            {
                CompanionProfile profile = GetProfile(hero);
                profile.ApplySuggestedArchetype(_advisor.Suggest(new HeroStatsAdapter(hero)).Archetype);
                SetProfile(hero, profile);
            }
        }
    }
}
