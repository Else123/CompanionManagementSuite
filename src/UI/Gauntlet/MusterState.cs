using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// Game state of the per-leader Muster window. Opening it as a state (like the vanilla Clan or banner editor
    /// panels) instead of a bare pushed screen keeps the campaign map bar out of the way: while a navigation
    /// panel state is active the map bar reads panel hotkeys from the top screen's layer, which a bare screen
    /// over the Clan panel does not provide.
    /// </summary>
    public sealed class MusterState : GameState
    {
        // Required by the new() constraint of GameStateManager.CreateState; a state without a leader closes itself.
        public MusterState()
        {
        }

        public MusterState(Hero leader)
        {
            Leader = leader;
        }

        public override bool IsMenuState => true;

        /// <summary>The party leader whose troop plan the window edits.</summary>
        public Hero Leader { get; }
    }
}
