using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// The per-leader Muster window. Pushed onto the screen stack like the roster, so closing pops back
    /// to whatever was underneath (map or Clan screen). Esc, Cancel and the corner button discard; Done stores.
    /// </summary>
    public sealed class MusterGauntletScreen : ScreenBase
    {
        // Sprites of the Clan fill bars and divider live in this category (SandBoxSpriteData.xml).
        private const string ClanSpriteCategory = "ui_clan";

        private readonly Hero _leader;
        private GauntletLayer _layer;
        private MusterVM _dataSource;
        private SpriteCategory _clanCategory;
        private bool _loadedClanCategory;
        private bool _layerAdded;
        private bool _failed;

        private MusterGauntletScreen(Hero leader)
        {
            _leader = leader;
        }

        /// <summary>
        /// Opens the window for an eligible leader, unless a Muster window is already on top. Never throws: a failure
        /// is logged, the player is told and no half-built window stays on the screen stack.
        /// </summary>
        public static void Open(Hero leader)
        {
            try
            {
                MusterService service = SuiteServices.MusterService;
                if (Campaign.Current == null || service == null || leader == null || !service.IsEligible(leader)
                    || ScreenManager.TopScreen is MusterGauntletScreen)
                {
                    return;
                }

                SuiteLog.Line("opening muster window for " + leader.Name);
                ScreenManager.PushScreen(new MusterGauntletScreen(leader));
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("muster window open", ex);
                ReportOpenFailure();
                if (ScreenManager.TopScreen is MusterGauntletScreen top)
                {
                    top.Close();
                }
            }
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();

            try
            {
                // The category is shared with the Clan screen and not reference counted: only unload what
                // this window loaded itself, or the Clan screen underneath would lose its sprites.
                _clanCategory = UIResourceManager.GetSpriteCategory(ClanSpriteCategory);
                if (_clanCategory != null && !_clanCategory.IsLoaded)
                {
                    _clanCategory = UIResourceManager.LoadSpriteCategory(ClanSpriteCategory);
                    _loadedClanCategory = true;
                }

                _dataSource = new MusterVM(_leader, Close);

                _layer = new GauntletLayer("GauntletLayer", 4000, false);
                _layer.LoadMovie("CompanionSuiteMuster", _dataSource);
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
                SuiteLog.Error("muster window init", ex);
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

            // An open inquiry (name / delete confirmation) takes Esc itself.
            if (_layer != null && _layer.Input.IsHotKeyReleased("Exit") && !InformationManager.IsAnyInquiryActive())
            {
                Close();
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
                new TextObject("{=CMS_Muster_MsgOpenFailed}The muster window could not be opened. See the mod log.").ToString()));
        }

        private void Close()
        {
            if (ScreenManager.TopScreen == this)
            {
                ScreenManager.PopScreen();
            }
        }
    }
}
