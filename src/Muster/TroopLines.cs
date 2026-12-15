using System;
using System.Collections.Generic;
using System.Linq;

namespace CompanionSuite.Muster
{
    /// <summary>Lists the troops of a culture tree in display order: line by line, each line by tier.</summary>
    public static class TroopLines
    {
        /// <summary>
        /// One line per root troop: every troop reachable from the root that no earlier line already
        /// listed, ordered by tier (ties keep tree order). Each troop appears once; cycle-safe.
        /// </summary>
        public static IReadOnlyList<TroopNode> Collect(ITroopTree tree, string cultureId)
        {
            var result = new List<TroopNode>();
            if (tree == null)
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string root in tree.GetRoots(cultureId))
            {
                var line = new List<TroopNode>();
                var pending = new Stack<string>();
                pending.Push(root);
                while (pending.Count > 0)
                {
                    string id = pending.Pop();
                    TroopNode node = seen.Contains(id) ? null : tree.Get(id);
                    if (node == null)
                    {
                        continue;
                    }

                    seen.Add(id);
                    line.Add(node);
                    for (int i = node.UpgradeTargetIds.Count - 1; i >= 0; i--)
                    {
                        pending.Push(node.UpgradeTargetIds[i]);
                    }
                }

                result.AddRange(line.OrderBy(n => n.Tier));
            }

            return result;
        }
    }
}
