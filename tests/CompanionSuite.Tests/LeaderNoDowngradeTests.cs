using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using CompanionSuite.Shopping;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// E-away (d): the leader / governor shopping path never downgrades. The worn item competes with every
    /// offer, including the party's own loot (price 0) and modifier variants of the very same item, which the
    /// integration layer hands over as separate effectiveness values (modifier-aware ItemView).
    /// </summary>
    public class LeaderNoDowngradeTests
    {
        private readonly ShoppingPlanner _planner = new ShoppingPlanner();

        private static ItemView Item(string id, ItemCategory category, float effectiveness)
        {
            return new ItemView(id, category, effectiveness, 2, null, 0);
        }

        private static ShoppingRequest Request(
            IList<MarketOffer> offers,
            IDictionary<EquipSlot, WornItem> wornArmor = null,
            IList<WornItem> wornWeapons = null)
        {
            return new ShoppingRequest(
                CombatArchetype.Infantry,
                new FakeHeroStats(),
                wornArmor != null ? new Dictionary<EquipSlot, WornItem>(wornArmor) : new Dictionary<EquipSlot, WornItem>(),
                wornWeapons != null ? wornWeapons.ToList() : new List<WornItem>(),
                offers.ToList(),
                1000,
                new ShoppingSettings { MaxShareOfBudgetPerItem = 1.0, ImprovementMargin = 0.10 },
                int.MaxValue);
        }

        private static MarketOffer Loot(ItemView item)
        {
            return new MarketOffer(item, 0, OfferSource.PartyLoot);
        }

        private static Dictionary<EquipSlot, WornItem> WornBody(ItemView item)
        {
            return new Dictionary<EquipSlot, WornItem> { { EquipSlot.Body, new WornItem(item, 10) } };
        }

        [Fact]
        public void PlainLoot_DoesNotReplaceTheFineVariantOfTheSameArmor()
        {
            var wornFine = Item("plate", ItemCategory.BodyArmor, 12f);
            var lootPlain = Item("plate", ItemCategory.BodyArmor, 10f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(lootPlain) }, WornBody(wornFine)));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void EqualLoot_DoesNotReplaceTheWornArmor()
        {
            var worn = Item("plate", ItemCategory.BodyArmor, 10f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(Item("plate", ItemCategory.BodyArmor, 10f)) }, WornBody(worn)));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void WorseLootOfAnotherItem_DoesNotReplaceTheWornArmor()
        {
            var worn = Item("plate", ItemCategory.BodyArmor, 12f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(Item("mail", ItemCategory.BodyArmor, 9f)) }, WornBody(worn)));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void ClearlyBetterLoot_ReplacesTheWornArmor_Control()
        {
            var worn = Item("plate", ItemCategory.BodyArmor, 10f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(Item("mail", ItemCategory.BodyArmor, 20f)) }, WornBody(worn)));

            Assert.Equal(new[] { "mail" }, plan.Purchases.SelectMany(p => p.Acquired).Select(o => o.Item.ItemId).ToArray());
        }

        [Fact]
        public void SameItemBetterModifier_AboveTheMargin_ReplacesTheWornVariant_Control()
        {
            var worn = Item("plate", ItemCategory.BodyArmor, 10f);
            var lootFine = Item("plate", ItemCategory.BodyArmor, 12f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(lootFine) }, WornBody(worn)));

            Assert.Single(plan.Purchases);
        }

        [Fact]
        public void SameItemBetterModifier_BelowTheMargin_DoesNotReplaceTheWornVariant()
        {
            var worn = Item("plate", ItemCategory.BodyArmor, 10f);
            var lootSlightlyBetter = Item("plate", ItemCategory.BodyArmor, 10.5f);

            ShoppingPlan plan = _planner.Plan(Request(new[] { Loot(lootSlightlyBetter) }, WornBody(worn)));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void LockedWornBody_OffersOfThatCategoryAreWithheld_SoNothingReplacesIt()
        {
            // The integration layer drops the offers of every category a locked worn piece occupies
            // (WornLockRule); with them gone the planner has nothing to swap it for. Control: unblocked, it does.
            var worn = Item("plate", ItemCategory.BodyArmor, 10f);
            var offers = new[] { Loot(Item("mail", ItemCategory.BodyArmor, 20f)) };
            var blocked = WornLockRule.BlockedCategories(new[] { EquipSlot.Body }, false);

            ShoppingPlan withheld = _planner.Plan(Request(offers.Where(o => !blocked.Contains(o.Item.Category)).ToList(), WornBody(worn)));
            ShoppingPlan open = _planner.Plan(Request(offers, WornBody(worn)));

            Assert.Empty(withheld.Purchases);
            Assert.Single(open.Purchases);
        }

        [Fact]
        public void PlainWeaponLoot_DoesNotReplaceTheFineVariantOfTheSameWeapon()
        {
            var wornFine = Item("sword", ItemCategory.OneHandedWeapon, 12f);
            var lootPlain = Item("sword", ItemCategory.OneHandedWeapon, 10f);

            ShoppingPlan plan = _planner.Plan(Request(
                new[] { Loot(lootPlain) },
                wornWeapons: new List<WornItem> { new WornItem(wornFine, 10) }));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void ClearlyBetterWeaponLoot_ReplacesTheWornWeapon_Control()
        {
            var worn = Item("club", ItemCategory.OneHandedWeapon, 8f);
            var better = Item("sword", ItemCategory.OneHandedWeapon, 16f);

            ShoppingPlan plan = _planner.Plan(Request(
                new[] { Loot(better) },
                wornWeapons: new List<WornItem> { new WornItem(worn, 5) }));

            Assert.Equal(new[] { "sword" }, plan.Purchases.SelectMany(p => p.Acquired).Select(o => o.Item.ItemId).ToArray());
        }
    }
}
