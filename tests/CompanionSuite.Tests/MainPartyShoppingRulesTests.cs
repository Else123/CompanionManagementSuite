using CompanionSuite.Shopping;
using Xunit;

namespace CompanionSuite.Tests
{
    public class MainPartyShoppingRulesTests
    {
        // ---- default account ----

        [Fact]
        public void DefaultAccountOpensWhenEverythingFits()
        {
            Assert.True(MainPartyShoppingRules.ShouldOpenDefaultAccount(true, true, false, true));
        }

        [Fact]
        public void DefaultAccountNeedsTheMasterSwitch()
        {
            Assert.False(MainPartyShoppingRules.ShouldOpenDefaultAccount(false, true, false, true));
        }

        [Fact]
        public void DefaultAccountNeedsEquipAuto()
        {
            Assert.False(MainPartyShoppingRules.ShouldOpenDefaultAccount(true, false, false, true));
        }

        [Fact]
        public void ExistingAccountIsTheMarkerAndIsNeverReplaced()
        {
            Assert.False(MainPartyShoppingRules.ShouldOpenDefaultAccount(true, true, true, true));
        }

        [Fact]
        public void DefaultAccountNeedsACompanionInTheMainParty()
        {
            Assert.False(MainPartyShoppingRules.ShouldOpenDefaultAccount(true, true, false, false));
        }

        // ---- skip reasons of the hero ----

        [Fact]
        public void HeroMayShopWhenAllHolds()
        {
            Assert.Equal(MainPartyShoppingSkip.None, MainPartyShoppingRules.SkipForHero(true, true, true, true));
        }

        [Fact]
        public void SwitchOffComesFirst()
        {
            Assert.Equal(MainPartyShoppingSkip.SwitchOff, MainPartyShoppingRules.SkipForHero(false, false, false, false));
        }

        [Fact]
        public void EquipNotAutoComesBeforeAccount()
        {
            Assert.Equal(MainPartyShoppingSkip.AutoEquipNotAuto, MainPartyShoppingRules.SkipForHero(true, false, false, false));
        }

        [Fact]
        public void NoAccountComesBeforeSelfShopping()
        {
            Assert.Equal(MainPartyShoppingSkip.NoAccount, MainPartyShoppingRules.SkipForHero(true, true, false, false));
        }

        [Fact]
        public void SelfShoppingOffIsReported()
        {
            Assert.Equal(MainPartyShoppingSkip.SelfShoppingOff, MainPartyShoppingRules.SkipForHero(true, true, true, false));
        }

        // ---- skip reasons of the budget ----

        [Fact]
        public void EmptyBalanceWithGoldAboveTheReserveIsBalanceEmpty()
        {
            Assert.Equal(MainPartyShoppingSkip.BalanceEmpty, MainPartyShoppingRules.SkipForBudget(false, 0, 9000, 5000));
        }

        [Fact]
        public void GoldAtTheReserveIsReserveReachedWhateverTheBalance()
        {
            Assert.Equal(MainPartyShoppingSkip.ReserveReached, MainPartyShoppingRules.SkipForBudget(false, 2000, 5000, 5000));
            Assert.Equal(MainPartyShoppingSkip.ReserveReached, MainPartyShoppingRules.SkipForBudget(false, 0, 300, 5000));
            Assert.Equal(MainPartyShoppingSkip.ReserveReached, MainPartyShoppingRules.SkipForBudget(true, 0, 800, 5000));
        }

        [Fact]
        public void TwoBudgetReasonsAreDistinct()
        {
            Assert.NotEqual(
                MainPartyShoppingRules.Text(MainPartyShoppingSkip.BalanceEmpty),
                MainPartyShoppingRules.Text(MainPartyShoppingSkip.ReserveReached));
        }

        [Fact]
        public void BudgetAvailableGivesNoReason()
        {
            Assert.Equal(MainPartyShoppingSkip.None, MainPartyShoppingRules.SkipForBudget(false, 1, 5001, 5000));
            Assert.Equal(MainPartyShoppingSkip.None, MainPartyShoppingRules.SkipForBudget(true, 0, 5001, 5000));
        }

        [Fact]
        public void CombinedRuleReturnsTheHeroReasonBeforeTheBudgetReason()
        {
            Assert.Equal(MainPartyShoppingSkip.NoAccount,
                MainPartyShoppingRules.SkipFor(true, true, false, false, false, 0, 100, 5000));
            Assert.Equal(MainPartyShoppingSkip.ReserveReached,
                MainPartyShoppingRules.SkipFor(true, true, true, true, false, 1000, 100, 5000));
            Assert.Equal(MainPartyShoppingSkip.None,
                MainPartyShoppingRules.SkipFor(true, true, true, true, false, 1000, 9000, 5000));
        }

        [Fact]
        public void RuleAgreesWithAccountBudget()
        {
            // The rule says None exactly when the account's AvailableBudget is above 0.
            foreach (bool unlimited in new[] { false, true })
            {
                foreach (int balance in new[] { 0, 500 })
                {
                    foreach (int gold in new[] { 0, 4999, 5000, 5001, 20000 })
                    {
                        var account = new CompanionSuite.Allowance.AllowanceAccount(1000, unlimited, balance, true);
                        bool hasBudget = account.AvailableBudget(gold, 5000) > 0;
                        bool none = MainPartyShoppingRules.SkipForBudget(unlimited, account.Balance, gold, 5000) == MainPartyShoppingSkip.None;
                        Assert.Equal(hasBudget, none);
                    }
                }
            }
        }

        // ---- modifier clamps ----

        [Theory]
        [InlineData(1.2, 1.0)]
        [InlineData(1.0, 1.0)]
        [InlineData(0.8, 0.8)]
        [InlineData(0.0, 0.0)]
        public void OfferFactorIgnoresABonusAndKeepsAMalus(double factor, double expected)
        {
            Assert.Equal(expected, MainPartyShoppingRules.OfferFactor(factor), 9);
        }

        [Theory]
        [InlineData(1.2, 1.2)]
        [InlineData(1.0, 1.0)]
        [InlineData(0.8, 1.0)]
        [InlineData(0.0, 1.0)]
        public void WornFactorKeepsABonusAndIgnoresAMalus(double factor, double expected)
        {
            Assert.Equal(expected, MainPartyShoppingRules.WornFactor(factor), 9);
        }

        // ---- texts ----

        [Fact]
        public void NoneHasNoTextAndEveryReasonHasAStableOne()
        {
            Assert.Null(MainPartyShoppingRules.Text(MainPartyShoppingSkip.None));
            foreach (MainPartyShoppingSkip skip in System.Enum.GetValues(typeof(MainPartyShoppingSkip)))
            {
                if (skip == MainPartyShoppingSkip.None)
                {
                    continue;
                }

                string text = MainPartyShoppingRules.Text(skip);
                Assert.False(string.IsNullOrWhiteSpace(text));
                Assert.DoesNotContain(text, c => char.IsDigit(c));
            }
        }
    }
}
