using System.Collections.Generic;
using CompanionSuite.PartyRoles;

namespace CompanionSuite.Assignments
{
    /// <summary>
    /// Scores a hero against a weighted set of skills. Governing and leading a party are different
    /// jobs but the same arithmetic - keeping one implementation means a fix or a tweak cannot apply
    /// to one and silently miss the other.
    /// </summary>
    public static class SkillWeighting
    {
        /// <summary>
        /// Weighted sum over the given skills, plus the hero's strongest skill among them as the
        /// justification shown in the UI.
        /// </summary>
        /// <param name="adjust">
        /// Optional per-skill weight adjustment, used where the situation shifts what matters - a
        /// settlement losing loyalty values a different governor than a half-built one. May be null.
        /// </param>
        public static HeroScore Score(
            RoleCandidate candidate,
            IReadOnlyList<KeyValuePair<string, int>> weights,
            string noSkillReason,
            System.Func<string, int, int> adjust = null)
        {
            int total = 0;
            string best = null;
            int bestValue = 0;

            foreach (KeyValuePair<string, int> weight in weights)
            {
                int value = candidate.Stats.GetSkill(weight.Key);
                int effectiveWeight = adjust != null ? adjust(weight.Key, weight.Value) : weight.Value;
                total += value * effectiveWeight;

                if (value > bestValue)
                {
                    bestValue = value;
                    best = weight.Key;
                }
            }

            string reason = best != null ? best + " " + bestValue : noSkillReason;
            return new HeroScore(candidate.HeroId, total, reason);
        }
    }
}
