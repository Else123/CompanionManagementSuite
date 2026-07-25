using System.Collections.Generic;
using CompanionSuite.Core;

namespace CompanionSuite.Development
{
    /// <summary>
    /// Decides *where* a hero's unspent development points should go. Deliberately only decides the
    /// policy - the game layer still asks vanilla whether a point may actually be spent, so the two
    /// can never disagree about the rules.
    /// </summary>
    public sealed class DevelopmentAdvisor
    {
        /// <summary>
        /// The next skill to put a focus point into: the archetype's highest-priority skill that has
        /// not reached the cap yet. Returns null when everything relevant is already maxed.
        /// </summary>
        /// <param name="currentFocus">Focus already invested per skill id.</param>
        /// <param name="focusCap">Vanilla's per-skill focus limit.</param>
        public string NextFocusSkill(
            CombatArchetype archetype,
            IReadOnlyDictionary<string, int> currentFocus,
            int focusCap)
        {
            foreach (string skill in ArchetypeSkills.For(archetype))
            {
                int invested = 0;
                if (currentFocus != null)
                {
                    currentFocus.TryGetValue(skill, out invested);
                }

                if (invested < focusCap)
                {
                    return skill;
                }
            }

            return null;
        }

        /// <summary>
        /// The skill whose attribute should be raised next. Attribute points are scarce, so they
        /// follow the archetype's primary skill rather than being spread around.
        /// </summary>
        public string PrimarySkill(CombatArchetype archetype)
        {
            IReadOnlyList<string> skills = ArchetypeSkills.For(archetype);
            return skills.Count > 0 ? skills[0] : null;
        }
    }
}
