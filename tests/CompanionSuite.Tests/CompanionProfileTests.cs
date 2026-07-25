using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class CompanionProfileTests
    {
        [Fact]
        public void NewProfile_IsUndefinedAndSuggested()
        {
            var profile = new CompanionProfile();
            Assert.Equal(CombatArchetype.Undefined, profile.Archetype);
            Assert.Equal(ValueSource.Suggested, profile.ArchetypeSource);
        }

        [Fact]
        public void ApplySuggested_SetsArchetypeAndKeepsItSuggested()
        {
            var profile = new CompanionProfile();
            profile.ApplySuggestedArchetype(CombatArchetype.Bow);
            Assert.Equal(CombatArchetype.Bow, profile.Archetype);
            Assert.Equal(ValueSource.Suggested, profile.ArchetypeSource);
        }

        [Fact]
        public void SetManual_PinsArchetypeAsOverride()
        {
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Cavalry);
            Assert.Equal(CombatArchetype.Cavalry, profile.Archetype);
            Assert.Equal(ValueSource.ManualOverride, profile.ArchetypeSource);
        }

        [Fact]
        public void ApplySuggested_DoesNotOverwriteManualOverride()
        {
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Cavalry);
            profile.ApplySuggestedArchetype(CombatArchetype.Bow);
            Assert.Equal(CombatArchetype.Cavalry, profile.Archetype);
            Assert.Equal(ValueSource.ManualOverride, profile.ArchetypeSource);
        }

        [Fact]
        public void Rehydrate_RestoresEveryFieldIncludingPinnedSource()
        {
            var profile = CompanionProfile.Rehydrate(
                CombatArchetype.HorseArcher,
                ValueSource.ManualOverride,
                AutomationLevel.Auto,
                AutomationLevel.Suggest,
                AutomationLevel.Off,
                AutomationLevel.Suggest,
                TaskAssignmentKind.Governor);

            Assert.Equal(CombatArchetype.HorseArcher, profile.Archetype);
            Assert.Equal(ValueSource.ManualOverride, profile.ArchetypeSource);
            Assert.Equal(AutomationLevel.Auto, profile.EquipAutomation);
            Assert.Equal(AutomationLevel.Suggest, profile.DevelopmentAutomation);
            Assert.Equal(AutomationLevel.Off, profile.PartyRoleAutomation);
            Assert.Equal(AutomationLevel.Suggest, profile.TaskAutomation);
            Assert.Equal(TaskAssignmentKind.Governor, profile.TaskAssignment);

            // A rehydrated manual override must still resist suggestions.
            profile.ApplySuggestedArchetype(CombatArchetype.Infantry);
            Assert.Equal(CombatArchetype.HorseArcher, profile.Archetype);
        }

        [Fact]
        public void ResetToAuto_LetsSuggestionsDriveAgain()
        {
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Cavalry);
            profile.ResetArchetypeToAuto();
            profile.ApplySuggestedArchetype(CombatArchetype.Bow);
            Assert.Equal(CombatArchetype.Bow, profile.Archetype);
            Assert.Equal(ValueSource.Suggested, profile.ArchetypeSource);
        }
    }
}
