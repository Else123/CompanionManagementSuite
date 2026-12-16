using CompanionSuite.Allowance;
using Xunit;

namespace CompanionSuite.Tests
{
    public class AllowanceReserveTests
    {
        [Fact]
        public void MinimumWinsWhenWagesAreSmaller()
        {
            Assert.Equal(5000, AllowanceReserve.Compute(5000, 3, 400));
        }

        [Fact]
        public void WagesWinWhenTheyAreLarger()
        {
            Assert.Equal(9000, AllowanceReserve.Compute(5000, 3, 3000));
        }

        [Fact]
        public void EqualValuesGiveThatValue()
        {
            Assert.Equal(6000, AllowanceReserve.Compute(6000, 3, 2000));
        }

        [Fact]
        public void ZeroDaysKeepsOnlyTheMinimum()
        {
            Assert.Equal(5000, AllowanceReserve.Compute(5000, 0, 100000));
        }

        [Fact]
        public void ZeroMinimumLeavesTheWages()
        {
            Assert.Equal(1200, AllowanceReserve.Compute(0, 3, 400));
        }

        [Fact]
        public void NegativeInputsCountAsZero()
        {
            Assert.Equal(0, AllowanceReserve.Compute(-1, -3, -400));
            Assert.Equal(5000, AllowanceReserve.Compute(5000, -3, 400));
            Assert.Equal(5000, AllowanceReserve.Compute(5000, 3, -400));
            Assert.Equal(1200, AllowanceReserve.Compute(-5000, 3, 400));
        }

        [Fact]
        public void OverflowIsClampedToIntMaxValue()
        {
            Assert.Equal(int.MaxValue, AllowanceReserve.Compute(0, 30, int.MaxValue));
            Assert.Equal(int.MaxValue, AllowanceReserve.Compute(int.MaxValue, 30, int.MaxValue));
            Assert.Equal(int.MaxValue, AllowanceReserve.Compute(int.MaxValue, 0, 0));
        }

        [Fact]
        public void DefaultSettingsKeepThreeDaysOfWages()
        {
            var settings = new AllowanceSettings();
            Assert.Equal(3, settings.WageDays);
            Assert.Equal(5000, settings.PlayerMinimumReserve);
        }

        // The early game: a player with 300-800 gold and the shipped defaults has a budget of 0 for everybody.
        [Theory]
        [InlineData(300)]
        [InlineData(500)]
        [InlineData(800)]
        public void EarlyGameBudgetIsZeroForNormalAndUnlimitedAccounts(int playerGold)
        {
            var settings = new AllowanceSettings();
            int reserve = AllowanceReserve.Compute(settings.PlayerMinimumReserve, settings.WageDays, 150);

            Assert.Equal(0, new AllowanceAccount(1000, false, 1000, true).AvailableBudget(playerGold, reserve));
            Assert.Equal(0, new AllowanceAccount(0, true, 0, true).AvailableBudget(playerGold, reserve));
        }

        [Fact]
        public void BigWageBillRaisesTheFloorAboveTheMinimum()
        {
            int reserve = AllowanceReserve.Compute(5000, 3, 3000);
            Assert.Equal(0, new AllowanceAccount(0, true, 0, true).AvailableBudget(8000, reserve));
            Assert.Equal(1000, new AllowanceAccount(0, true, 0, true).AvailableBudget(10000, reserve));
        }
    }
}
