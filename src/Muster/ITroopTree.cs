using System.Collections.Generic;

namespace CompanionSuite.Muster
{
    /// <summary>Engine-free view of the troop trees; the connector builds it from the game cultures.</summary>
    public interface ITroopTree
    {
        /// <summary>The node for a troop id, or null when the id is not in the tree.</summary>
        TroopNode Get(string troopId);

        /// <summary>Root troops (recruit / elite recruit) of a culture, in a stable order. Empty if unknown.</summary>
        IReadOnlyList<string> GetRoots(string cultureId);
    }
}
