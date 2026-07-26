using System.Collections.Generic;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;

namespace CompanionSuite.Assignments
{
    /// <summary>
    /// Picks a governor for each settlement. A governor's value comes from running the place, not
    /// from fighting, so the score blends the administrative skills: Steward carries prosperity,
    /// Engineering the building work, Leadership and Charm the loyalty and security side.
    ///
    /// Assignment is greedy over the strongest (settlement, hero) fits, and a hero can govern only
    /// one settlement - the game allows no more, and spreading a good administrator thin helps nobody.
    /// </summary>
    public sealed class GovernorAdvisor
    {
        private static readonly KeyValuePair<string, int>[] Weights =
        {
            new KeyValuePair<string, int>(Skills.Steward, 3),
            new KeyValuePair<string, int>(Skills.Engineering, 2),
            new KeyValuePair<string, int>(Skills.Leadership, 2),
            new KeyValuePair<string, int>(Skills.Charm, 1),
        };

        /// <summary>Weighted governing score for one hero, and the skills that drove it.</summary>
        public GovernorScore Score(RoleCandidate candidate)
        {
            return Score(candidate, null);
        }

        /// <summary>
        /// Governing score weighted for what this settlement actually needs. A town losing loyalty
        /// wants someone who can hold it, a half-built one wants an engineer; the generic weighting
        /// only applies once neither is pressing.
        /// </summary>
        public GovernorScore Score(RoleCandidate candidate, SettlementNeed need)
        {
            int total = 0;
            string best = null;
            int bestValue = 0;

            foreach (KeyValuePair<string, int> weight in Weights)
            {
                int value = candidate.Stats.GetSkill(weight.Key);
                total += value * WeightFor(weight.Key, weight.Value, need);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = weight.Key;
                }
            }

            string reason = best != null ? best + " " + bestValue : "no administrative skills";
            return new GovernorScore(candidate.HeroId, total, reason);
        }

        /// <summary>
        /// Bends the generic weighting toward the settlement's pressing need. The base weights stay
        /// meaningful - this shifts emphasis rather than replacing the ranking.
        /// </summary>
        private static int WeightFor(string skill, int baseWeight, SettlementNeed need)
        {
            if (need == null)
            {
                return baseWeight;
            }

            if (need.LoyaltyIsAProblem && (skill == Skills.Charm || skill == Skills.Leadership))
            {
                // Loyalty decides whether the town stays yours at all, so it outranks optimisation.
                return baseWeight + 3;
            }

            if (need.StillBeingBuiltUp && skill == Skills.Engineering)
            {
                return baseWeight + 3;
            }

            return baseWeight;
        }

        /// <summary>
        /// Best available governor per settlement. Settlements are filled in the given order, each by
        /// the highest-scoring hero not already governing somewhere. Heroes with no administrative
        /// skill at all are never proposed - an empty seat beats a governor who contributes nothing.
        /// </summary>
        /// <summary>
        /// Loyalty bonus for a governor whose culture matches the settlement. Vanilla swings loyalty by
        /// a full point per day in each direction (+1 matching, -1 mismatched), which compounds daily
        /// and outweighs what a somewhat better administrator contributes - so the weight here is high
        /// enough to beat a moderate skill gap, but not so high that a hopeless candidate wins.
        /// </summary>
        private const int CultureMatchBonus = 250;

