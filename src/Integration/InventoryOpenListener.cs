using CompanionSuite.Diagnostics;
using TaleWorlds.CampaignSystem.GameState;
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
            }
        }

        private void OnInventoryOpened(GameState gameState)
        {
            if (!(gameState is InventoryState))
            {
                return;
            }

            // Re-read settings here so a change in MCM takes effect without restarting the game.
            Config.SettingsBridge.Apply();

            int changed = _service.RunAutomaticPass();
            if (changed > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMSAutoEquipped}Companion Suite: updated {COUNT} equipment slots.")
                        .SetTextVariable("COUNT", changed).ToString(),
                    Colors.Green));
            }

            int roles = _roleService != null ? _roleService.RunAutomaticPass() : 0;
            if (roles > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMSAutoRoles}Companion Suite: reassigned {COUNT} party role(s).")
                        .SetTextVariable("COUNT", roles).ToString(),
                    Colors.Green));
            }

            int developed = _developmentService != null ? _developmentService.RunAutomaticPass() : 0;
            if (developed > 0)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=CMSAutoDevelop}Companion Suite: {COUNT} development change(s).")
                        .SetTextVariable("COUNT", developed).ToString(),
                    Colors.Green));
            }
        }

        public void OnCreateState(GameState gameState)
        {
        }

        public void OnPopState(GameState gameState)
        {
        }

        public void OnCleanStates()
        {
        }

        public void OnSavedGameLoadFinished()
        {
        }
    }
}
