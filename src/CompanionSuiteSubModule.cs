using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using CompanionSuite.Equip;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using CompanionSuite.UI;

namespace CompanionSuite
{
    /// <summary>
    /// Module entry point. Slice 0 wires up the campaign behavior that owns companion profiles;
    /// equip/development/party-role/task automation are added in later slices.
    /// </summary>
    public class CompanionSuiteSubModule : MBSubModuleBase
    {
        // Rising-edge latch so holding the combo opens the roster once, not every tick.
        private bool _rosterHotkeyDown;
        private InventoryOpenListener _inventoryListener;

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=CMSStartup}Companion Management Suite loaded. Press Alt+A on the map to manage companions.").ToString(),
                Colors.Green));
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (Campaign.Current == null)
            {
                return;
            }

            // Alt+A, not Alt+C: vanilla fires its own map shortcuts (C = character screen) without
            // checking whether Alt is held, so any modifier combo over a bound letter opens both screens.
            bool combo = Input.IsKeyDown(InputKey.LeftAlt) && Input.IsKeyDown(InputKey.A);
            if (combo && !_rosterHotkeyDown && IsOnMap() && !InformationManager.IsAnyInquiryActive())
            {
                CompanionRosterInquiry.Open();
            }

            _rosterHotkeyDown = combo;
        }

        private static bool IsOnMap()
        {
            var stateManager = Game.Current?.GameStateManager;
            return stateManager != null && stateManager.ActiveState is MapState;
        }

        protected override void InitializeGameStarter(Game game, IGameStarter gameStarterObject)
        {
            base.InitializeGameStarter(game, gameStarterObject);
            if (game.GameType is Campaign && gameStarterObject is CampaignGameStarter campaignStarter)
            {
                AddBehaviors(campaignStarter);
            }
        }

        private void AddBehaviors(CampaignGameStarter campaignStarter)
        {
            // Single registration seam; later slices add their behaviors alongside this one.
            var behavior = new CompanionSuiteBehavior();
            campaignStarter.AddBehavior(behavior);

            var applier = new EquipApplier(new ArmorSelector(), new WeaponSelector());
            var service = new AutoEquipService(behavior, applier);
            var roleService = new PartyRoleService(behavior);
            CompanionRosterInquiry.EquipService = service;
            CompanionRosterInquiry.RoleService = roleService;
            RegisterInventoryListener(service, roleService);
        }

        /// <summary>
        /// Hook the automatic equip pass onto the inventory screen opening. Re-registering on a new
        /// campaign replaces the previous listener so a reloaded session never accumulates duplicates.
        /// </summary>
        private void RegisterInventoryListener(AutoEquipService service, PartyRoleService roleService)
        {
            var stateManager = Game.Current?.GameStateManager;
            if (stateManager == null)
            {
                return;
            }

            if (_inventoryListener != null)
            {
                stateManager.UnregisterListener(_inventoryListener);
            }

            _inventoryListener = new InventoryOpenListener(service, roleService);
            stateManager.RegisterListener(_inventoryListener);
        }
    }
}
