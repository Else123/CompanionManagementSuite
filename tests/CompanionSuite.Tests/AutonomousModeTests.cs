using CompanionSuite.Allowance;
using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class AutonomousModeTests
    {
        [Fact]
        public void TurnOn_WithoutAllowance_TakesTheDefaultAmount_Auto_AndShopping()
        {
            AutonomousChange change = AutonomousMode.TurnOn(0, false, 1000);

            Assert.Equal(1000, change.WeeklyAmount);
            Assert.Equal(AutomationLevel.Auto, change.Development);
            Assert.True(change.ShopsOnOwn);
        }

        [Fact]
        public void TurnOn_KeepsAnAmountThePlayerAlreadySet()
        {
            Assert.Equal(7500, AutonomousMode.TurnOn(7500, false, 1000).WeeklyAmount);
        }

        [Fact]
        public void TurnOn_KeepsUnlimited_AndAddsNoAmount()
        {
            Assert.Equal(0, AutonomousMode.TurnOn(0, true, 1000).WeeklyAmount);
        }

        [Theory]
        [InlineData(999999, AllowanceAccount.MaxWeeklyAmount)]
        [InlineData(500, 500)]
        public void TurnOn_ClampsTheDefaultAmount(int configured, int expected)
        {
            Assert.Equal(expected, AutonomousMode.TurnOn(0, false, configured).WeeklyAmount);
        }

        [Theory]
        [InlineData(-5)]
        [InlineData(0)]
        public void TurnOn_WithoutAnyAmount_ChangesNothing(int configured)
        {
            Assert.Null(AutonomousMode.TurnOn(0, false, configured));
        }

        [Fact]
        public void TurnOn_WithUnlimited_NeedsNoAmount()
        {
            Assert.NotNull(AutonomousMode.TurnOn(0, true, 0));
        }

        [Fact]
        public void TurnOff_ResetsDevelopmentAndShopping_AndLeavesTheAllowanceAlone()
        {
            AutonomousChange change = AutonomousMode.TurnOff();

            Assert.Null(change.WeeklyAmount);
            Assert.Equal(AutonomousMode.OffDevelopmentLevel, change.Development);
            Assert.NotEqual(AutomationLevel.Auto, change.Development);
            Assert.False(change.ShopsOnOwn);
        }

        [Theory]
        [InlineData(1000, false, AutomationLevel.Auto, true, true)]
        [InlineData(0, true, AutomationLevel.Auto, true, true)]
        [InlineData(0, false, AutomationLevel.Auto, true, false)]
        [InlineData(1000, false, AutomationLevel.Suggest, true, false)]
        [InlineData(1000, false, AutomationLevel.Off, true, false)]
        [InlineData(1000, false, AutomationLevel.Auto, false, false)]
        public void IsOn_NeedsAllowanceAutoAndShopping(int weekly, bool unlimited, AutomationLevel level, bool shops, bool expected)
        {
            Assert.Equal(expected, AutonomousMode.IsOn(weekly, unlimited, level, shops));
        }

        [Fact]
        public void TurnOn_ThenIsOn_AndTurnOff_ThenNotOn()
        {
            AutonomousChange on = AutonomousMode.TurnOn(0, false, 1000);
            Assert.True(AutonomousMode.IsOn(on.WeeklyAmount.Value, false, on.Development, on.ShopsOnOwn));

            AutonomousChange off = AutonomousMode.TurnOff();
            Assert.False(AutonomousMode.IsOn(on.WeeklyAmount.Value, false, off.Development, off.ShopsOnOwn));
        }

        [Theory]
        [InlineData(AutomationLevel.Auto, false, true)]
        [InlineData(AutomationLevel.Auto, true, false)]
        [InlineData(AutomationLevel.Suggest, false, false)]
        [InlineData(AutomationLevel.Off, false, false)]
        public void GlobalSwitchHint_OnlyForAutoWhileTheSwitchIsOff(AutomationLevel level, bool switchOn, bool expected)
        {
            Assert.Equal(expected, AutonomousMode.ShowGlobalSwitchHint(level, switchOn));
        }
    }
}
