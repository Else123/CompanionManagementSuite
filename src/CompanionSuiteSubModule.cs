using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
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
        // Rising-edge latch so holding Alt+C opens the roster once, not every tick.
        private bool _rosterHotkeyDown;

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            InformationManager.DisplayMessage(new InformationMessage(
                new TextObject("{=CMSStartup}Companion Management Suite loaded.").ToString(),
                Colors.Green));
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (Campaign.Current == null)
            {
                return;
            }

            bool combo = Input.IsKeyDown(InputKey.LeftAlt) && Input.IsKeyDown(InputKey.C);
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

        private static void AddBehaviors(CampaignGameStarter campaignStarter)
        {
            // Single registration seam; later slices add their behaviors alongside this one.
            campaignStarter.AddBehavior(new CompanionSuiteBehavior());
        }
    }
}
