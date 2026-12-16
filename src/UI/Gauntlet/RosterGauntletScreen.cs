using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// The suite's own screen, replacing the inquiry chain that stood in for it while there was no
    /// working prefab to build on. Pushed onto the screen stack rather than swapping the game state,
    /// so the map underneath keeps running and closing simply pops back to it.
    /// </summary>
    public sealed class RosterGauntletScreen : ScreenBase
    {
        // The hero tiles use the Clan screen tuple sprite (Clan.Item.Tuple) and portrait frame, which live in this category.
        private const string ClanSpriteCategory = "ui_clan";

        private GauntletLayer _layer;
        private RosterVM _dataSource;
        private SpriteCategory _clanCategory;
        private bool _loadedClanCategory;
        private bool _layerAdded;
        private bool _failed;
        private Widget _clipRect;
        private GridWidget _grid;
        private int _appliedLayoutVersion = -1;

        /// <summary>True once the movie is on a layer; a screen that is not has nothing to show and must not block the hotkey.</summary>
        private bool IsHealthy
        {
            get { return _layerAdded && !_failed; }
        }

        /// <summary>
        /// Open the roster. Pressing the hotkey again while it is on top closes it. Never throws: a failure is
        /// logged, the player is told and no half-built window stays on the screen stack.
        /// </summary>
        public static void Open()
        {
            if (Campaign.Current == null || ScreenManager.TopScreen is MusterGauntletScreen)
            {
                return;
            }

            var top = ScreenManager.TopScreen as RosterGauntletScreen;
            if (top != null)
            {
                if (top.IsHealthy)
                {
                    top.Close();
                    return;
                }

                // Stale invisible screen (the movie never made it onto a layer): drop it and open a fresh one.
                SuiteLog.Line("dropping stale roster screen");
                top.Close();
            }

            try
            {
                SuiteLog.Line("opening companion roster screen");
                ScreenManager.PushScreen(new RosterGauntletScreen());
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("roster screen open", ex);
                ReportOpenFailure();
                (ScreenManager.TopScreen as RosterGauntletScreen)?.Close();
            }
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();

            try
            {
                // The category is shared with the Clan screen and not reference counted: only unload what this
                // screen loaded itself, or the Clan screen underneath would lose its sprites.
                _clanCategory = UIResourceManager.GetSpriteCategory(ClanSpriteCategory);
                if (_clanCategory != null && !_clanCategory.IsLoaded)
                {
                    _clanCategory = UIResourceManager.LoadSpriteCategory(ClanSpriteCategory);
                    _loadedClanCategory = true;
                }

                _dataSource = new RosterVM(Close, OnMusterSelected, OpenCharacterScreen);

                _layer = new GauntletLayer("GauntletLayer", 4000, false);
                _layer.LoadMovie("CompanionSuiteRoster", _dataSource);

                // Without the generic panel category the Escape key is not delivered as a hotkey, and the
                // screen could only be left through the button.
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                _layer.IsFocusLayer = true;

                AddLayer(_layer);
                _layerAdded = true;
                ScreenManager.TrySetFocus(_layer);
            }
            catch (System.Exception ex)
            {
                // Popping from inside the push is not safe: the first frame tick closes the screen, OnFinalize cleans up.
                SuiteLog.Error("roster screen init", ex);
                _failed = true;
                ReportOpenFailure();
            }
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);

            if (_failed)
            {
                Close();
                return;
            }

            UpdateGridLayout();

            if (_layer != null && _layer.Input.IsHotKeyReleased("Exit"))
            {
                SuiteLog.UiClick("roster", "Esc");
                // With a detail view open (player or companion), Esc steps back to the grid; the window closes on the next press.
                if (_dataSource != null && _dataSource.IsHeroDetailOpen)
                {
                    _dataSource.CloseHeroDetail();
                }
                else if (_dataSource != null && _dataSource.IsPlayerDetailOpen)
                {
                    _dataSource.ExecuteBackToList();
                }
                else
                {
                    Close();
                }
            }
        }

        /// <summary>
        /// Feeds the live size of the tile scroll area into the VM (which recomputes the layout only when it changed)
        /// and copies the result onto the grid widget. The scroll area stretches to its parent, so it does not depend
        /// on the grid content; widget sizes are scaled pixels, the layout works in unscaled units.
        /// </summary>
        private void UpdateGridLayout()
        {
            if (_layer == null || _dataSource == null || _layer.UIContext == null || _layer.UIContext.Root == null)
            {
                return;
            }

            Widget root = _layer.UIContext.Root;
            _clipRect = _clipRect ?? root.FindChild("ClipRect", true);
            _grid = _grid ?? root.FindChild("HeroList", true) as GridWidget;
            if (_clipRect == null || _grid == null)
            {
                return;
            }

            float inverse = _layer.UIContext.InverseScale;
            _dataSource.SetAvailableArea((_clipRect.Right - _clipRect.Left) * inverse, (_clipRect.Bottom - _clipRect.Top) * inverse);

            if (_appliedLayoutVersion != _dataSource.LayoutVersion)
            {
                TileGridLayoutResult layout = _dataSource.Layout;
                _grid.ColumnCount = layout.Columns;
                _grid.DefaultCellWidth = layout.CellWidth;
                _grid.DefaultCellHeight = layout.CellHeight;
                _appliedLayoutVersion = _dataSource.LayoutVersion;
            }
        }

        protected override void OnFinalize()
        {
            if (_layer != null)
            {
                if (_layerAdded)
                {
                    RemoveLayer(_layer);
                }

                _layer = null;
            }

            _dataSource?.OnFinalize();
            _dataSource = null;

            if (_loadedClanCategory && _clanCategory != null)
            {
                _clanCategory.Unload();
            }

            _clanCategory = null;

            base.OnFinalize();
        }

        private static void ReportOpenFailure()
        {
            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=CMS_Roster_MsgOpenFailed}The companion window could not be opened. See the mod log: {PATH}")
                    .SetTextVariable("PATH", SuiteLog.LogPath ?? string.Empty)
                    .ToString()));
        }

        private void Close()
        {
            if (ScreenManager.TopScreen == this)
            {
                _dataSource?.OnWindowClosing();
                ScreenManager.PopScreen();
                SuiteLog.UiWindow("roster", false);
            }
        }

        /// <summary>The Muster plan button of the hero detail: leave the roster, then open that leader's Muster window.</summary>
        private bool OnMusterSelected(Hero hero)
        {
            Close();
            if (MusterGauntletScreen.Open(hero))
            {
                return true;
            }

            // Refused after the roster was closed (state changed meanwhile): bring the roster back so the player
            // is not dropped onto the map with nothing visible.
            SuiteLog.Line("muster hand-off refused after closing the roster: reopening the roster");
            Open();
            return false;
        }

        /// <summary>
        /// "Open character screen" in the player detail: close this screen first (a game state pushed under a focus
        /// layer would leave the input restrictions in place), then push the vanilla character screen like the
        /// C key does - only from the map, where that key works. Otherwise the player is told.
        /// </summary>
        private void OpenCharacterScreen()
        {
            Close();

            try
            {
                if (Hero.MainHero != null && !Hero.MainHero.IsDead && Game.Current != null
                    && Game.Current.GameStateManager.ActiveState is MapState)
                {
                    GameStateManager states = Game.Current.GameStateManager;
                    states.PushState(states.CreateState<CharacterDeveloperState>());
                    SuiteLog.UiResult("roster", "Open character screen", "character screen opened");
                    return;
                }

                SuiteLog.UiResult("roster", "Open character screen", "not opened: not on the map or hero dead");
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("roster open character screen", ex);
            }

            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=CMS_Roster_MsgCharacterScreenFailed}The character screen cannot be opened right now.").ToString()));
        }
    }
}
