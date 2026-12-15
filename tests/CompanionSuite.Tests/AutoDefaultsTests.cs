using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class AutoDefaultsTests
    {
        [Fact]
        public void IsUntouched_NoProfile()
        {
            Assert.True(AutoDefaults.IsUntouched(null));
        }

        [Fact]
        public void IsUntouched_FreshProfileAllOffNotPinned()
        {
            Assert.True(AutoDefaults.IsUntouched(new CompanionProfile()));
        }

        [Fact]
        public void IsUntouched_SuggestedArchetypeStillCountsAsUntouched()
        {
            var profile = new CompanionProfile();
            profile.ApplySuggestedArchetype(CombatArchetype.Bow);
            Assert.True(AutoDefaults.IsUntouched(profile));
        }

        [Fact]
        public void IsUntouched_FalseWhenArchetypePinned()
        {
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Cavalry);
            Assert.False(AutoDefaults.IsUntouched(profile));
        }

        [Theory]
        [InlineData(AutomationLevel.Suggest)]
        [InlineData(AutomationLevel.Auto)]
        public void IsUntouched_FalseWhenAnyLevelNonOff(AutomationLevel level)
        {
            Assert.False(AutoDefaults.IsUntouched(new CompanionProfile { EquipAutomation = level }));
            Assert.False(AutoDefaults.IsUntouched(new CompanionProfile { DevelopmentAutomation = level }));
            Assert.False(AutoDefaults.IsUntouched(new CompanionProfile { PartyRoleAutomation = level }));
            Assert.False(AutoDefaults.IsUntouched(new CompanionProfile { TaskAutomation = level }));
        }

        [Fact]
        public void IsUntouched_FalseWhenTaskAssigned()
        {
            Assert.False(AutoDefaults.IsUntouched(new CompanionProfile { TaskAssignment = TaskAssignmentKind.Governor }));
        }

        [Fact]
        public void Apply_UntouchedGetsEquipAndRolesAuto_DevelopmentStaysOffWithoutSwitch()
        {
            var profile = new CompanionProfile();

            AutoDefaultsOutcome outcome = AutoDefaults.Apply(profile, AutoDefaultsTrigger.NewCompanion, allowIrreversible: false);

            Assert.Equal(AutoDefaultsOutcome.Applied, outcome);
            Assert.Equal(AutomationLevel.Auto, profile.EquipAutomation);
            Assert.Equal(AutomationLevel.Auto, profile.PartyRoleAutomation);
            Assert.Equal(AutomationLevel.Off, profile.DevelopmentAutomation);
            Assert.Equal(ValueSource.Suggested, profile.ArchetypeSource);
            Assert.True(profile.DefaultsApplied);
        }

        [Fact]
        public void Apply_DevelopmentAutoOnlyWithIrreversibleSwitch()
        {
            var profile = new CompanionProfile();

            AutoDefaults.Apply(profile, AutoDefaultsTrigger.NewCompanion, allowIrreversible: true);

            Assert.Equal(AutomationLevel.Auto, profile.DevelopmentAutomation);
        }

        [Fact]
        public void Apply_CatchUpNeverTurnsDevelopmentOn_EvenWithIrreversibleSwitch()
        {
            var profile = new CompanionProfile();

            AutoDefaultsOutcome outcome = AutoDefaults.Apply(profile, AutoDefaultsTrigger.CatchUp, allowIrreversible: true);

            Assert.Equal(AutoDefaultsOutcome.Applied, outcome);
            Assert.Equal(AutomationLevel.Auto, profile.EquipAutomation);
            Assert.Equal(AutomationLevel.Auto, profile.PartyRoleAutomation);
            Assert.Equal(AutomationLevel.Off, profile.DevelopmentAutomation);
        }

        [Fact]
        public void Apply_TouchedProfileIsKeptButMarked()
        {
            var profile = new CompanionProfile { EquipAutomation = AutomationLevel.Suggest };

            AutoDefaultsOutcome outcome = AutoDefaults.Apply(profile, AutoDefaultsTrigger.NewCompanion, allowIrreversible: true);

            Assert.Equal(AutoDefaultsOutcome.KeptAsIs, outcome);
            Assert.Equal(AutomationLevel.Suggest, profile.EquipAutomation);
            Assert.Equal(AutomationLevel.Off, profile.PartyRoleAutomation);
            Assert.Equal(AutomationLevel.Off, profile.DevelopmentAutomation);
            Assert.True(profile.DefaultsApplied);
        }

        [Fact]
        public void Apply_PinnedArchetypeCountsAsTouched()
        {
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Bow);

            Assert.Equal(AutoDefaultsOutcome.KeptAsIs, AutoDefaults.Apply(profile, AutoDefaultsTrigger.CatchUp, false));
            Assert.Equal(AutomationLevel.Off, profile.EquipAutomation);
        }

        [Fact]
        public void Apply_RunsOnce_PlayerTurningEverythingOffLaterIsRespected()
        {
            var profile = new CompanionProfile();
            AutoDefaults.Apply(profile, AutoDefaultsTrigger.CatchUp, false);

            profile.EquipAutomation = AutomationLevel.Off;
            profile.PartyRoleAutomation = AutomationLevel.Off;

            Assert.Equal(AutoDefaultsOutcome.AlreadyDone, AutoDefaults.Apply(profile, AutoDefaultsTrigger.CatchUp, true));
            Assert.Equal(AutomationLevel.Off, profile.EquipAutomation);
            Assert.Equal(AutomationLevel.Off, profile.PartyRoleAutomation);
            Assert.Equal(AutomationLevel.Off, profile.DevelopmentAutomation);
        }

        [Fact]
        public void Rehydrate_RestoresMarker_OldSavesDefaultToNotApplied()
        {
            var old = CompanionProfile.Rehydrate(
                CombatArchetype.Undefined, ValueSource.Suggested, AutomationLevel.Off,
                AutomationLevel.Off, AutomationLevel.Off, AutomationLevel.Off, TaskAssignmentKind.None);
            Assert.False(old.DefaultsApplied);
            Assert.True(AutoDefaults.IsUntouched(old));

            var marked = CompanionProfile.Rehydrate(
                CombatArchetype.Undefined, ValueSource.Suggested, AutomationLevel.Off,
                AutomationLevel.Off, AutomationLevel.Off, AutomationLevel.Off, TaskAssignmentKind.None, true);
            Assert.True(marked.DefaultsApplied);
        }
    }
}
