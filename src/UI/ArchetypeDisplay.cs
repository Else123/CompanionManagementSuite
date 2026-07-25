using CompanionSuite.Core;

namespace CompanionSuite.UI
{
    /// <summary>Human-readable labels for combat archetypes shown in the roster UI.</summary>
    public static class ArchetypeDisplay
    {
        public static string Label(CombatArchetype archetype)
        {
            switch (archetype)
            {
                case CombatArchetype.Infantry: return "Infantry";
                case CombatArchetype.Bow: return "Archer (Foot)";
                case CombatArchetype.Crossbow: return "Crossbow";
                case CombatArchetype.Cavalry: return "Cavalry";
                case CombatArchetype.HorseArcher: return "Horse Archer";
                case CombatArchetype.Skirmisher: return "Skirmisher";
                default: return "Undefined";
            }
        }
    }
}
