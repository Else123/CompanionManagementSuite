using System;
using CompanionSuite.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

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

        public RosterItemVM(Hero hero, CompanionProfile profile, string suggestionReason, Action<Hero> onSelected)
        {
            Hero = hero;
            _onSelected = onSelected;

            _nameText = hero.Name?.ToString() ?? string.Empty;
            _roleText = ArchetypeDisplay.Label(profile.Archetype)
                + (profile.ArchetypeSource == ValueSource.ManualOverride ? " (pinned)" : string.Empty);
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

        /// <summary>Bound to the row's Command.Click.</summary>
        public void ExecuteSelect()
        {
            _onSelected?.Invoke(Hero);
        }

        /// <summary>
        /// The short line on the right: what the suite is currently allowed to do for this hero, and
        /// why the role was suggested. That is the question a player actually has when looking here.
        /// </summary>
        private static string BuildStatus(CompanionProfile profile, string suggestionReason)
        {
            string automation = profile.EquipAutomation == AutomationLevel.Auto ? "auto-equip" : "manual";
            if (profile.DevelopmentAutomation != AutomationLevel.Off)
            {
                automation += ", dev " + profile.DevelopmentAutomation.ToString().ToLowerInvariant();
            }

            return string.IsNullOrEmpty(suggestionReason)
                ? automation
                : automation + "  |  " + suggestionReason;
        }
    }
}
