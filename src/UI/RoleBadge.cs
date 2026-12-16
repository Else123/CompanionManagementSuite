using CompanionSuite.Core;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Short tags used for the inline badge in vanilla screens. Kept terse because they sit in front
    /// of a hero's name in a narrow row, and plain ASCII because the Gauntlet fonts cannot be relied
    /// on to carry symbol glyphs.
    /// </summary>
    public static class RoleBadge
    {
        public static string Tag(CombatArchetype archetype)
        {
            switch (archetype)
            {
                case CombatArchetype.Infantry: return "Inf";
                case CombatArchetype.Bow: return "Bow";
                case CombatArchetype.Crossbow: return "Xbow";
                case CombatArchetype.Cavalry: return "Cav";
                case CombatArchetype.HorseArcher: return "HA";
                case CombatArchetype.Skirmisher: return "Skir";
                case CombatArchetype.MountedSkirmisher: return "MSkir";
                default: return null;
            }
        }

        /// <summary>
        /// The hero's display name with its role prefixed, e.g. "[Bow] Lyn". Always built from the
        /// hero's own name rather than the current display value, so repeated UI refreshes cannot
        /// stack the prefix.
        /// </summary>
        public static string Decorate(string heroName, CombatArchetype archetype)
        {
            string tag = Tag(archetype);
            return tag == null ? heroName : "[" + tag + "] " + heroName;
        }
    }
}
