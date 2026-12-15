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

        [Fact]
        public void NotApplied_RoundTripsAsNotApplied()
        {
            Assert.False(CompanionProfileData.FromDomain(new CompanionProfile()).ToDomain().DefaultsApplied);
        }
    }
}
