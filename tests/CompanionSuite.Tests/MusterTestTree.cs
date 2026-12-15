using System.Collections.Generic;
using CompanionSuite.Muster;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// recruit(1,Inf) -> footman(2,Inf) -> legion(3,Inf) -> guard(4,Inf)
    ///                                  -> archer(3,Ranged) -> sharp(4,Ranged)
    /// hrecruit(1,Cav) -> rider(2,Cav) -> knight(3,Cav)
    ///                                 -> harcher(3,HorseArcher)
    /// mergeU1(2,Inf) -> mergeA(3,Inf), mergeB(3,Ranged)     (merge node: mergeA has two parents)
    /// mergeU2(2,Inf) -> mergeA
    /// loopA(1,Inf) -> loopB(2,Inf) -> loopA   (cycle, must not hang)
    /// </summary>
    internal sealed class MusterTestTree : ITroopTree
    {
        private readonly Dictionary<string, TroopNode> _nodes = new Dictionary<string, TroopNode>();

        public MusterTestTree()
        {
            Add("recruit", 1, TroopClass.Infantry, "footman");
            Add("footman", 2, TroopClass.Infantry, "legion", "archer");
            Add("legion", 3, TroopClass.Infantry, "guard");
            Add("guard", 4, TroopClass.Infantry);
            Add("archer", 3, TroopClass.Ranged, "sharp");
            Add("sharp", 4, TroopClass.Ranged);
            Add("hrecruit", 1, TroopClass.Cavalry, "rider");
            Add("rider", 2, TroopClass.Cavalry, "knight", "harcher");
            Add("knight", 3, TroopClass.Cavalry);
            Add("harcher", 3, TroopClass.HorseArcher);
            Add("mergeU1", 2, TroopClass.Infantry, "mergeA", "mergeB");
            Add("mergeU2", 2, TroopClass.Infantry, "mergeA");
            Add("mergeA", 3, TroopClass.Infantry);
            Add("mergeB", 3, TroopClass.Ranged);
            Add("loopA", 1, TroopClass.Infantry, "loopB");
            Add("loopB", 2, TroopClass.Infantry, "loopA");
        }

        private void Add(string id, int tier, TroopClass c, params string[] targets)
        {
            _nodes[id] = new TroopNode(id, tier, c, targets);
        }

        public TroopNode Get(string troopId)
        {
            TroopNode n;
            return troopId != null && _nodes.TryGetValue(troopId, out n) ? n : null;
        }

        public IReadOnlyList<string> GetRoots(string cultureId)
        {
            return cultureId == "test" ? new[] { "recruit", "hrecruit" } : new string[0];
        }
    }
}
