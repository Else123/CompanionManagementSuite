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

        public InventoryOpenListener(AutoEquipService service, PartyRoleService roleService)
        {
            _service = service;
            _roleService = roleService;
        }

        public void OnPushState(GameState gameState, bool isTopGameState)
        {
            if (!(gameState is InventoryState))
            {
                return;
            }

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
