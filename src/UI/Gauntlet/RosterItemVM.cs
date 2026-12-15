using System;
using CompanionSuite.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// One hero row in the roster screen. Values are snapshotted into plain strings when the row is
    /// built: Gauntlet re-reads bound properties often, and reaching into campaign objects on every
    /// read would put game lookups on the render path.
    /// </summary>
    public sealed class RosterItemVM : ViewModel
    {
        private readonly Action<Hero> _onSelected;
        private string _nameText;
        private string _roleText;
        private string _statusText;

        private readonly Action<Hero> _onMuster;

        public RosterItemVM(Hero hero, CompanionProfile profile, string suggestionReason, Action<Hero> onSelected, Action<Hero> onMuster)
        {
            Hero = hero;
            _onSelected = onSelected;
            _onMuster = onMuster;
            CanMuster = SuiteServices.MusterService != null && SuiteServices.MusterService.IsEligible(hero);
            MusterText = new TextObject("{=CMS_Muster_ButtonOpen}Muster plan...").ToString();
            MusterHint = new HintViewModel(new TextObject(
                "{=CMS_Muster_HintOpen}Open the troop plan of this leader: which troops they should keep in the party."));

            _nameText = hero.Name?.ToString() ?? string.Empty;
            string role = ArchetypeDisplay.Label(profile.Archetype);
            _roleText = profile.ArchetypeSource == ValueSource.ManualOverride
                ? new TextObject("{=CMS_Roster_RolePinned}{ROLE} (pinned)").SetTextVariable("ROLE", role).ToString()
                : role;
            _statusText = BuildStatus(profile, suggestionReason);
        }

        public Hero Hero { get; }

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
        public string RoleText
        {
            get { return _roleText; }
            set
            {
                if (value != _roleText)
                {
                    _roleText = value;
                    OnPropertyChangedWithValue(value, "RoleText");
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

        /// <summary>True for heroes who lead an own party: they get a Muster plan button.</summary>
        [DataSourceProperty]
        public bool CanMuster { get; }

        [DataSourceProperty]
        public string MusterText { get; }

        [DataSourceProperty]
        public HintViewModel MusterHint { get; }

        /// <summary>Bound to the row's Command.Click.</summary>
        public void ExecuteSelect()
        {
            _onSelected?.Invoke(Hero);
        }

        /// <summary>Bound to the row's Muster plan button.</summary>
        public void ExecuteMuster()
        {
            _onMuster?.Invoke(Hero);
        }

        /// <summary>
        /// The short line on the right: what the suite is currently allowed to do for this hero, and
        /// why the role was suggested. That is the question a player actually has when looking here.
        /// </summary>
        private static string BuildStatus(CompanionProfile profile, string suggestionReason)
        {
            string automation = profile.EquipAutomation == AutomationLevel.Auto
                ? new TextObject("{=CMS_Roster_EquipAuto}auto-equip").ToString()
                : new TextObject("{=CMS_Roster_EquipManual}manual").ToString();
            if (profile.DevelopmentAutomation == AutomationLevel.Suggest)
            {
                automation += ", " + new TextObject("{=CMS_Roster_DevSuggest}development: suggest").ToString();
            }
            else if (profile.DevelopmentAutomation == AutomationLevel.Auto)
            {
                automation += ", " + new TextObject("{=CMS_Roster_DevAuto}development: auto").ToString();
            }

            return string.IsNullOrEmpty(suggestionReason)
                ? automation
                : automation + "  |  " + suggestionReason;
        }
    }
}
