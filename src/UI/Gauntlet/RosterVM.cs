using System;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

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
        private string _emptyText;
        private bool _hasRows;

        private readonly Action _onOpenCharacterScreen;
        private bool _isPlayerDetailOpen;
        private string _playerDetailTitle;
        private string _playerOpenScreenText;
        private string _playerBackText;
        private string _playerName;
        private string _playerStatusText;

        // Area the tile grid has to fill, in layout units; the screen replaces the defaults (about the window at 1200x860)
        // with the live size of the scroll area as soon as it has been laid out.
        private float _availableWidth = 1080f;
        private float _availableHeight = 560f;
        private string _legendColorText;
        private string _legendAutoText;
        private string _legendMixedText;
        private string _legendManualText;
        private string _legendIconsText;

        public RosterVM(Action onClose, Action<Hero> onHeroSelected, Action onOpenCharacterScreen)
        {
            _onClose = onClose;
            _onHeroSelected = onHeroSelected;
            _onOpenCharacterScreen = onOpenCharacterScreen;
            _playerOpenScreenText = new TextObject("{=CMS_Roster_PlayerOpenScreen}Open character screen").ToString();
            _playerBackText = new TextObject("{=CMS_Roster_PlayerBack}Back").ToString();
            _playerDetailTitle = string.Empty;
            _playerName = string.Empty;
            _playerStatusText = string.Empty;
            _heroes = new MBBindingList<RosterItemVM>();
            _titleText = new TextObject("{=CMS_Roster_Title}Companions").ToString();
            _closeText = new TextObject("{=CMS_Roster_Close}Close").ToString();
            _emptyText = new TextObject("{=CMS_Roster_Empty}No companions yet - recruit one in a tavern").ToString();
            _subtitleText = string.Empty;
            _legendColorText = new TextObject("{=CMS_Roster_LegendColor}Name colour:").ToString();
            _legendAutoText = new TextObject("{=CMS_Roster_SummaryAuto}Auto").ToString();
            _legendMixedText = new TextObject("{=CMS_Roster_SummaryMixed}Mixed").ToString();
            _legendManualText = new TextObject("{=CMS_Roster_SummaryManual}Manual").ToString();
            _legendIconsText = new TextObject("{=CMS_Roster_LegendIcons}Icons: combat role left, party role right").ToString();
            Layout = TileGridLayout.Compute(_availableWidth, _availableHeight, 1);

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

        /// <summary>
        /// The grid sizing for the current width, height and tile count. The screen copies the column count and cell
        /// size onto the GridWidget (its attributes cannot be bound here: a widget with a DataSource binds that
        /// source, which is the tile list); the tile and portrait sizes reach each tile through RosterItemVM.
        /// </summary>
        public TileGridLayoutResult Layout { get; private set; }

        /// <summary>Raised on every layout recompute so the screen knows to copy it onto the grid widget.</summary>
        public int LayoutVersion { get; private set; }

        [DataSourceProperty]
        public string LegendColorText
        {
            get { return _legendColorText; }
        }

        [DataSourceProperty]
        public string LegendAutoText
        {
            get { return _legendAutoText; }
        }

        [DataSourceProperty]
        public string LegendMixedText
        {
            get { return _legendMixedText; }
        }

        [DataSourceProperty]
        public string LegendManualText
        {
            get { return _legendManualText; }
        }

        [DataSourceProperty]
        public string LegendIconsText
        {
            get { return _legendIconsText; }
        }

        /// <summary>
        /// The live size of the tile scroll area (layout units). Recomputes the grid only when the size changed by
        /// more than half a unit, so the per-frame call from the screen costs nothing while it is steady.
        /// </summary>
        public void SetAvailableArea(float width, float height)
        {
            if (width <= 0f || height <= 0f
                || (Math.Abs(width - _availableWidth) < 0.5f && Math.Abs(height - _availableHeight) < 0.5f))
            {
                return;
            }

            _availableWidth = width;
            _availableHeight = height;
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            Layout = TileGridLayout.Compute(_availableWidth, _availableHeight, Heroes.Count);
            LayoutVersion++;
            foreach (RosterItemVM item in Heroes)
            {
                item.ApplyLayout(Layout);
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

        /// <summary>Shown instead of the list while the clan has no companion to manage.</summary>
        [DataSourceProperty]
        public string EmptyText
        {
            get { return _emptyText; }
        }

        [DataSourceProperty]
        public bool HasRows
        {
            get { return _hasRows; }
            set
            {
                if (value != _hasRows)
                {
                    _hasRows = value;
                    OnPropertyChangedWithValue(value, "HasRows");
                    OnPropertyChanged("HasNoRows");
                    OnPropertyChanged("ShowRows");
                    OnPropertyChanged("ShowEmpty");
                }
            }
        }

        [DataSourceProperty]
        public bool HasNoRows
        {
            get { return !_hasRows; }
        }

        [DataSourceProperty]
        public string PlayerStatusText
        {
            get { return _playerStatusText; }
            set
            {
                if (value != _playerStatusText)
                {
                    _playerStatusText = value;
                    OnPropertyChangedWithValue(value, "PlayerStatusText");
                }
            }
        }

        [DataSourceProperty]
        public string PlayerDetailTitle
        {
            get { return _playerDetailTitle; }
            set
            {
                if (value != _playerDetailTitle)
                {
                    _playerDetailTitle = value;
                    OnPropertyChangedWithValue(value, "PlayerDetailTitle");
                }
            }
        }

        [DataSourceProperty]
        public string PlayerOpenScreenText
        {
            get { return _playerOpenScreenText; }
        }

        [DataSourceProperty]
        public string PlayerBackText
        {
            get { return _playerBackText; }
        }

        /// <summary>True while the player detail block replaces the list area.</summary>
        [DataSourceProperty]
        public bool IsPlayerDetailOpen
        {
            get { return _isPlayerDetailOpen; }
            set
            {
                if (value != _isPlayerDetailOpen)
                {
                    _isPlayerDetailOpen = value;
                    OnPropertyChangedWithValue(value, "IsPlayerDetailOpen");
                    OnPropertyChanged("ShowSubtitle");
                    OnPropertyChanged("ShowRows");
                    OnPropertyChanged("ShowEmpty");
                }
            }
        }

        /// <summary>The one-line context under the title: hidden while the player detail block is open (it does not apply there).</summary>
        [DataSourceProperty]
        public bool ShowSubtitle
        {
            get { return !_isPlayerDetailOpen; }
        }

        /// <summary>The tile grid: it has tiles (the player's own counts) and the detail block is not covering the grid area.</summary>
        [DataSourceProperty]
        public bool ShowRows
        {
            get { return _heroes.Count > 0 && !_isPlayerDetailOpen; }
        }

        /// <summary>The empty text: no companions and the detail block is not covering the list area.</summary>
        [DataSourceProperty]
        public bool ShowEmpty
        {
            get { return !_hasRows && !_isPlayerDetailOpen; }
        }

        /// <summary>Bound to the close button.</summary>
        public void ExecuteClose()
        {
            SuiteLog.UiClick("roster", "Close");
            _onClose?.Invoke();
        }

        /// <summary>Bound to the player tile: shows the player detail block in place of the list.</summary>
        public void ExecuteSelectPlayer()
        {
            SuiteLog.UiClick("roster", "tile 'Your character' -> player detail");
            IsPlayerDetailOpen = true;
        }

        /// <summary>Bound to "Back" in the player detail block.</summary>
        public void ExecuteBackToList()
        {
            SuiteLog.UiClick("roster", "player detail Back -> list");
            IsPlayerDetailOpen = false;
        }

        /// <summary>Bound to "Open character screen": the screen closes itself and opens the vanilla character screen.</summary>
        public void ExecuteOpenCharacterScreen()
        {
            SuiteLog.UiClick("roster", "Open character screen");
            _onOpenCharacterScreen?.Invoke();
        }

        /// <summary>
        /// What the suite does for the player's own hero; the one place the player status text is built, so a
        /// later feature (armor auto-equip state) extends it here.
        /// </summary>
        internal static string BuildPlayerStatusText()
        {
            return new TextObject("{=CMS_Roster_PlayerStatus}managed by you - the suite never changes your character").ToString();
        }

        /// <summary>Rebuild the tiles from the current campaign state: the player first, then every companion.</summary>
        public void Refresh()
        {
            // Clear() does not finalize the items; each tile owns a portrait image identifier that must be released.
            foreach (RosterItemVM old in Heroes)
            {
                old.OnFinalize();
            }

            Heroes.Clear();

            Hero player = Hero.MainHero;
            bool hasPlayer = player != null && !player.IsDead;
            _playerName = hasPlayer ? (player.Name?.ToString() ?? string.Empty) : string.Empty;
            PlayerStatusText = BuildPlayerStatusText();
            PlayerDetailTitle = new TextObject("{=CMS_Roster_PlayerDetailTitle}Your character: {NAME}").SetTextVariable("NAME", _playerName).ToString();
            if (hasPlayer)
            {
                Heroes.Add(new RosterItemVM(player, PlayerStatusText, hero => ExecuteSelectPlayer()));
            }

            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                SubtitleText = new TextObject("{=CMS_Roster_NoCampaign}No campaign loaded.").ToString();
                HasRows = false;
                OnPropertyChanged("ShowRows");
                ApplyLayout();
                return;
            }

            // The player is part of ManagedHeroes (the automatic passes skip him themselves), but he is
            // not a companion: his tile is the first one and is added above.
            int count = 0;
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                if (hero == Hero.MainHero)
                {
                    continue;
                }

                CompanionProfile profile = behavior.GetProfile(hero);
                string reason = behavior.SuggestArchetype(hero).Reason;
                Heroes.Add(new RosterItemVM(hero, profile, reason, _onHeroSelected));
                count++;
            }

            ApplyLayout();
            HasRows = count > 0;
            OnPropertyChanged("ShowRows");
            SubtitleText = count == 0
                ? string.Empty
                : new TextObject("{=CMS_Roster_Subtitle}Select a companion or family member to manage.").ToString();

            SuiteLog.Trace("roster screen built with " + count + " companion tile(s)");
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (RosterItemVM item in Heroes)
            {
                item.OnFinalize();
            }
        }
    }
}
