using CompanionSuite.Allowance;
using CompanionSuite.Core;
using CompanionSuite.Shopping;
using Xunit;

namespace CompanionSuite.Tests
{
    public class HeroShoppingRulesTests
    {
        private const int Max = AllowanceAccount.MaxWeeklyAmount;

        [Theory]
        [InlineData(0, 1, 500)]
        [InlineData(1000, 1, 1500)]
        [InlineData(1200, 1, 1500)]
        [InlineData(1200, -1, 1000)]
        [InlineData(1000, -1, 500)]
        [InlineData(500, -1, 0)]
        [InlineData(0, -1, 0)]
        [InlineData(100, -1, 0)]
        [InlineData(Max, 1, Max)]
        [InlineData(Max - 500, 1, Max)]
        [InlineData(Max + 700, -1, Max - 500)]
        [InlineData(-300, 1, 500)]
        public void NextAmount_steps_snaps_and_clamps(int current, int direction, int expected)
        {
            Assert.Equal(expected, HeroShoppingRules.NextAmount(current, direction, Max));
        }

        [Fact]
        public void NextAmount_with_an_off_grid_maximum_stays_on_the_grid()
        {
            Assert.Equal(1000, HeroShoppingRules.NextAmount(1000, 1, 1200));
        }

        [Fact]
        public void Plus_needs_an_account_that_is_not_unlimited_and_below_the_maximum()
        {
            Assert.False(HeroShoppingRules.PlusEnabled(false, false, 0, Max));
            Assert.False(HeroShoppingRules.PlusEnabled(true, true, 1000, Max));
            Assert.False(HeroShoppingRules.PlusEnabled(true, false, Max, Max));
            Assert.True(HeroShoppingRules.PlusEnabled(true, false, 0, Max));
            Assert.True(HeroShoppingRules.PlusEnabled(true, false, Max - 500, Max));
        }

        [Fact]
        public void Minus_needs_an_account_with_an_amount_or_unlimited()
        {
            Assert.False(HeroShoppingRules.MinusEnabled(false, false, 1000));
            Assert.False(HeroShoppingRules.MinusEnabled(true, false, 0));
            Assert.True(HeroShoppingRules.MinusEnabled(true, false, 500));
            Assert.True(HeroShoppingRules.MinusEnabled(true, true, 0));
        }

        [Fact]
        public void Toggle_turns_on_without_an_account_and_flips_with_one()
        {
            Assert.True(HeroShoppingRules.ShopsAfterToggle(false, false));
            Assert.True(HeroShoppingRules.ShopsAfterToggle(false, true));
            Assert.False(HeroShoppingRules.ShopsAfterToggle(true, true));
            Assert.True(HeroShoppingRules.ShopsAfterToggle(true, false));
        }

        [Fact]
        public void Note_shows_only_reasons_the_player_can_act_on()
        {
            Assert.Equal(ShoppingNote.AutoEquipOff, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.AutoEquipNotAuto, 1000));
            Assert.Equal(ShoppingNote.ReserveReached, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.ReserveReached, 1000));
            Assert.Equal(ShoppingNote.BalanceEmpty, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.BalanceEmpty, 1000));
            Assert.Equal(ShoppingNote.WeeklyZero, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.BalanceEmpty, 0));
            Assert.Equal(ShoppingNote.None, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.None, 1000));
            Assert.Equal(ShoppingNote.None, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.NoAccount, 0));
            Assert.Equal(ShoppingNote.None, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.SelfShoppingOff, 0));
            Assert.Equal(ShoppingNote.None, HeroShoppingRules.NoteFor(MainPartyShoppingSkip.SwitchOff, 0));
        }
    }
}
