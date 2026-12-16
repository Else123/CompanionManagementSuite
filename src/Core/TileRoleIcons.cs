namespace CompanionSuite.Core
{
    /// <summary>Which vanilla formation icon a combat role shows in the corner of a roster tile.</summary>
    public enum CombatIcon
    {
        None = 0,
        Infantry = 1,
        Bow = 2,
        Cavalry = 3,
        HorseArcher = 4,
    }

    /// <summary>
    /// Role to corner-icon mapping for the roster tiles. Vanilla has four formation icons (infantry, bow, cavalry,
    /// horse archer): the crossbow shares the bow icon and the on-foot skirmisher the infantry icon and the
    /// mounted skirmisher the cavalry icon; the tile hint names the exact role. Engine-free.
    /// </summary>
    public static class TileRoleIcons
    {
        public static CombatIcon CombatIconOf(CombatArchetype archetype)
        {
            switch (archetype)
            {
                case CombatArchetype.Infantry:
                case CombatArchetype.Skirmisher:
                    return CombatIcon.Infantry;
                case CombatArchetype.Bow:
                case CombatArchetype.Crossbow:
                    return CombatIcon.Bow;
                case CombatArchetype.Cavalry:
                    return CombatIcon.Cavalry;
                case CombatArchetype.HorseArcher:
                    return CombatIcon.HorseArcher;
                case CombatArchetype.MountedSkirmisher:
                    return CombatIcon.Cavalry;
                default:
                    return CombatIcon.None;
            }
        }
    }
}
