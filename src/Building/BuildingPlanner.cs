using System.Collections.Generic;
using CompanionSuite.Assignments;

namespace CompanionSuite.Building
{
    /// <summary>
    /// Picks what a settlement should build next when its queue has run dry. Deliberately conservative:
    /// it only ever answers "what would be sensible now", and the caller only asks when the player has
    /// left nothing queued - an existing order is never second-guessed.
    ///
    /// The choice follows what the town is short of: a place losing loyalty gets something that holds
    /// it together, a hungry one gets food, and an otherwise healthy town is simply built out further.
    /// </summary>
    public sealed class BuildingPlanner
    {
        /// <summary>
        /// Next building to start, or null when everything is already at its maximum tier.
        /// </summary>
        public BuildingChoice PickNext(IReadOnlyList<BuildingCandidate> candidates, SettlementNeed need)
        {
            if (candidates == null)
            {
                return null;
            }

            BuildingChoice best = null;
            foreach (BuildingCandidate candidate in candidates)
            {
                if (candidate == null || !candidate.CanBeImproved)
                {
                    continue;
                }

                int score = ScoreOf(candidate, need, out string reason);
                if (best == null || score > best.Score)
                {
                    best = new BuildingChoice(candidate, score, reason);
                }
            }

            return best;
        }

        private static int ScoreOf(BuildingCandidate candidate, SettlementNeed need, out string reason)
        {
            reason = "continuing to build the settlement out";
            int score = 0;

            // A building that does not exist yet delivers its whole effect at once, while an upgrade
            // only adds a tier - so unbuilt ones come first.
            if (candidate.IsUnbuilt)
            {
                score += 30;
                reason = "not built yet";
            }

            // Lower tiers finish sooner, which keeps development moving instead of sinking everything
            // into one long project.
            score += (candidate.MaxLevel - candidate.CurrentLevel) * 2;

            if (need == null)
            {
                return score;
            }

            if (need.LoyaltyIsAProblem && candidate.Focus == BuildingFocus.Loyalty)
            {
                // Loyalty decides whether the settlement stays yours; nothing else matters as much.
                score += 60;
                reason = "loyalty is low (" + (int)need.Loyalty + ")";
            }

            if (need.StillBeingBuiltUp && candidate.Focus == BuildingFocus.Construction)
            {
                // Faster construction compounds across every later project.
                score += 25;
                reason = "speeds up all further construction";
            }

            if (candidate.Focus == BuildingFocus.Food)
            {
                score += 10;
            }

            return score;
        }
    }
}
