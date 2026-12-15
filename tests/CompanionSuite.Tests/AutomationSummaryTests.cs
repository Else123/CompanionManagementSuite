using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class AutomationSummaryTests
    {
        [Fact]
        public void AllAuto_IsAuto()
        {
            Assert.Equal(AutomationSummaryKind.Auto, AutomationSummary.Of(AutomationLevel.Auto, AutomationLevel.Auto, AutomationLevel.Auto));
        }

        [Fact]
        public void AllOff_IsManual()
        {
            Assert.Equal(AutomationSummaryKind.Manual, AutomationSummary.Of(AutomationLevel.Off, AutomationLevel.Off, AutomationLevel.Off));
        }

        [Theory]
        [InlineData(AutomationLevel.Auto, AutomationLevel.Off, AutomationLevel.Off)]
        [InlineData(AutomationLevel.Auto, AutomationLevel.Auto, AutomationLevel.Off)]
        [InlineData(AutomationLevel.Suggest, AutomationLevel.Suggest, AutomationLevel.Suggest)]
        [InlineData(AutomationLevel.Off, AutomationLevel.Suggest, AutomationLevel.Off)]
        public void AnythingElse_IsMixed(AutomationLevel equip, AutomationLevel development, AutomationLevel partyRole)
        {
            Assert.Equal(AutomationSummaryKind.Mixed, AutomationSummary.Of(equip, development, partyRole));
        }
    }
}
