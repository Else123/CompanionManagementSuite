using System.Reflection;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// The per-leader Muster window: the screen of <see cref="MusterState"/>. Pushing the state on top of the map or
    /// the Clan panel and popping it again returns to whatever was underneath, the same way the vanilla panels
    /// stack. Esc, Cancel and the corner button discard; Done stores.
    /// </summary>
    [GameStateScreen(typeof(MusterState))]
    public sealed class MusterGauntletScreen : ScreenBase, IGameStateListener
    {
        // Sprites of the Clan fill bars and divider live in this category (SandBoxSpriteData.xml).
        private const string ClanSpriteCategory = "ui_clan";

        private readonly MusterState _state;
        private GauntletLayer _layer;
        private MusterVM _dataSource;
        private SpriteCategory _clanCategory;
        private bool _loadedClanCategory;
        private bool _layerAdded;
        private bool _failed;

        /// <summary>Created by the game's state screen manager when a <see cref="MusterState"/> is created.</summary>
        public MusterGauntletScreen(MusterState state)
        {
            _state = state;
        }

        /// <summary>
        /// Opens the window for an eligible leader, unless a Muster window is already open. Never throws: a failure
        /// is logged, the player is told and no half-built window stays open.
        /// </summary>
        public static bool Open(Hero leader)
        {
            GameStateManager states = Game.Current?.GameStateManager;
            try
            {
                MusterService service = SuiteServices.MusterService;
                if (Campaign.Current == null || states == null || service == null || leader == null
                    || !service.IsEligible(leader) || states.ActiveState is MusterState)
                {
                    return false;
                }

                // The game creates this screen while creating the state. Without it (screen type not collected)
                // pushing would deactivate the panel underneath and then fail on a missing listener: stop here.
                MusterState state = states.CreateState<MusterState>(leader);
                if (state.GetListenerOfType<MusterGauntletScreen>() == null)
                {
                    SuiteLog.Warn("muster window open: no screen registered for the muster state");
                    SuiteLog.Count("muster", ProofOutcome.Failed);
                    ReportOpenFailure();
                    return false;
                }

                // The Clan panel rebuilds itself when it becomes active again; point it at this leader's party
                // so closing the window lands on the row the player came from.
                if (states.ActiveState is ClanState clanState)
                {
                    ReturnClanPanelToParty(clanState, leader.PartyBelongedTo?.Party);
                }

                SuiteLog.UiWindow("muster window (" + leader.Name + ")", true);
                states.PushState(state);
                return true;
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("muster window open", ex);
                SuiteLog.Count("muster", ProofOutcome.Failed);
                ReportOpenFailure();
                try
                {
                    if (states != null && states.ActiveState is MusterState)
                    {
                        states.PopState();
                    }
                }
                catch (System.Exception popEx)
                {
                    SuiteLog.Error("muster window open cleanup", popEx);
                    SuiteLog.Count("muster", ProofOutcome.Failed);
                }

                return false;
            }
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();

            try
            {
                Hero leader = _state?.Leader;
                if (leader == null)
                {
                    throw new System.InvalidOperationException("muster state without a leader");
                }

                // The category is shared with the Clan screen and not reference counted: only unload what
                // this window loaded itself, or the Clan screen underneath would lose its sprites.
                _clanCategory = UIResourceManager.GetSpriteCategory(ClanSpriteCategory);
                if (_clanCategory != null && !_clanCategory.IsLoaded)
                {
                    _clanCategory = UIResourceManager.LoadSpriteCategory(ClanSpriteCategory);
                    _loadedClanCategory = true;
                }

                _dataSource = new MusterVM(leader, Close);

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
                // Popping from inside the push is not safe: the first frame tick closes the window, OnFinalize cleans up.
                SuiteLog.Error("muster window init", ex);
                SuiteLog.Count("muster", ProofOutcome.Failed);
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
            SuiteLog.UiWindow("muster window (" + (_state?.Leader != null ? _state.Leader.Name.ToString() : "no leader") + ")", false);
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

        // The layer lives with the screen (OnInitialize / OnFinalize); the state callbacks have nothing to add.
        void IGameStateListener.OnActivate()
        {
        }

        void IGameStateListener.OnDeactivate()
        {
        }

        void IGameStateListener.OnInitialize()
        {
        }

        void IGameStateListener.OnFinalize()
        {
        }

        private static void ReportOpenFailure()
        {
            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=CMS_Muster_MsgOpenFailed}The muster window could not be opened. See the mod log.").ToString()));
        }

        /// <summary>
        /// Sets the Clan state's initial selection (private setters in vanilla) to the given party. Best effort: if
        /// the members change in a game update, the Clan panel just opens on its default tab again. Deliberately
        /// lasting: later reactivations of the same Clan state (e.g. after the banner editor) also land on this party.
        /// </summary>
        private static void ReturnClanPanelToParty(ClanState clanState, PartyBase party)
        {
            if (party == null)
            {
                return;
            }

            try
            {
                MethodInfo setHero = typeof(ClanState).GetProperty("InitialSelectedHero")?.GetSetMethod(true);
                MethodInfo setParty = typeof(ClanState).GetProperty("InitialSelectedParty")?.GetSetMethod(true);
                if (setHero == null || setParty == null)
                {
                    SuiteLog.Trace("clan panel return selection not available");
                    return;
                }

                // The hero selection wins over the party selection in the Clan screen, so clear it.
                setHero.Invoke(clanState, new object[] { null });
                setParty.Invoke(clanState, new object[] { party });
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("clan panel return selection", ex);
                SuiteLog.Count("muster", ProofOutcome.Failed);
            }
        }

        private void Close()
        {
            GameStateManager states = Game.Current?.GameStateManager;
            if (states != null && states.ActiveState == _state)
            {
                states.PopState();
            }
        }
    }
}
