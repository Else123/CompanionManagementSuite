using CompanionSuite.Diagnostics;
using CompanionSuite.Equip;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Runs the automatic equip and party-role passes when the inventory screen opens. Implemented as
    /// a game-state listener rather than a Harmony patch: it relies only on the public state lifecycle,
    /// which survives game updates far better than patching UI internals.
    /// </summary>
    public sealed class InventoryOpenListener : IGameStateManagerListener
    {
        private readonly AutoEquipService _service;
        private readonly PartyRoleService _roleService;
        private readonly DevelopmentService _developmentService;

        // The state's InventoryLogic is already null in OnPopState, so the subscribed instance is kept.
        private InventoryLogic _watchedLogic;
        private AutoEquipSession _session;

        public InventoryOpenListener(
            AutoEquipService service,
            PartyRoleService roleService,
            DevelopmentService developmentService)
        {
            _service = service;
            _roleService = roleService;
            _developmentService = developmentService;
        }

        public void OnPushState(GameState gameState, bool isTopGameState)
        {
            // An exception escaping a game-state listener crashes the screen transition, so nothing
            // may leak out of here - not even from the message calls.
            try
            {
                OnInventoryOpened(gameState);
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("inventory-open pass", ex);
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }
        }

        private void OnInventoryOpened(GameState gameState)
        {
            if (!(gameState is InventoryState))
            {
                return;
            }

            // Assumes one inventory at a time; drop any session left over from an earlier visit.
            StopWatching();

            // Re-read settings here so a change in MCM takes effect without restarting the game.
            Config.SettingsBridge.Apply();

            int changed = _service.RunAutomaticPass();
            var session = new AutoEquipSession(changed);
            InventoryLogic logic = ((InventoryState)gameState).InventoryLogic;
            if (CanRollBack(logic))
            {
                WatchForReset(logic, session);
            }
            else
            {
                // Vanilla's snapshot would not cover our changes (no logic, or a sub-party inventory),
                // so a later reset cannot undo them: report right away, as before.
                ShowNotice(session.OnClosed(), session.ChangedSlots);
            }

            int roles = _roleService != null ? _roleService.RunAutomaticPass() : 0;
            if (roles > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMS_Auto_Roles}Companion Suite: reassigned {COUNT} party role(s).")
                        .SetTextVariable("COUNT", roles).ToString(),
                    Colors.Green));
            }

            int developed = _developmentService != null ? _developmentService.RunAutomaticPass() : 0;
            if (developed > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMS_Auto_Develop}Companion Suite: {COUNT} development change(s).")
                        .SetTextVariable("COUNT", developed).ToString(),
                    Colors.Green));
            }
        }

        public void OnCreateState(GameState gameState)
        {
        }

        public void OnPopState(GameState gameState)
        {
            if (!(gameState is InventoryState))
            {
                return;
            }

            try
            {
                AutoEquipSession session = _session;
                StopWatching();
                if (session != null)
                {
                    ShowNotice(session.OnClosed(), session.ChangedSlots);
                }
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("inventory-close pass", ex);
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }
        }

        public void OnCleanStates()
        {
            StopWatching();
        }

        // Vanilla snapshots only the logic's owner party; our pass changes the main party.
        private static bool CanRollBack(InventoryLogic logic)
        {
            return logic != null && logic.OwnerParty == MobileParty.MainParty;
        }

        private void WatchForReset(InventoryLogic logic, AutoEquipSession session)
        {
            _watchedLogic = logic;
            _session = session;
            _watchedLogic.AfterReset += OnAfterReset;
        }

        private void StopWatching()
        {
            if (_watchedLogic != null)
            {
                _watchedLogic.AfterReset -= OnAfterReset;
            }

            _watchedLogic = null;
            _session = null;
        }

        private void OnAfterReset(InventoryLogic logic, bool fromCancel)
        {
            try
            {
                if (_session != null)
                {
                    AutoEquipNotice notice = _session.OnReset(fromCancel);
                    if (notice == AutoEquipNotice.RevertedByCancel || notice == AutoEquipNotice.RevertedByReset)
                    {
                        _service.RollBackPlayerArmorPass();
                    }

                    ShowNotice(notice, _session.ChangedSlots);
                }
            }
            catch (System.Exception ex)
            {
                SuiteLog.Error("inventory-reset pass", ex);
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }
        }

        private static void ShowNotice(AutoEquipNotice notice, int changed)
        {
            string text;
            Color color = Colors.Green;
            switch (notice)
            {
                case AutoEquipNotice.Applied:
                    text = new TextObject("{=CMS_Auto_Equipped}Companion Suite: updated {COUNT} equipment slots.")
                        .SetTextVariable("COUNT", changed).ToString();
                    break;
                case AutoEquipNotice.RevertedByCancel:
                    text = new TextObject("{=CMS_Auto_EquipCancelled}Companion Suite: inventory cancelled, automatic equipment changes were rolled back.").ToString();
                    color = Colors.Yellow;
                    break;
                case AutoEquipNotice.RevertedByReset:
                    text = new TextObject("{=CMS_Auto_EquipReset}Companion Suite: inventory reset, automatic equipment changes were rolled back.").ToString();
                    color = Colors.Yellow;
                    break;
                default:
                    return;
            }

            InformationManager.DisplayMessage(new InformationMessage(text, color));
        }

        public void OnSavedGameLoadFinished()
        {
        }
    }
}
