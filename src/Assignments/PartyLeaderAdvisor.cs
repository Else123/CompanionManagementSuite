using System.Collections.Generic;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;

namespace CompanionSuite.Assignments
{
    /// <summary>
    /// Suggests who could lead a clan party of their own when a party slot is free. Leading is about
    /// keeping troops together and fighting well with them, so the score leans on Leadership and
    /// Tactics, with Steward for the logistics of feeding a party.
    ///
    /// This only ever proposes: creating a party costs gold and adds permanent wages, so the decision
    /// stays with the player.
    /// </summary>
    public sealed class PartyLeaderAdvisor
    {
        private static readonly KeyValuePair<string, int>[] Weights =
        {
            new KeyValuePair<string, int>(Skills.Leadership, 3),
            new KeyValuePair<string, int>(Skills.Tactics, 2),
            new KeyValuePair<string, int>(Skills.Steward, 1),
        };

        /// <summary>
        /// Best candidates for the free slots, strongest first. Heroes with no leadership ability at
        /// all are never proposed - a party led by someone who cannot hold it together is a drain on
        /// wages rather than an asset.
        /// </summary>
        /// <param name="freeSlots">How many more parties the clan may field.</param>
        /// <param name="unavailableHeroIds">
        /// Heroes that must not be proposed - governors and party-role holders are already doing
        /// something the clan depends on. May be null.
        /// </param>
        public IReadOnlyList<GovernorScore> Suggest(
            IReadOnlyList<RoleCandidate> candidates,
            int freeSlots,
            ISet<string> unavailableHeroIds = null)
        {
            var result = new List<GovernorScore>();
            if (candidates == null || freeSlots <= 0)
            {
                return result;
            }

            var ranked = new List<GovernorScore>();
            foreach (RoleCandidate candidate in candidates)
            {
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

            for (int i = 0; i < ranked.Count && i < freeSlots; i++)
            {
                result.Add(ranked[i]);
            }

            return result;
        }

        /// <summary>Weighted leadership score for one hero, plus the skill that drove it.</summary>
        public GovernorScore Score(RoleCandidate candidate)
        {
            int total = 0;
            string best = null;
            int bestValue = 0;

            foreach (KeyValuePair<string, int> weight in Weights)
            {
                int value = candidate.Stats.GetSkill(weight.Key);
                total += value * weight.Value;
                if (value > bestValue)
                {
                    bestValue = value;
                    best = weight.Key;
                }
            }

            string reason = best != null ? best + " " + bestValue : "no leadership ability";
            return new GovernorScore(candidate.HeroId, total, reason);
        }
    }
}
