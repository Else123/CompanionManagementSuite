using CompanionSuite.Core;
using CompanionSuite.Persistence;
using Xunit;

namespace CompanionSuite.Tests
{
    public class CompanionProfileDataTests
    {
        [Fact]
        public void DefaultsApplied_SurvivesTheRoundTrip()
        {
            var profile = new CompanionProfile { DefaultsApplied = true, EquipAutomation = AutomationLevel.Auto };

            CompanionProfile back = CompanionProfileData.FromDomain(profile).ToDomain();

            Assert.True(back.DefaultsApplied);
            Assert.Equal(AutomationLevel.Auto, back.EquipAutomation);
        }

        [Fact]
        public void DataFromAnOlderSave_ReadsAsNotApplied()
        {
            // A save written before the field existed leaves it at 0.
            var data = new CompanionProfileData();

            Assert.Equal(0, data.DefaultsApplied);
            Assert.False(data.ToDomain().DefaultsApplied);
        }

        [Theory]
        [InlineData(0, CombatArchetype.Undefined)]
        [InlineData(1, CombatArchetype.Infantry)]
        [InlineData(6, CombatArchetype.Skirmisher)]
        [InlineData(7, CombatArchetype.MountedSkirmisher)]
        [InlineData(8, CombatArchetype.Undefined)]
        [InlineData(99, CombatArchetype.Undefined)]
        [InlineData(-1, CombatArchetype.Undefined)]
        public void StoredArchetypeInt_UnknownValuesReadAsUndefined(int stored, CombatArchetype expected)
        {
            var data = new CompanionProfileData { Archetype = stored };

            Assert.Equal(expected, data.ToDomain().Archetype);
        }

        [Theory]
        [InlineData(8)]
        [InlineData(99)]
        [InlineData(-1)]
        public void UnknownArchetypeInt_WithManualOverride_BecomesUndefinedAndAutomatic(int stored)
        {
            var data = new CompanionProfileData { Archetype = stored, ArchetypeSource = (int)ValueSource.ManualOverride };

            CompanionProfile profile = data.ToDomain();

            Assert.Equal(CombatArchetype.Undefined, profile.Archetype);
            Assert.Equal(ValueSource.Suggested, profile.ArchetypeSource);
        }

        [Theory]
        [InlineData(1, ValueSource.ManualOverride)]
        [InlineData(7, ValueSource.ManualOverride)]
        [InlineData(7, ValueSource.Suggested)]
        [InlineData(0, ValueSource.ManualOverride)]
        public void DefinedArchetypeInt_KeepsItsSource(int stored, ValueSource source)
        {
            var data = new CompanionProfileData { Archetype = stored, ArchetypeSource = (int)source };

            CompanionProfile profile = data.ToDomain();

            Assert.Equal((CombatArchetype)stored, profile.Archetype);
            Assert.Equal(source, profile.ArchetypeSource);
        }

        [Fact]
        public void NotApplied_RoundTripsAsNotApplied()
        {
            Assert.False(CompanionProfileData.FromDomain(new CompanionProfile()).ToDomain().DefaultsApplied);
        }
    }
}
