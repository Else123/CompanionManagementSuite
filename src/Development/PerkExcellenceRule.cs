using System.Collections.Generic;

namespace CompanionSuite.Development
{
    /// <summary>
    /// Grants the perk a hero gave up at a milestone, once their skill has clearly outgrown that
    /// milestone. Vanilla forces an either/or choice; handing out both immediately removes the point
    /// of choosing, so the alternative arrives only after a fixed skill offset - a reward for
    /// mastery rather than a free double-dip.
    /// </summary>
    public sealed class PerkExcellenceRule
    {
        public const int DefaultSkillOffset = 50;

        /// <summary>
        /// Which alternatives are due. Never returns a perk the hero already has, and never returns
        /// an excluded one - some perks change how the campaign plays rather than just making a hero
        /// stronger, so they are not a neutral bonus to hand out retroactively.
        /// </summary>
        /// <param name="pairs">Owned perks paired with the alternative that was given up.</param>
        /// <param name="skillOffset">How far past the milestone the skill must be.</param>
        /// <param name="excludedPerkIds">Perk ids that must never be granted this way; may be null.</param>
        public IReadOnlyList<PerkGrant> SelectGrants(
            IReadOnlyList<PerkPair> pairs,
            int skillOffset,
            ISet<string> excludedPerkIds)
        {
            var grants = new List<PerkGrant>();
            if (pairs == null)
            {
                return grants;
            }

            int offset = skillOffset < 0 ? 0 : skillOffset;
            var granted = new HashSet<string>();

            foreach (PerkPair pair in pairs)
            {
                if (pair == null || string.IsNullOrEmpty(pair.AlternativePerkId) || pair.HeroHasAlternative)
                {
                    continue;
                }

                if (excludedPerkIds != null && excludedPerkIds.Contains(pair.AlternativePerkId))
                {
                    continue;
                }

                int threshold = pair.RequiredSkillValue + offset;
                if (pair.HeroSkillValue < threshold)
                {
                    continue;
                }

                // Two owned perks can point at the same alternative; granting it once is enough.
                if (!granted.Add(pair.AlternativePerkId))
                {
                    continue;
                }

                string reason = pair.SkillId + " " + pair.HeroSkillValue
                    + " >= milestone " + pair.RequiredSkillValue + " + " + offset;
                grants.Add(new PerkGrant(pair.AlternativePerkId, pair.AlternativePerkName, reason));
            }

            return grants;
        }
    }
}
