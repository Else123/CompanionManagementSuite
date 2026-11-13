using CompanionSuite.Equip;
using Xunit;

namespace CompanionSuite.Tests
{
    public class AutoEquipSessionTests
    {
        [Fact]
        public void Close_WithoutReset_ReportsApplied()
        {
            var session = new AutoEquipSession(3);
            Assert.Equal(AutoEquipNotice.Applied, session.OnClosed());
        }

        [Fact]
        public void Close_WithNothingChanged_ReportsNothing()
        {
            var session = new AutoEquipSession(0);
            Assert.Equal(AutoEquipNotice.None, session.OnClosed());
        }

        [Fact]
        public void Cancel_ReportsRevertedByCancel_AndCloseStaysSilent()
        {
            var session = new AutoEquipSession(2);
            Assert.Equal(AutoEquipNotice.RevertedByCancel, session.OnReset(true));
            Assert.Equal(AutoEquipNotice.None, session.OnClosed());
        }

        [Fact]
        public void ResetButton_ReportsRevertedByReset_AndCloseStaysSilent()
        {
            var session = new AutoEquipSession(2);
            Assert.Equal(AutoEquipNotice.RevertedByReset, session.OnReset(false));
            Assert.Equal(AutoEquipNotice.None, session.OnClosed());
        }

        [Fact]
        public void Reset_WithNothingChanged_ReportsNothing()
        {
            var session = new AutoEquipSession(0);
            Assert.Equal(AutoEquipNotice.None, session.OnReset(true));
        }

        [Fact]
        public void SecondReset_AfterResetButton_IsSilent_EvenOnCancel()
        {
            var session = new AutoEquipSession(2);
            session.OnReset(false);
            Assert.Equal(AutoEquipNotice.None, session.OnReset(true));
        }

        [Fact]
        public void Close_AfterReset_WithNothingChanged_StaysSilent()
        {
            var session = new AutoEquipSession(0);
            session.OnReset(false);
            Assert.Equal(AutoEquipNotice.None, session.OnClosed());
        }

        [Fact]
        public void ChangedSlots_ExposesConstructorValue()
        {
            Assert.Equal(4, new AutoEquipSession(4).ChangedSlots);
        }
    }
}
