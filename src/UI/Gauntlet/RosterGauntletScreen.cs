using CompanionSuite.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// The suite's own screen, replacing the inquiry chain that stood in for it while there was no
    /// working prefab to build on. Pushed onto the screen stack rather than swapping the game state,
    /// so the map underneath keeps running and closing simply pops back to it.
    /// </summary>
    public sealed class RosterGauntletScreen : ScreenBase
    {
        private GauntletLayer _layer;
        private RosterVM _dataSource;

        /// <summary>Open the roster, unless it is already on top.</summary>
        public static void Open()
        {
            if (Campaign.Current == null || ScreenManager.TopScreen is RosterGauntletScreen
                || ScreenManager.TopScreen is MusterGauntletScreen)
            {
                return;
            }

            SuiteLog.Line("opening companion roster screen");
            ScreenManager.PushScreen(new RosterGauntletScreen());
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();

            _dataSource = new RosterVM(Close, OnHeroSelected, OnMusterSelected);

            _layer = new GauntletLayer("GauntletLayer", 4000, false);
            _layer.LoadMovie("CompanionSuiteRoster", _dataSource);

            // Without the generic panel category the Escape key is not delivered as a hotkey, and the
            // screen could only be left through the button.
            _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
            _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
            _layer.IsFocusLayer = true;

            AddLayer(_layer);
            ScreenManager.TrySetFocus(_layer);
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);

            if (_layer != null && _layer.Input.IsHotKeyReleased("Exit"))
            {
                Close();
            }
        }

        protected override void OnFinalize()
        {
            if (_layer != null)
            {
                RemoveLayer(_layer);
                _layer = null;
            }

            _dataSource?.OnFinalize();
            _dataSource = null;

            base.OnFinalize();
        }

        private void Close()
        {
            if (ScreenManager.TopScreen == this)
            {
                ScreenManager.PopScreen();
            }
        }

        /// <summary>
        /// A row was clicked. The per-hero editor is still the inquiry version, so the screen closes
        /// first - stacking an inquiry over a focus layer would leave the input restrictions in place.
        /// </summary>
        private void OnHeroSelected(Hero hero)
        {
            Close();
            HeroScreen.OpenRoleEditor(hero);
        }

        /// <summary>The Muster plan button of a row: leave the roster, then open that leader's Muster window.</summary>
        private void OnMusterSelected(Hero hero)
        {
            Close();
            MusterGauntletScreen.Open(hero);
        }
    }
}