        /// <param name="incumbents">
        /// Current governor per settlement, if any. A sitting governor is kept unless a candidate is
        /// clearly better: replacing them sends two heroes travelling across the map, so a marginal
        /// score difference is not worth the upheaval. May be null.
        /// </param>
        /// <param name="settlementCultures">Culture id per settlement; enables the culture match bonus.</param>
        /// <param name="heroCultures">Culture id per hero.</param>
        /// <param name="unavailableHeroIds">
        /// Heroes that must not be proposed - notably those holding a party support role. Governing and
        /// quartermastering draw on the same administrative skills, so without this the best
        /// quartermaster is the first hero sent away and the party loses the function it just gained.
        /// </param>
        public IReadOnlyList<GovernorAssignment> Assign(
            IReadOnlyList<string> settlementIds,
            IReadOnlyList<RoleCandidate> candidates,
            IReadOnlyDictionary<string, string> incumbents = null,
            IReadOnlyDictionary<string, string> settlementCultures = null,
            IReadOnlyDictionary<string, string> heroCultures = null,
            ISet<string> unavailableHeroIds = null)
        {
            var result = new List<GovernorAssignment>();
            if (settlementIds == null || candidates == null)
            {
                return result;
            }

            var ranked = new List<GovernorScore>();
            foreach (RoleCandidate candidate in candidates)
            {
                // A hero holding a party support role stays where they are.
                if (unavailableHeroIds != null && unavailableHeroIds.Contains(candidate.HeroId))
                {
                    continue;
                }

                GovernorScore score = Score(candidate);
                if (score.Value > 0)
                {
                    ranked.Add(score);
                }
            }

            ranked.Sort((a, b) =>
            {
                int byValue = b.Value.CompareTo(a.Value);
                return byValue != 0 ? byValue : string.CompareOrdinal(a.HeroId, b.HeroId);
            });

            // An incumbent has to be beaten by this much before it is worth moving two heroes.
            const int ReplacementMargin = 50;

            var taken = new HashSet<string>();
            if (incumbents != null)
            {
                // A sitting governor stays put and is not offered to another settlement.
                foreach (string settlementId in settlementIds)
                {
                    if (incumbents.TryGetValue(settlementId, out string holderId))
                    {
                        taken.Add(holderId);
                    }
                }
            }

            foreach (string settlementId in settlementIds)
            {
                string incumbentId = null;
                if (incumbents != null)
                {
                    incumbents.TryGetValue(settlementId, out incumbentId);
                }

                // Score per settlement, not once globally: the culture bonus depends on where the
                // hero would be posted.
                string settlementCulture = CultureOf(settlementCultures, settlementId);
                int incumbentScore = ScoreFor(ranked, incumbentId, settlementCulture, heroCultures);
                GovernorScore challenger = BestAvailableFor(ranked, taken, settlementCulture, heroCultures,
                    out int challengerScore, out string cultureNote);

                if (challenger == null)
                {
                    continue;
                }

                if (incumbentId != null && challengerScore <= incumbentScore + ReplacementMargin)
                {
                    // Keep the incumbent; nothing to propose for this settlement.
                    continue;
                }

                taken.Add(challenger.HeroId);
                if (incumbentId != null)
                {
                    taken.Remove(incumbentId);
                }

                result.Add(new GovernorAssignment(settlementId, challenger.HeroId, challengerScore,
                    challenger.Reason + cultureNote));
            }

            return result;
        }

        private static string CultureOf(IReadOnlyDictionary<string, string> cultures, string id)
        {
            if (cultures == null || id == null)
            {
                return null;
            }

            return cultures.TryGetValue(id, out string culture) ? culture : null;
        }

        /// <summary>Administrative score plus the culture bonus for that particular settlement.</summary>
        private static int ScoreFor(
            List<GovernorScore> ranked,
            string heroId,
            string settlementCulture,
            IReadOnlyDictionary<string, string> heroCultures)
        {
            if (heroId == null)
            {
                return 0;
            }

            foreach (GovernorScore score in ranked)
            {
                if (score.HeroId == heroId)
                {
                    return score.Value + (Matches(score.HeroId, settlementCulture, heroCultures) ? CultureMatchBonus : 0);
                }
            }

            return 0;
        }

        private static bool Matches(
            string heroId,
            string settlementCulture,
            IReadOnlyDictionary<string, string> heroCultures)
        {
            string heroCulture = CultureOf(heroCultures, heroId);
            return settlementCulture != null && heroCulture != null && settlementCulture == heroCulture;
        }

        /// <summary>
        /// Best candidate for this settlement once the culture bonus is applied. The administrative
        /// ranking alone is not enough: a slightly weaker local beats a stronger foreigner.
        /// </summary>
        private static GovernorScore BestAvailableFor(
            List<GovernorScore> ranked,
            HashSet<string> taken,
            string settlementCulture,
            IReadOnlyDictionary<string, string> heroCultures,
            out int bestScore,
            out string cultureNote)
        {
            GovernorScore best = null;
            bestScore = 0;
            cultureNote = string.Empty;

            foreach (GovernorScore score in ranked)
            {
                if (taken.Contains(score.HeroId))
                {
                    continue;
                }

                bool matches = Matches(score.HeroId, settlementCulture, heroCultures);
                int total = score.Value + (matches ? CultureMatchBonus : 0);
                if (best == null || total > bestScore)
                {
                    best = score;
                    bestScore = total;
                    cultureNote = matches ? ", same culture" : string.Empty;
                }
            }

            return best;
        }
    }
}
