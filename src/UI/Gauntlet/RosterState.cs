using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// Game state of the Alt+A roster window. Like the vanilla panels (inventory, Clan, character) and the Muster
    /// window it is a state on the game state stack, not a bare pushed screen: the campaign only advances inside
    /// <c>MapState.OnTick</c> (which ticks <c>Campaign.RealTick</c>/<c>Tick</c> only while it is the active state),
    /// so while this state is active the campaign time stands still and the map receives no input. Nothing touches
    /// <see cref="Campaign.TimeControlMode"/>: popping the state returns to exactly the mode that was running before.
    /// </summary>
    public sealed class RosterState : GameState
    {
        public override bool IsMenuState => true;

        /// <summary>The campaign time mode when the window opened, for the proof log (it is never changed by the window).</summary>
        public CampaignTimeControlMode TimeModeAtOpen { get; set; }
    }
}
