using System.Linq;
using CompanionSuite.Shopping;
using Xunit;

namespace CompanionSuite.Tests
{
    public class MainPartyVisitSummaryTests
    {
        private static MainPartyHeroResult Hero(string name, int cost = 0, int slots = 0, params string[] bought)
        {
            var hero = new MainPartyHeroResult(name.ToLowerInvariant(), name) { NetCost = cost, InventorySlots = slots };
            foreach (string item in bought)
            {
                hero.BoughtNames.Add(item);
                hero.BoughtItemIds.Add(item.ToLowerInvariant().Replace(' ', '_'));
            }

            return hero;
        }

        private static MainPartyVisitResult Visit(params MainPartyHeroResult[] heroes)
        {
            var visit = new MainPartyVisitResult("Epicrotea");
            visit.Heroes.AddRange(heroes);
            return visit;
        }

        [Fact]
        public void NothingChangedGivesNoLine()
        {
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(Hero("Ana"), Hero("Bor")));
            Assert.Equal(MainPartyLineKind.None, line.Kind);
        }

        [Fact]
        public void NullVisitGivesNoLine()
        {
            Assert.Equal(MainPartyLineKind.None, MainPartyVisitSummary.Build(null).Kind);
        }

        [Fact]
        public void BuyersAreListedWithTheirItemsAndTheNetCostIsTheSum()
        {
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(
                Hero("Ana", 700, 0, "Fine Helmet", "Boots"),
                Hero("Cid"),
                Hero("Bor", 300, 0, "Sword")));

            Assert.Equal(MainPartyLineKind.Shopped, line.Kind);
            Assert.Equal("Ana (Fine Helmet, Boots), Bor (Sword)", line.Shoppers);
            Assert.Equal(1000, line.NetCost);
            Assert.Empty(line.InventoryEntries);
        }

        [Fact]
        public void ZeroAndNegativeNetCostAreCarriedForTheVariants()
        {
            Assert.Equal(0, MainPartyVisitSummary.Build(Visit(Hero("Ana", 0, 0, "Boots"))).NetCost);
            Assert.Equal(-120, MainPartyVisitSummary.Build(Visit(Hero("Ana", -120, 0, "Boots"))).NetCost);
        }

        [Fact]
        public void InventoryOnlyVisitIsItsOwnKind()
        {
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(Hero("Cid", 0, 2), Hero("Ana")));

            Assert.Equal(MainPartyLineKind.InventoryOnly, line.Kind);
            Assert.Equal(string.Empty, line.Shoppers);
            Assert.Single(line.InventoryEntries);
            Assert.Equal("Cid", line.InventoryEntries[0].Key);
            Assert.Equal(2, line.InventoryEntries[0].Value);
        }

        [Fact]
        public void PurchasesAndInventoryChangesShareOneLine()
        {
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(
                Hero("Ana", 500, 1, "Boots"),
                Hero("Cid", 0, 2)));

            Assert.Equal(MainPartyLineKind.Shopped, line.Kind);
            Assert.Equal("Ana (Boots)", line.Shoppers);
            Assert.Equal(new[] { "Ana", "Cid" }, line.InventoryEntries.Select(e => e.Key).ToArray());
            Assert.Equal(new[] { 1, 2 }, line.InventoryEntries.Select(e => e.Value).ToArray());
        }

        [Fact]
        public void VisitResultTotalsAddUpOverTheHeroes()
        {
            MainPartyVisitResult visit = Visit(Hero("Ana", 500, 1, "Boots", "Gloves"), Hero("Bor", -50, 2, "Sword"));
            Assert.Equal(450, visit.NetCost);
            Assert.Equal(3, visit.TotalBought);
            Assert.Equal(3, visit.TotalInventorySlots);
            Assert.True(visit.Heroes.All(h => h.Changed));
        }

        [Fact]
        public void MovedItemsAloneFormALine()
        {
            var hero = Hero("Ana");
            hero.ItemsMovedToInventory = 2;
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(hero));

            Assert.Equal(MainPartyLineKind.EventsOnly, line.Kind);
            Assert.Equal(2, line.MovedToInventory);
            Assert.Equal(0, line.ErrorNetCost);
        }

        [Fact]
        public void ErrorWithGoldBookedAloneFormsALineWithTheRealCost()
        {
            var hero = Hero("Ana", 350);
            hero.ShoppingError = true;
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(hero));

            Assert.Equal(MainPartyLineKind.EventsOnly, line.Kind);
            Assert.Equal(350, line.ErrorNetCost);
            Assert.Equal(350, line.NetCost);
        }

        [Fact]
        public void ErrorsOfTwoHeroesThatCancelToZeroStillFormALine()
        {
            var spent = Hero("Ana", 100);
            spent.ShoppingError = true;
            var gained = Hero("Bor", -100);
            gained.ShoppingError = true;
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(spent, gained));

            Assert.Equal(MainPartyLineKind.EventsOnly, line.Kind);
            Assert.True(line.ErrorWithGold);
            Assert.Equal(0, line.NetCost);
            Assert.Equal(100, line.ErrorNetCost);
        }

        [Fact]
        public void ErrorWithANetGainNamesNoAmount()
        {
            var hero = Hero("Ana", -50);
            hero.ShoppingError = true;
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(hero));

            Assert.Equal(MainPartyLineKind.EventsOnly, line.Kind);
            Assert.True(line.ErrorWithGold);
            Assert.Equal(0, line.ErrorNetCost);
        }

        [Fact]
        public void ErrorWithoutGoldMovedGivesNoLine()
        {
            var hero = Hero("Ana", 0);
            hero.ShoppingError = true;
            Assert.Equal(MainPartyLineKind.None, MainPartyVisitSummary.Build(Visit(hero)).Kind);
        }

        [Fact]
        public void EventsAreAppendedToAShoppedLineNotASecondLine()
        {
            var failed = Hero("Bor", 200);
            failed.ShoppingError = true;
            var mover = Hero("Cid");
            mover.ItemsMovedToInventory = 1;
            MainPartyVisitLine line = MainPartyVisitSummary.Build(Visit(Hero("Ana", 500, 0, "Boots"), failed, mover));

            Assert.Equal(MainPartyLineKind.Shopped, line.Kind);
            Assert.Equal(700, line.NetCost);
            Assert.Equal(1, line.MovedToInventory);
            Assert.Equal(200, line.ErrorNetCost);
        }

        [Fact]
        public void HeroWithoutBoughtOrSoldOrSlotsIsNotChanged()
        {
            var hero = Hero("Ana");
            hero.SkipReason = "no allowance account";
            Assert.False(hero.Changed);
        }
    }
}
