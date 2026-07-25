using CompanionSuite.Core;

namespace CompanionSuite.Suitability
{
    /// <summary>
    /// Derives a suggested <see cref="CombatArchetype"/> from a hero's weapon and riding skills.
    /// Deterministic and game-free so it is fully unit-testable; the game-side adapter only has to
    /// feed skill values through <see cref="IHeroStats"/>.
    /// </summary>
    public sealed class CombatArchetypeAdvisor
    {
        // Weapon skills in tie-break priority order: on an exact tie the earliest one wins,
        // keeping the suggestion deterministic.
        private static readonly string[] WeaponSkills =
        {
            Skills.OneHanded,
            Skills.TwoHanded,
            Skills.Polearm,
            Skills.Bow,
            Skills.Crossbow,
            Skills.Throwing,
        };

        /// <summary>
        /// Minimum Riding skill before a hero counts as mounted. Without a floor, a raw recruit with
        /// Riding 15 and Athletics 0 would be classed as cavalry purely because 15 beats 0 - the
        /// comparison is meaningless when both values are near zero.
        /// </summary>
        private const int MinimumRidingForMounted = 50;

        public ArchetypeSuggestion Suggest(IHeroStats stats)
        {
            string dominant = null;
            int dominantValue = 0;
            foreach (string skill in WeaponSkills)
            {
                int value = stats.GetSkill(skill);
                if (value > dominantValue)
                {
                    dominantValue = value;
                    dominant = skill;
                }
            }

            if (dominant == null)
            {
                return new ArchetypeSuggestion(CombatArchetype.Undefined, "no weapon skills");
            }

            int riding = stats.GetSkill(Skills.Riding);
            int athletics = stats.GetSkill(Skills.Athletics);
            bool mounted = riding >= MinimumRidingForMounted && riding > athletics;

            switch (dominant)
            {
                case Skills.Bow:
                    return mounted
                        ? Suggestion(CombatArchetype.HorseArcher, dominant, dominantValue, riding, athletics)
                        : Suggestion(CombatArchetype.Bow, dominant, dominantValue);
                case Skills.Crossbow:
                    return Suggestion(CombatArchetype.Crossbow, dominant, dominantValue);
                case Skills.Throwing:
                    return Suggestion(CombatArchetype.Skirmisher, dominant, dominantValue);
                default: // OneHanded / TwoHanded / Polearm
                    return mounted
                        ? Suggestion(CombatArchetype.Cavalry, dominant, dominantValue, riding, athletics)
                        : Suggestion(CombatArchetype.Infantry, dominant, dominantValue);
            }
        }

        private static ArchetypeSuggestion Suggestion(CombatArchetype archetype, string skill, int value)
        {
            return new ArchetypeSuggestion(archetype, skill + " " + value);
        }

        private static ArchetypeSuggestion Suggestion(
            CombatArchetype archetype, string skill, int value, int riding, int athletics)
        {
            string reason = skill + " " + value + ", mounted (Riding " + riding + " > Athletics " + athletics + ")";
            return new ArchetypeSuggestion(archetype, reason);
        }
    }
}
