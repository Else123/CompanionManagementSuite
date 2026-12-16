using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Suitability;

namespace CompanionSuite.Development
{
    /// <summary>
    /// The skills each combat archetype should invest in, in priority order. Focus points go to the
    /// first skill that still has room, so a hero specialises rather than spreading thin.
    /// </summary>
    public static class ArchetypeSkills
    {
        public static IReadOnlyList<string> For(CombatArchetype archetype)
        {
            switch (archetype)
            {
                case CombatArchetype.Infantry:
                    return new[] { Skills.OneHanded, Skills.Athletics, Skills.TwoHanded };
                case CombatArchetype.Bow:
                    return new[] { Skills.Bow, Skills.Athletics, Skills.OneHanded };
                case CombatArchetype.Crossbow:
                    return new[] { Skills.Crossbow, Skills.Athletics, Skills.OneHanded };
                case CombatArchetype.Cavalry:
                    return new[] { Skills.Riding, Skills.Polearm, Skills.OneHanded };
                case CombatArchetype.HorseArcher:
                    return new[] { Skills.Riding, Skills.Bow, Skills.OneHanded };
                case CombatArchetype.Skirmisher:
                    return new[] { Skills.Throwing, Skills.Athletics, Skills.OneHanded };
                case CombatArchetype.MountedSkirmisher:
                    return new[] { Skills.Throwing, Skills.Riding, Skills.OneHanded };
                default:
                    return new string[0];
            }
        }
    }
}
