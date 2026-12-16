namespace CompanionSuite.Core
{
    /// <summary>
    /// Combat role of a hero. Drives equipment selection and (later) skill/perk development.
    /// This is a mod-owned concept - vanilla has no equivalent persistent hero class.
    /// </summary>
    public enum CombatArchetype
    {
        /// <summary>No archetype assigned or derivable yet.</summary>
        Undefined = 0,

        /// <summary>Melee foot fighter.</summary>
        Infantry = 1,

        /// <summary>Foot archer.</summary>
        Bow = 2,

        /// <summary>Foot crossbowman.</summary>
        Crossbow = 3,

        /// <summary>Mounted melee fighter.</summary>
        Cavalry = 4,

        /// <summary>Mounted archer.</summary>
        HorseArcher = 5,

        /// <summary>Foot skirmisher: infantry kit (main weapon, shield) plus one or two thrown stacks.</summary>
        Skirmisher = 6,

        /// <summary>Mounted skirmisher: horse, one or two thrown stacks, one-handed weapon, shield if a slot is left.</summary>
        MountedSkirmisher = 7,
    }
}
