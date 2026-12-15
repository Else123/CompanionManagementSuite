using CompanionSuite.Core;

namespace CompanionSuite.Suitability
{
    /// <summary>
    /// Role for a hero the advisor cannot classify (no weapon skill at all), so the equip pass still
    /// dresses them instead of skipping them. Never stored in the profile: it only decides what to
    /// wear until the hero has a real weapon skill or the player pins an archetype.
    /// </summary>
    public static class ArchetypeFallback
    {
        /// <summary>
        /// Keeps a real suggestion as it is. For <see cref="CombatArchetype.Undefined"/> there is no
        /// best weapon skill to follow, so it falls back to mounted melee for a clear rider
        /// (same Riding rule as the advisor) and foot infantry otherwise - the broadest gear pool.
        /// </summary>
        public static ArchetypeSuggestion Resolve(ArchetypeSuggestion suggestion, IHeroStats stats)
        {
            if (suggestion.Archetype != CombatArchetype.Undefined)
            {
                return suggestion;
            }

            int riding = stats.GetSkill(Skills.Riding);
            int athletics = stats.GetSkill(Skills.Athletics);
            if (riding >= CombatArchetypeAdvisor.MinimumRidingForMounted && riding > athletics)
            {
                return new ArchetypeSuggestion(CombatArchetype.Cavalry,
                    "no weapon skills, fallback Cavalry (Riding " + riding + " > Athletics " + athletics + ")");
            }

            return new ArchetypeSuggestion(CombatArchetype.Infantry, "no weapon skills, fallback Infantry");
        }
    }
}
