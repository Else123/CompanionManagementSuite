using System;
using System.Collections.Generic;

namespace CompanionSuite.Muster
{
    /// <summary>A leader's troop composition target: culture id plus target count per troop id.</summary>
    public sealed class MusterPlan
    {
        private readonly Dictionary<string, int> _targets = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Largest accepted target per troop; larger values are capped to it.</summary>
        public const int MaxTarget = 9999;

        /// <summary>Entries with a non-positive count or an empty id are dropped; counts are capped at <see cref="MaxTarget"/>.</summary>
        public MusterPlan(string cultureId, IEnumerable<KeyValuePair<string, int>> targets)
        {
            CultureId = cultureId ?? string.Empty;
            if (targets == null) return;
            foreach (var kv in targets)
            {
                if (string.IsNullOrEmpty(kv.Key) || kv.Value <= 0) continue;
                _targets[kv.Key] = Math.Min(kv.Value, MaxTarget);
            }
        }

        public string CultureId { get; }

        /// <summary>Planned troops with a positive target.</summary>
        public IReadOnlyDictionary<string, int> Targets => _targets;

        public bool IsEmpty => _targets.Count == 0;

        /// <summary>Short text for logs: "none" or "culture empire: 3 troop type(s), 40 troop(s)".</summary>
        public static string Describe(MusterPlan plan)
        {
            if (plan == null || plan.IsEmpty)
            {
                return "none";
            }

            int total = 0;
            foreach (int count in plan._targets.Values)
            {
                total += count;
            }

            return "culture " + plan.CultureId + ": " + plan._targets.Count + " troop type(s), " + total + " troop(s)";
        }

        /// <summary>Target for a troop id; 0 when the troop is not planned.</summary>
        public int GetTarget(string troopId)
        {
            int v;
            return troopId != null && _targets.TryGetValue(troopId, out v) ? v : 0;
        }
    }
}
