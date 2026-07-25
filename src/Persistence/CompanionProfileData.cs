using CompanionSuite.Core;
using TaleWorlds.SaveSystem;

namespace CompanionSuite.Persistence
{
    /// <summary>
    /// Flat, save-friendly representation of a <see cref="CompanionProfile"/>. Only primitives are
    /// persisted (enums stored as int) to keep the save surface small and version-tolerant. Mapping
    /// to/from the rich domain object lives here so the Core assembly stays game-free.
    /// </summary>
    public sealed class CompanionProfileData
    {
        public const int CurrentVersion = 1;

        [SaveableField(1)] public int Version;
        [SaveableField(2)] public int Archetype;
        [SaveableField(3)] public int ArchetypeSource;
        [SaveableField(4)] public int EquipAutomation;
        [SaveableField(5)] public int DevelopmentAutomation;
        [SaveableField(6)] public int PartyRoleAutomation;
        [SaveableField(7)] public int TaskAutomation;
        [SaveableField(8)] public int TaskAssignment;

        public CompanionProfileData()
        {
            Version = CurrentVersion;
        }

        public static CompanionProfileData FromDomain(CompanionProfile profile)
        {
            return new CompanionProfileData
            {
                Version = CurrentVersion,
                Archetype = (int)profile.Archetype,
                ArchetypeSource = (int)profile.ArchetypeSource,
                EquipAutomation = (int)profile.EquipAutomation,
                DevelopmentAutomation = (int)profile.DevelopmentAutomation,
                PartyRoleAutomation = (int)profile.PartyRoleAutomation,
                TaskAutomation = (int)profile.TaskAutomation,
                TaskAssignment = (int)profile.TaskAssignment,
            };
        }

        public CompanionProfile ToDomain()
        {
            return CompanionProfile.Rehydrate(
                (CombatArchetype)Archetype,
                (ValueSource)ArchetypeSource,
                (AutomationLevel)EquipAutomation,
                (AutomationLevel)DevelopmentAutomation,
                (AutomationLevel)PartyRoleAutomation,
                (AutomationLevel)TaskAutomation,
                (TaskAssignmentKind)TaskAssignment);
        }
    }
}
