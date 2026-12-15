using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Muster;
using Xunit;

namespace CompanionSuite.Tests
{
    public class TroopLinesTests
    {
        [Fact]
        public void LinesFollowRootOrderAndTiersAscend()
        {
            string[] ids = TroopLines.Collect(new MusterTestTree(), "test").Select(n => n.Id).ToArray();

            Assert.Equal(new[] { "recruit", "footman", "legion", "archer", "guard", "sharp", "hrecruit", "rider", "knight", "harcher" }, ids);
        }

        [Fact]
        public void UnknownCultureAndNullTreeGiveNothing()
        {
            Assert.Empty(TroopLines.Collect(new MusterTestTree(), "nope"));
            Assert.Empty(TroopLines.Collect(null, "test"));
        }

        [Fact]
        public void CyclicUpgradeData_ListsEachTroopOnceAndTerminates()
        {
            var tree = new LocalTree("c", "x")
                .Add("x", 1, "y")
                .Add("y", 2, "x", "z")
                .Add("z", 3, "y");

            Assert.Equal(new[] { "x", "y", "z" }, TroopLines.Collect(tree, "c").Select(n => n.Id).ToArray());
        }

        [Fact]
        public void DiamondShape_ListsTheMergeTroopOnce()
        {
            var tree = new LocalTree("c", "r")
                .Add("r", 1, "a", "b")
                .Add("a", 2, "d")
                .Add("b", 2, "d")
                .Add("d", 3);

            Assert.Equal(new[] { "r", "a", "b", "d" }, TroopLines.Collect(tree, "c").Select(n => n.Id).ToArray());
        }

        [Fact]
        public void SecondRootSharingTroopsDoesNotRepeatThem()
        {
            var tree = new LocalTree("c", "r1", "r2")
                .Add("r1", 1, "m")
                .Add("r2", 1, "m", "n")
                .Add("m", 2)
                .Add("n", 2);

            Assert.Equal(new[] { "r1", "m", "r2", "n" }, TroopLines.Collect(tree, "c").Select(n => n.Id).ToArray());
        }

        private sealed class LocalTree : ITroopTree
        {
            private readonly string _culture;
            private readonly string[] _roots;
            private readonly Dictionary<string, TroopNode> _nodes = new Dictionary<string, TroopNode>();

            public LocalTree(string culture, params string[] roots)
            {
                _culture = culture;
                _roots = roots;
            }

            public LocalTree Add(string id, int tier, params string[] targets)
            {
                _nodes[id] = new TroopNode(id, tier, TroopClass.Infantry, targets);
                return this;
            }

            public TroopNode Get(string troopId)
            {
                TroopNode n;
                return troopId != null && _nodes.TryGetValue(troopId, out n) ? n : null;
            }

            public IReadOnlyList<string> GetRoots(string cultureId)
            {
                return cultureId == _culture ? _roots : new string[0];
            }
        }
    }
}
