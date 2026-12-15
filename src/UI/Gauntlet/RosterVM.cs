using System;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// Data source for the companion roster screen. Holds only display state; every decision still
    /// belongs to the services, so this stays a view of the suite rather than a second brain.
    /// </summary>
    public sealed class RosterVM : ViewModel
    {
        private readonly Action _onClose;
        private readonly Action<Hero> _onHeroSelected;
        private MBBindingList<RosterItemVM> _heroes;
        private string _titleText;
        private string _subtitleText;
        private string _closeText;

        private readonly Action<Hero> _onMusterSelected;

        public RosterVM(Action onClose, Action<Hero> onHeroSelected, Action<Hero> onMusterSelected)
        {
            _onClose = onClose;
            _onHeroSelected = onHeroSelected;
            _onMusterSelected = onMusterSelected;
            _heroes = new MBBindingList<RosterItemVM>();
            _titleText = "Companions";
            _closeText = "Close";
            _subtitleText = string.Empty;

            Refresh();
        }

        [DataSourceProperty]
        public MBBindingList<RosterItemVM> Heroes
        {
            get { return _heroes; }
            set
            {
                if (value != _heroes)
                {
                    _heroes = value;
                    OnPropertyChangedWithValue(value, "Heroes");
                }
            }
        }

        [DataSourceProperty]
        public string TitleText
        {
            get { return _titleText; }
            set
            {
                if (value != _titleText)
                {
                    _titleText = value;
                    OnPropertyChangedWithValue(value, "TitleText");
                }
            }
        }

        [DataSourceProperty]
        public string SubtitleText
        {
            get { return _subtitleText; }
            set
            {
                if (value != _subtitleText)
                {
                    _subtitleText = value;
                    OnPropertyChangedWithValue(value, "SubtitleText");
                }
            }
        }

        [DataSourceProperty]
        public string CloseText
        {
            get { return _closeText; }
            set
            {
                if (value != _closeText)
                {
                    _closeText = value;
                    OnPropertyChangedWithValue(value, "CloseText");
                }
            }
        }

        /// <summary>Bound to the close button.</summary>
        public void ExecuteClose()
        {
            _onClose?.Invoke();
        }

        /// <summary>Rebuild the rows from the current campaign state.</summary>
        public void Refresh()
        {
            Heroes.Clear();

            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                SubtitleText = "No campaign loaded.";
                return;
            }

            int count = 0;
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                string reason = behavior.SuggestArchetype(hero).Reason;
                Heroes.Add(new RosterItemVM(hero, profile, reason, _onHeroSelected, _onMusterSelected));
                count++;
            }

            SubtitleText = count == 0
                ? "No companions or family members to manage yet."
                : count + " hero(es) in your clan - select one to manage";

            SuiteLog.Trace("roster screen built with " + count + " row(s)");
        }
    }
}
