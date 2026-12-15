using System;
using System.Collections.Generic;

namespace CompanionSuite.Muster
{
    /// <summary>One troop type of a culture tree, engine-free.</summary>
    public sealed class TroopNode
    {
        public TroopNode(string id, int tier, TroopClass troopClass, IEnumerable<string> upgradeTargetIds)
        {
            Id = id ?? string.Empty;
            Tier = tier;
            TroopClass = troopClass;
            var list = new List<string>();
            if (upgradeTargetIds != null)
            {
                foreach (var t in upgradeTargetIds)
                {
                    if (!string.IsNullOrEmpty(t)) list.Add(t);
                }
            }
            UpgradeTargetIds = list;
        }

        public string Id { get; }

        public int Tier { get; }

        public TroopClass TroopClass { get; }

        /// <summary>Ids of the direct upgrade targets, in tree order. Never null.</summary>
        public IReadOnlyList<string> UpgradeTargetIds { get; }
    }
}
