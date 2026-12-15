using System;
using System.Collections.Generic;

namespace CompanionSuite.Muster
{
    /// <summary>
    /// Maps a <see cref="MusterPlan"/> to and from the strings stored in a save (<c>troopId=count;...</c>),
    /// using the same entry rules as <see cref="MusterPresetFormat"/>. Never throws.
    /// </summary>
    public static class MusterPlanCodec
    {
        public static string EncodeTargets(MusterPlan plan)
        {
            return plan == null ? string.Empty : MusterPresetFormat.SerializeTargets(plan.Targets);
        }

        /// <summary>
        /// The plan for the stored strings; a malformed targets string gives an empty plan for the culture.
        /// Entries whose id fails <paramref name="isKnownTroop"/> are dropped (null accepts every id).
        /// </summary>
        public static MusterPlan Decode(string cultureId, string targets, Func<string, bool> isKnownTroop)
        {
            var parsed = MusterPresetFormat.ParseTargets(targets ?? string.Empty, isKnownTroop);
            return new MusterPlan(cultureId, parsed);
        }

        /// <summary>
        /// <paramref name="edited"/> plus the targets of <paramref name="stored"/> whose id fails
        /// <paramref name="isKnownTroop"/> (e.g. troops of a mod that is not loaded right now), so saving an edited
        /// plan does not silently erase them. Only when both plans belong to the same culture id; the edited
        /// targets win on a clash. Anything else returns <paramref name="edited"/> unchanged.
        /// </summary>
        public static MusterPlan KeepUnknownTargets(MusterPlan edited, MusterPlan stored, Func<string, bool> isKnownTroop)
        {
            if (edited == null || stored == null || isKnownTroop == null
                || !string.Equals(edited.CultureId, stored.CultureId, StringComparison.Ordinal))
            {
                return edited;
            }

            var merged = new List<KeyValuePair<string, int>>(edited.Targets);
            bool added = false;
            foreach (KeyValuePair<string, int> target in stored.Targets)
            {
                if (!edited.Targets.ContainsKey(target.Key) && !isKnownTroop(target.Key))
                {
                    merged.Add(target);
                    added = true;
                }
            }

            return added ? new MusterPlan(edited.CultureId, merged) : edited;
        }

        /// <summary>
        /// The stored fields after storing <paramref name="plan"/>: version, culture and targets are replaced; the
        /// reserved composition-share fields (<see cref="StoredPlanFields.Mode"/>, <see cref="StoredPlanFields.Shares"/>)
        /// of an existing entry are kept. <paramref name="existing"/> is not modified.
        /// </summary>
        public static StoredPlanFields WithPlan(StoredPlanFields existing, MusterPlan plan, int version)
        {
            return new StoredPlanFields
            {
                Version = version,
                CultureId = plan == null ? string.Empty : plan.CultureId,
                Targets = EncodeTargets(plan),
                Mode = existing == null ? 0 : existing.Mode,
                Shares = existing == null ? string.Empty : existing.Shares ?? string.Empty
            };
        }
    }
}

namespace CompanionSuite.Muster
{
    /// <summary>Engine-free copy of the fields saved per leader (mirrors the save-side plan data).</summary>
    public sealed class StoredPlanFields
    {
        public int Version { get; set; }

        public string CultureId { get; set; }

        public string Targets { get; set; }

        /// <summary>0 = per-troop targets, 1 = composition shares (reserved).</summary>
        public int Mode { get; set; }

        public string Shares { get; set; }
    }
}
