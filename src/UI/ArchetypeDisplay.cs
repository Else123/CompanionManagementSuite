using CompanionSuite.Core;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Human-readable, localized labels for combat archetypes shown in the roster UI. Shares its keys with the
    /// Muster setup row so both windows always say the same thing.
    /// </summary>
    public static class ArchetypeDisplay
    {
        public static string Label(CombatArchetype archetype)
        {
            switch (archetype)
            {
                case CombatArchetype.Infantry: return new TextObject("{=CMS_Setup_ArchInfantry}Infantry").ToString();
                case CombatArchetype.Bow: return new TextObject("{=CMS_Setup_ArchBow}Archer (Foot)").ToString();
                case CombatArchetype.Crossbow: return new TextObject("{=CMS_Setup_ArchCrossbow}Crossbow").ToString();
                case CombatArchetype.Cavalry: return new TextObject("{=CMS_Setup_ArchCavalry}Cavalry").ToString();
                case CombatArchetype.HorseArcher: return new TextObject("{=CMS_Setup_ArchHorseArcher}Horse Archer").ToString();
                case CombatArchetype.Skirmisher: return new TextObject("{=CMS_Setup_ArchSkirmisher}Skirmisher").ToString();
                case CombatArchetype.MountedSkirmisher: return new TextObject("{=CMS_Setup_ArchMountedSkirmisher}Mounted Skirmisher").ToString();
                default: return new TextObject("{=CMS_Setup_ArchUndefined}No role").ToString();
            }
        }
    }
}
