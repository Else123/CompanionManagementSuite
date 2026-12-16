using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class SessionStartCountsTests
    {
        private static CompanionProfile Profile(AutomationLevel equip, AutomationLevel roles)
        {
            return new CompanionProfile { EquipAutomation = equip, PartyRoleAutomation = roles };
        }

        [Fact]
        public void NoCompanions_NoLine()
        {
            SessionStartCounts counts = SessionStartCounts.From(new CompanionProfile[0]);

            Assert.Equal(0, counts.Total);
            Assert.False(counts.ShowLine);
        }

        [Fact]
        public void NullList_NoLine()
        {
            Assert.False(SessionStartCounts.From(null).ShowLine);
        }

        [Fact]
        public void OnlyAutoCounts_SuggestAndOffDoNot()
        {
            SessionStartCounts counts = SessionStartCounts.From(new[]
            {
                Profile(AutomationLevel.Auto, AutomationLevel.Auto),
                Profile(AutomationLevel.Suggest, AutomationLevel.Off),
                Profile(AutomationLevel.Auto, AutomationLevel.Suggest),
                Profile(AutomationLevel.Off, AutomationLevel.Auto),
                null,
            });

            Assert.True(counts.ShowLine);
            Assert.Equal(4, counts.Total);
            Assert.Equal(2, counts.EquipOn);
            Assert.Equal(2, counts.RolesOn);
        }

        [Fact]
        public void AllOff_StillShowsTheLine()
        {
            SessionStartCounts counts = SessionStartCounts.From(new[] { Profile(AutomationLevel.Off, AutomationLevel.Off) });

            Assert.True(counts.ShowLine);
            Assert.Equal(1, counts.Total);
            Assert.Equal(0, counts.EquipOn);
            Assert.Equal(0, counts.RolesOn);
        }
    }
}
