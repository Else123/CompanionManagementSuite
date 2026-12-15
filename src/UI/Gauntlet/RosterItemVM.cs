using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// One portrait tile in the roster grid: the player (first tile) or a companion. Values are snapshotted into
    /// plain strings when the tile is built: Gauntlet re-reads bound properties often, and reaching into campaign
    /// objects on every read would put game lookups on the render path.
    /// </summary>
    public sealed class RosterItemVM : ViewModel
    {
        private readonly Action<Hero> _onSelected;
        private string _nameText;
        private string _statusText;
        private string _partyJobText;

        /// <summary>A companion tile: combat role and automation summary, party job tag, full hint.</summary>
        public RosterItemVM(Hero hero, CompanionProfile profile, string suggestionReason, Action<Hero> onSelected)
        {
            Hero = hero;
            _onSelected = onSelected;
            Visual = BuildVisual(hero);

            _nameText = hero.Name?.ToString() ?? string.Empty;
            _statusText = new TextObject("{=CMS_Roster_TileStatus}{ROLE} - {AUTOMATION}")
                .SetTextVariable("ROLE", ArchetypeDisplay.Label(profile.Archetype))
                .SetTextVariable("AUTOMATION", SummaryLabel(profile))
                .ToString();

            List<string> jobs = PartyJobs(hero);
            _partyJobText = string.Join(", ", jobs);
            Hint = new HintViewModel(new TextObject(BuildHint(hero, profile, suggestionReason, jobs)));
        }

        /// <summary>The player's tile: the shared player status text instead of the companion automation line.</summary>
        public RosterItemVM(Hero player, string playerStatusText, Action<Hero> onSelected)
        {
            Hero = player;
            IsPlayer = true;
            _onSelected = onSelected;
            Visual = BuildVisual(player);
            _nameText = player.Name?.ToString() ?? string.Empty;
            _statusText = playerStatusText;
            _partyJobText = string.Empty;
            PlayerTagText = new TextObject("{=CMS_Roster_PlayerTag}You").ToString();
            Hint = new HintViewModel(new TextObject(_nameText + "\n" + playerStatusText));
        }

        public Hero Hero { get; }

        /// <summary>True for the player's own tile (first in the grid, drawn selected).</summary>
        [DataSourceProperty]
        public bool IsPlayer { get; }

        /// <summary>The vanilla bust render of the hero (ImageIdentifierWidget DataSource).</summary>
        [DataSourceProperty]
        public CharacterImageIdentifierVM Visual { get; }

        [DataSourceProperty]
        public string PlayerTagText { get; }

        [DataSourceProperty]
        public HintViewModel Hint { get; }

        [DataSourceProperty]
        public string NameText
        {
            get { return _nameText; }
            set
            {
                if (value != _nameText)
                {
                    _nameText = value;
                    OnPropertyChangedWithValue(value, "NameText");
                }
            }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get { return _statusText; }
            set
            {
                if (value != _statusText)
                {
                    _statusText = value;
                    OnPropertyChangedWithValue(value, "StatusText");
                }
            }
        }

        /// <summary>Small extra tag: the party jobs the hero currently holds (empty when none).</summary>
        [DataSourceProperty]
        public string PartyJobText
        {
            get { return _partyJobText; }
        }

        [DataSourceProperty]
        public bool HasPartyJob
        {
            get { return !string.IsNullOrEmpty(_partyJobText); }
        }

        /// <summary>Bound to the tile's Command.Click.</summary>
        public void ExecuteSelect()
        {
            _onSelected?.Invoke(Hero);
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            Visual?.OnFinalize();
        }

        private static CharacterImageIdentifierVM BuildVisual(Hero hero)
        {
            return hero.CharacterObject == null
                ? null
                : new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(hero.CharacterObject, false));
        }

        private static string SummaryLabel(CompanionProfile profile)
        {
            switch (AutomationSummary.Of(profile.EquipAutomation, profile.DevelopmentAutomation, profile.PartyRoleAutomation))
            {
                case AutomationSummaryKind.Auto: return new TextObject("{=CMS_Roster_SummaryAuto}Auto").ToString();
                case AutomationSummaryKind.Manual: return new TextObject("{=CMS_Roster_SummaryManual}Manual").ToString();
                default: return new TextObject("{=CMS_Roster_SummaryMixed}Mixed").ToString();
            }
        }

        private static string LevelLabel(AutomationLevel level)
        {
            switch (level)
            {
                case AutomationLevel.Auto: return new TextObject("{=CMS_Roster_LevelAuto}Auto").ToString();
                case AutomationLevel.Suggest: return new TextObject("{=CMS_Roster_LevelSuggest}Suggest").ToString();
                default: return new TextObject("{=CMS_Roster_LevelManual}Manual").ToString();
            }
        }

        /// <summary>
        /// The party jobs the hero explicitly holds in the party he travels with. The explicit holder is used on
        /// purpose: vanilla's "effective" holder falls back to the party leader, which would tag every leader.
        /// </summary>
        private static List<string> PartyJobs(Hero hero)
        {
            var jobs = new List<string>();
            MobileParty party = hero.PartyBelongedTo;
            if (party == null)
            {
                return jobs;
            }

            foreach (PartySupportRole role in new[] { PartySupportRole.Scout, PartySupportRole.Quartermaster, PartySupportRole.Engineer, PartySupportRole.Surgeon })
            {
                if (party.GetRoleHolder(PartyRoleGateway.ToVanilla(role)) == hero)
                {
                    jobs.Add(JobLabel(role));
                }
            }

            return jobs;
        }

        private static string JobLabel(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return new TextObject("{=CMS_Roster_JobScout}Scout").ToString();
                case PartySupportRole.Quartermaster: return new TextObject("{=CMS_Roster_JobQuartermaster}Quartermaster").ToString();
                case PartySupportRole.Engineer: return new TextObject("{=CMS_Roster_JobEngineer}Engineer").ToString();
                default: return new TextObject("{=CMS_Roster_JobSurgeon}Surgeon").ToString();
            }
        }

        /// <summary>
        /// The hover text: name, one line per facet spelled out, the party jobs held and why the role was suggested -
        /// the question a player has when looking at a tile.
        /// </summary>
        private static string BuildHint(Hero hero, CompanionProfile profile, string suggestionReason, List<string> jobs)
        {
            string role = ArchetypeDisplay.Label(profile.Archetype);
            if (profile.ArchetypeSource == ValueSource.ManualOverride)
            {
                role = new TextObject("{=CMS_Roster_RolePinned}{ROLE} (pinned)").SetTextVariable("ROLE", role).ToString();
            }

            var lines = new List<string>
            {
                hero.Name?.ToString() ?? string.Empty,
                new TextObject("{=CMS_Roster_HintRole}Combat role: {VALUE}").SetTextVariable("VALUE", role).ToString(),
                new TextObject("{=CMS_Roster_HintEquip}Equipment: {VALUE}").SetTextVariable("VALUE", LevelLabel(profile.EquipAutomation)).ToString(),
                new TextObject("{=CMS_Roster_HintDev}Development: {VALUE}").SetTextVariable("VALUE", LevelLabel(profile.DevelopmentAutomation)).ToString(),
                new TextObject("{=CMS_Roster_HintPartyRole}Party role: {VALUE}").SetTextVariable("VALUE", LevelLabel(profile.PartyRoleAutomation)).ToString(),
            };

            if (jobs.Count > 0)
            {
                lines.Add(new TextObject("{=CMS_Roster_HintJobs}Holds: {VALUE}").SetTextVariable("VALUE", string.Join(", ", jobs)).ToString());
            }

            if (!string.IsNullOrEmpty(suggestionReason))
            {
                lines.Add(suggestionReason);
            }

            return string.Join("\n", lines);
        }
    }
}
