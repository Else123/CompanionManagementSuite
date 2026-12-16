using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using CompanionSuite.Shopping;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// AC2 of docs/SPEC-allowance-muster.md. Semantics under test:
    /// improvement margin = candidate.Effectiveness &gt;= worn.Effectiveness x (1 + margin), empty slot needs none;
    /// per-item share = buy price of one step &lt;= MaxShareOfBudgetPerItem x initial AvailableBudget;
    /// net cost = buy price - resale of replaced items, each step must fit the budget remaining after earlier steps.
    /// </summary>
    public class ShoppingPlannerTests
    {
        private readonly ShoppingPlanner _planner = new ShoppingPlanner();

        private static ItemView Item(string id, ItemCategory cat, float eff, int tier = 1, string skill = null, int difficulty = 0)
        {
            return new ItemView(id, cat, eff, tier, skill, difficulty);
        }

        private static MarketOffer Market(ItemView item, int price)
        {
            return new MarketOffer(item, price, OfferSource.TownMarket);
        }

        private static MarketOffer Loot(ItemView item)
        {
            return new MarketOffer(item, 0, OfferSource.PartyLoot);
        }

        private static ShoppingSettings Settings(double share = 1.0, double margin = 0.10)
        {
            return new ShoppingSettings { MaxShareOfBudgetPerItem = share, ImprovementMargin = margin };
        }

        private static ShoppingRequest Request(
            CombatArchetype archetype,
            IList<MarketOffer> offers,
            int budget,
            ShoppingSettings settings = null,
            FakeHeroStats hero = null,
            IDictionary<EquipSlot, WornItem> worn = null,
            IList<WornItem> wornWeapons = null,
            int townGold = int.MaxValue)
        {
            var wornArmor = new Dictionary<EquipSlot, WornItem>();
            if (worn != null)
            {
                foreach (var pair in worn)
                {
                    wornArmor[pair.Key] = pair.Value;
                }
            }

            return new ShoppingRequest(
                archetype,
                hero ?? new FakeHeroStats(),
                wornArmor,
                wornWeapons != null ? wornWeapons.ToList() : new List<WornItem>(),
                offers.ToList(),
                budget,
                settings ?? Settings(),
                townGold);
        }

        private static List<ShoppingStep> Steps(ShoppingPlan plan)
        {
            return plan.Purchases.Select(p => p.Step).ToList();
        }

        private static List<string> BoughtIds(ShoppingPlan plan)
        {
            return plan.Purchases.SelectMany(p => p.Acquired).Select(o => o.Item.ItemId).ToList();
        }

        // ---- priority order -------------------------------------------------------------------

        [Fact]
        public void Priority_BudgetRunsOut_EarlierStepsGetTheBudgetFirst()
        {
            // Four empty armor slots, each offer costs 40, budget 100 (share cap 50): only two fit.
            var offers = new List<MarketOffer>
            {
                Market(Item("gloves", ItemCategory.HandArmor, 10f), 40),
                Market(Item("leg", ItemCategory.LegArmor, 10f), 40),
                Market(Item("head", ItemCategory.HeadArmor, 10f), 40),
                Market(Item("body", ItemCategory.BodyArmor, 10f), 40),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 100, Settings(share: 0.5)));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Body, ShoppingStep.Head }, Steps(plan));
        }

        [Fact]
        public void Priority_WeaponsComeAfterBodyAndBeforeHead()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("head", ItemCategory.HeadArmor, 10f), 40),
                Market(Item("sword", ItemCategory.OneHandedWeapon, 10f), 40),
                Market(Item("body", ItemCategory.BodyArmor, 10f), 40),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000));

            Assert.Equal(
                new List<ShoppingStep> { ShoppingStep.Body, ShoppingStep.Weapons, ShoppingStep.Head },
                Steps(plan));
        }

        [Fact]
        public void Priority_FullOrderIsBodyWeaponsHeadLegGlovesCapeHorseHarness()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("harness", ItemCategory.MountHarness, 10f), 10),
                Market(Item("horse", ItemCategory.Mount, 10f), 10),
                Market(Item("cape", ItemCategory.Cape, 10f), 10),
                Market(Item("gloves", ItemCategory.HandArmor, 10f), 10),
                Market(Item("leg", ItemCategory.LegArmor, 10f), 10),
                Market(Item("head", ItemCategory.HeadArmor, 10f), 10),
                Market(Item("sword", ItemCategory.OneHandedWeapon, 10f), 10),
                Market(Item("body", ItemCategory.BodyArmor, 10f), 10),
            };
            var hero = new FakeHeroStats().With(Skills.Riding, 100);

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 10000, hero: hero));

            Assert.Equal(
                new List<ShoppingStep>
                {
                    ShoppingStep.Body, ShoppingStep.Weapons, ShoppingStep.Head, ShoppingStep.Leg,
                    ShoppingStep.Gloves, ShoppingStep.Cape, ShoppingStep.Horse, ShoppingStep.Harness,
                },
                Steps(plan));
        }

        // ---- usability ------------------------------------------------------------------------

        [Fact]
        public void SkillGate_ArmorAboveHeroSkill_IsNeverBought()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("heavy", ItemCategory.BodyArmor, 90f, 5, Skills.Athletics, 50), 100),
            };
            var hero = new FakeHeroStats().With(Skills.Athletics, 49);

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 10000, hero: hero));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void SkillGate_ArmorAtExactlyHeroSkill_CanBeBought()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("heavy", ItemCategory.BodyArmor, 90f, 5, Skills.Athletics, 50), 100),
            };
            var hero = new FakeHeroStats().With(Skills.Athletics, 50);

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 10000, hero: hero));

            Assert.Equal(new List<string> { "heavy" }, BoughtIds(plan));
        }

        [Fact]
        public void SkillGate_WeaponAboveHeroSkill_IsNeverBought()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("warbow", ItemCategory.Bow, 60f, 5, Skills.Bow, 100), 100),
                Market(Item("arrows", ItemCategory.Arrows, 10f), 10),
            };
            var hero = new FakeHeroStats().With(Skills.Bow, 10);

            var plan = _planner.Plan(Request(CombatArchetype.Bow, offers, 10000, hero: hero));

            Assert.DoesNotContain("warbow", BoughtIds(plan));
        }

        [Fact]
        public void ArchetypeWeaponClass_InfantryNeverBuysBowOrArrows()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("bow", ItemCategory.Bow, 90f), 100),
                Market(Item("arrows", ItemCategory.Arrows, 50f), 10),
                Market(Item("sword", ItemCategory.OneHandedWeapon, 10f), 30),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 10000));

            var ids = BoughtIds(plan);
            Assert.DoesNotContain("bow", ids);
            Assert.DoesNotContain("arrows", ids);
            Assert.Contains("sword", ids);
        }

        // ---- ranged weapon + ammo as one step -------------------------------------------------

        [Fact]
        public void Ranged_BowIsBoughtTogetherWithArrowsInOneStep()
        {
            var sword = new WornItem(Item("sword", ItemCategory.OneHandedWeapon, 20f), 10);
            var offers = new List<MarketOffer>
            {
                Market(Item("bow", ItemCategory.Bow, 30f), 50),
                Market(Item("arrows", ItemCategory.Arrows, 10f), 20),
            };

            var plan = _planner.Plan(Request(
                CombatArchetype.Bow, offers, 500, wornWeapons: new List<WornItem> { sword }));

            var weapons = plan.Purchases.Single(p => p.Step == ShoppingStep.Weapons);
            Assert.Equal(
                new List<string> { "arrows", "bow" },
                weapons.Acquired.Select(o => o.Item.ItemId).OrderBy(s => s).ToList());
        }

        [Fact]
        public void Ranged_BudgetCoversBowButNotArrows_NeitherIsBought()
        {
            var sword = new WornItem(Item("sword", ItemCategory.OneHandedWeapon, 20f), 10);
            var offers = new List<MarketOffer>
            {
                Market(Item("bow", ItemCategory.Bow, 30f), 50),
                Market(Item("arrows", ItemCategory.Arrows, 10f), 20),
            };

            // Bow alone (50) fits the 60 budget, bow + arrows (70) does not.
            var plan = _planner.Plan(Request(
                CombatArchetype.Bow, offers, 60, wornWeapons: new List<WornItem> { sword }));

            var ids = BoughtIds(plan);
            Assert.DoesNotContain("bow", ids);
            Assert.DoesNotContain("arrows", ids);
        }

        [Fact]
        public void Ranged_BowOfferedWithoutAnyAmmo_IsNotBought()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("bow", ItemCategory.Bow, 30f), 50),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Bow, offers, 500));

            Assert.DoesNotContain("bow", BoughtIds(plan));
        }

        [Fact]
        public void Ranged_CrossbowNeedsBoltsNotArrows()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("xbow", ItemCategory.Crossbow, 30f), 50),
                Market(Item("arrows", ItemCategory.Arrows, 10f), 20),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Crossbow, offers, 500));

            Assert.DoesNotContain("xbow", BoughtIds(plan));
        }

        // ---- main party: modifier clamps (D19) ------------------------------------------------

        private ShoppingPlan PlanBody(float wornBase, double wornFactor, float offerBase, double offerFactor)
        {
            // The same rating the market snapshot applies for a main-party companion: offer min(1, f), worn max(1, f).
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("B", ItemCategory.BodyArmor, (float)(wornBase * MainPartyShoppingRules.WornFactor(wornFactor))), 20) },
            };
            var offers = new List<MarketOffer>
            {
                Market(Item("A|fine", ItemCategory.BodyArmor, (float)(offerBase * MainPartyShoppingRules.OfferFactor(offerFactor))), 100),
            };
            return _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, worn: worn));
        }

        [Fact]
        public void MainParty_FineOfferThatOnlyBeatsThePlainWornItemByItsModifierIsNotBought()
        {
            // Worn plain B 40; Fine A base 38 x 1.2 = 45.6 would pass the 10 % margin (44), but the equip pass sees A as 38.
            Assert.Empty(PlanBody(40f, 1.0, 38f, 1.2).Purchases);
        }

        [Fact]
        public void MainParty_RealUpgradeIsStillBoughtWhateverTheModifier()
        {
            var plan = PlanBody(40f, 1.0, 50f, 1.2);
            Assert.Equal(new List<string> { "A|fine" }, plan.Purchases.SelectMany(p => p.Acquired).Select(o => o.Item.ItemId).ToList());
        }

        [Fact]
        public void MainParty_WornModifierVariantIsKeptOnEqualRatingWhenAnotherWeaponImproves()
        {
            // Worn "sword|rusty" is rated like the plain "sword" offer (20 = 20). A shield is a real improvement; the plain sword
            // must not be bought on the side just because its id sorts before "sword|rusty".
            var sword = new WornItem(Item("sword|rusty", ItemCategory.OneHandedWeapon, 20f), 10);
            var offers = new List<MarketOffer>
            {
                Market(Item("sword", ItemCategory.OneHandedWeapon, 20f), 30),
                Market(Item("shield", ItemCategory.Shield, 30f), 40),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 500, wornWeapons: new List<WornItem> { sword }));

            Assert.Contains("shield", BoughtIds(plan));
            Assert.DoesNotContain("sword", BoughtIds(plan));
            Assert.DoesNotContain(plan.Purchases.SelectMany(p => p.Replaced), w => w.Item.ItemId == "sword|rusty");
        }

        [Fact]
        public void SecondThrownStackOfAnotherVariantIsStillBought()
        {
            // Two stacks of thrown weapons are wanted: the plain variant must fill the free slot next to the worn better one.
            var javelin = new WornItem(Item("javelin|fine", ItemCategory.Thrown, 22f), 10);
            var offers = new List<MarketOffer> { Market(Item("javelin", ItemCategory.Thrown, 20f), 30) };

            var plan = _planner.Plan(Request(CombatArchetype.Skirmisher, offers, 500, wornWeapons: new List<WornItem> { javelin }));

            Assert.Contains("javelin", BoughtIds(plan));
            Assert.Empty(plan.Purchases.SelectMany(x => x.Replaced));
        }

        [Fact]
        public void MainParty_WornAmmoVariantIsKeptOnEqualRatingWhenTheBowImproves()
        {
            // An archer carries one ammo stack, so plain arrows at equal rating would only replace the worn ones.
            var bow = new WornItem(Item("old_bow", ItemCategory.Bow, 20f), 10);
            var arrows = new WornItem(Item("arrows|rusty", ItemCategory.Arrows, 10f), 5);
            var offers = new List<MarketOffer>
            {
                Market(Item("new_bow", ItemCategory.Bow, 40f), 50),
                Market(Item("arrows", ItemCategory.Arrows, 10f), 20),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Bow, offers, 500, wornWeapons: new List<WornItem> { bow, arrows }));

            Assert.Contains("new_bow", BoughtIds(plan));
            Assert.DoesNotContain("arrows", BoughtIds(plan));
        }

        // ---- budget, share, resale ------------------------------------------------------------

        [Fact]
        public void Budget_NetCostUsesResaleOfReplacedItem()
        {
            // Budget 100, share cap 50. Body 50 (empty slot) -> 50 left. Head costs 50 but replaces a
            // helmet resold for 40 -> net 10 -> fits. Leg costs 50, nothing to resell -> net 50 > 40 left.
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Head, new WornItem(Item("old_head", ItemCategory.HeadArmor, 10f), 40) },
            };
            var offers = new List<MarketOffer>
            {
                Market(Item("body", ItemCategory.BodyArmor, 30f), 50),
                Market(Item("head", ItemCategory.HeadArmor, 30f), 50),
                Market(Item("leg", ItemCategory.LegArmor, 30f), 50),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 100, Settings(share: 0.5), worn: worn));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Body, ShoppingStep.Head }, Steps(plan));
            Assert.Equal(60, plan.TotalNetCost);
            var head = plan.Purchases.Single(p => p.Step == ShoppingStep.Head);
            Assert.Equal("old_head", head.Replaced.Single().Item.ItemId);
            Assert.Equal(10, head.NetCost);
        }

        [Fact]
        public void Budget_TotalNetCostNeverExceedsAvailableBudget()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("body", ItemCategory.BodyArmor, 30f), 33),
                Market(Item("head", ItemCategory.HeadArmor, 30f), 33),
                Market(Item("leg", ItemCategory.LegArmor, 30f), 33),
                Market(Item("gloves", ItemCategory.HandArmor, 30f), 33),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 100));

            Assert.True(plan.TotalNetCost <= 100);
            Assert.Equal(3, plan.Purchases.Count);
        }

        [Fact]
        public void Share_BuyPriceAtExactlyTheShareIsAllowed_OneAboveIsNot()
        {
            var atCap = new List<MarketOffer> { Market(Item("body", ItemCategory.BodyArmor, 30f), 50) };
            var aboveCap = new List<MarketOffer> { Market(Item("body", ItemCategory.BodyArmor, 30f), 51) };

            var okPlan = _planner.Plan(Request(CombatArchetype.Infantry, atCap, 100, Settings(share: 0.5)));
            var noPlan = _planner.Plan(Request(CombatArchetype.Infantry, aboveCap, 100, Settings(share: 0.5)));

            Assert.Equal(new List<string> { "body" }, BoughtIds(okPlan));
            Assert.Empty(noPlan.Purchases);
        }

        [Fact]
        public void Share_AppliesToBuyPriceNotNetCost()
        {
            // Net cost would be 10 (60 - 50), but the buy price 60 exceeds the 50 cap.
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 10f), 50) },
            };
            var offers = new List<MarketOffer> { Market(Item("body", ItemCategory.BodyArmor, 30f), 60) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 100, Settings(share: 0.5), worn: worn));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void Share_BestAffordableItemIsChosen_NotTheBestOverall()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("great", ItemCategory.BodyArmor, 50f), 90),
                Market(Item("good", ItemCategory.BodyArmor, 30f), 40),
                Market(Item("okay", ItemCategory.BodyArmor, 20f), 20),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 100, Settings(share: 0.5)));

            Assert.Equal(new List<string> { "good" }, BoughtIds(plan));
        }

        // ---- weapon step honours prices (review W2) -------------------------------------------

        [Fact]
        public void Weapons_ExpensiveBestWeaponDoesNotBlockAnAffordableImprovement()
        {
            var sword = new WornItem(Item("sword", ItemCategory.OneHandedWeapon, 20f), 5);
            var offers = new List<MarketOffer>
            {
                Market(Item("great", ItemCategory.OneHandedWeapon, 90f), 900),
                Market(Item("good", ItemCategory.OneHandedWeapon, 40f), 80),
            };

            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, offers, 200, wornWeapons: new List<WornItem> { sword }));

            Assert.Equal(new List<string> { "good" }, BoughtIds(plan));
        }

        [Fact]
        public void Weapons_PriceAboveShareCapIsFilteredBeforeSelection()
        {
            var sword = new WornItem(Item("sword", ItemCategory.OneHandedWeapon, 20f), 5);
            var offers = new List<MarketOffer>
            {
                Market(Item("great", ItemCategory.OneHandedWeapon, 90f), 150),
                Market(Item("good", ItemCategory.OneHandedWeapon, 40f), 80),
            };

            // Share 50 % of 200 = 100: "great" (150) is out although the budget alone would allow it.
            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, offers, 200, Settings(share: 0.5), wornWeapons: new List<WornItem> { sword }));

            Assert.Equal(new List<string> { "good" }, BoughtIds(plan));
        }

        // ---- town gold limits resale (review W4) ----------------------------------------------

        [Fact]
        public void TownGold_ResaleIsCappedAtWhatTheTownCanPay()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 10f), 200) },
            };
            var offers = new List<MarketOffer> { Market(Item("new", ItemCategory.BodyArmor, 50f), 250) };

            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, offers, 250, worn: worn, townGold: 50));

            var purchase = plan.Purchases.Single();
            Assert.Equal(50, purchase.ResalePrice);
            Assert.Equal(200, purchase.NetCost);
        }

        [Fact]
        public void TownGold_PoorTownMakesTheStepUnaffordable()
        {
            // Net cost would be 50 (250 - 200) with a rich town, but the town holds 20 gold only.
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 10f), 200) },
            };
            var offers = new List<MarketOffer> { Market(Item("new", ItemCategory.BodyArmor, 50f), 250) };

            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, offers, 100, Settings(share: 3.0), worn: worn, townGold: 20));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void TownGold_IsConsumedAcrossSteps()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old_body", ItemCategory.BodyArmor, 10f), 45) },
                { EquipSlot.Head, new WornItem(Item("old_head", ItemCategory.HeadArmor, 10f), 45) },
            };
            var offers = new List<MarketOffer>
            {
                Market(Item("body", ItemCategory.BodyArmor, 50f), 50),
                Market(Item("head", ItemCategory.HeadArmor, 50f), 50),
            };

            // Town gold 45 pays the body resale in full and nothing is left for the head: head net 50 > 45 left.
            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, offers, 50, worn: worn, townGold: 45));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Body }, Steps(plan));
        }

        // ---- cheaper first at equal rank (review W7) ------------------------------------------

        [Fact]
        public void Tie_EquallyRankedItems_TheCheaperOfferIsBought()
        {
            var cheap = Item("z_body", ItemCategory.BodyArmor, 30f, 2);
            var dear = Item("a_body", ItemCategory.BodyArmor, 30f, 2);

            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, new List<MarketOffer> { Market(dear, 60), Market(cheap, 40) }, 500));

            Assert.Equal(new List<string> { "z_body" }, BoughtIds(plan));
        }

        [Fact]
        public void Tie_EquallyRankedAndEquallyPriced_LowestItemIdWins()
        {
            var a = Item("a_body", ItemCategory.BodyArmor, 30f, 2);
            var z = Item("z_body", ItemCategory.BodyArmor, 30f, 2);

            var plan = _planner.Plan(Request(
                CombatArchetype.Infantry, new List<MarketOffer> { Market(z, 40), Market(a, 40) }, 500));

            Assert.Equal(new List<string> { "a_body" }, BoughtIds(plan));
        }

        // ---- improvement margin ---------------------------------------------------------------

        [Fact]
        public void Margin_CandidateBelowWornTimesOnePlusMargin_IsNotBought()
        {
            // margin 25 %: 100 x 1.25 = 125 needed; 124 is not enough.
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 100f), 10) },
            };
            var offers = new List<MarketOffer> { Market(Item("new", ItemCategory.BodyArmor, 124f), 10) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, Settings(margin: 0.25), worn: worn));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void Margin_CandidateAtExactlyWornTimesOnePlusMargin_IsBought()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 100f), 10) },
            };
            var offers = new List<MarketOffer> { Market(Item("new", ItemCategory.BodyArmor, 125f), 10) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, Settings(margin: 0.25), worn: worn));

            Assert.Equal(new List<string> { "new" }, BoughtIds(plan));
        }

        [Fact]
        public void Margin_EmptySlotNeedsNoMargin()
        {
            var offers = new List<MarketOffer> { Market(Item("body", ItemCategory.BodyArmor, 1f), 10) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, Settings(margin: 0.50)));

            Assert.Equal(new List<string> { "body" }, BoughtIds(plan));
        }

        [Fact]
        public void Margin_WorseOrEqualItemIsNeverBought()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 50f), 10) },
            };
            var offers = new List<MarketOffer>
            {
                Market(Item("same", ItemCategory.BodyArmor, 50f), 1),
                Market(Item("worse", ItemCategory.BodyArmor, 40f), 1),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, Settings(margin: 0.0), worn: worn));

            Assert.Empty(plan.Purchases);
        }

        // ---- horse ----------------------------------------------------------------------------

        [Fact]
        public void Horse_RidingBelowThreshold_NoFirstHorse()
        {
            var offers = new List<MarketOffer> { Market(Item("horse", ItemCategory.Mount, 20f), 100) };
            var hero = new FakeHeroStats().With(Skills.Riding, 29);

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 1000, hero: hero));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void Horse_RidingAtThreshold_FirstHorseIsBought()
        {
            var offers = new List<MarketOffer> { Market(Item("horse", ItemCategory.Mount, 20f), 100) };
            var hero = new FakeHeroStats().With(Skills.Riding, 30);

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 1000, hero: hero));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Horse }, Steps(plan));
        }

        [Fact]
        public void Horse_HorseArcherAlsoBuysFirstHorse()
        {
            var offers = new List<MarketOffer> { Market(Item("horse", ItemCategory.Mount, 20f), 100) };
            var hero = new FakeHeroStats().With(Skills.Riding, 60);

            var plan = _planner.Plan(Request(CombatArchetype.HorseArcher, offers, 1000, hero: hero));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Horse }, Steps(plan));
        }

        [Theory]
        [InlineData(CombatArchetype.Infantry)]
        [InlineData(CombatArchetype.Bow)]
        [InlineData(CombatArchetype.Crossbow)]
        [InlineData(CombatArchetype.Skirmisher)]
        [InlineData(CombatArchetype.Undefined)]
        public void Horse_UnmountedArchetypes_NeverBuyAHorse(CombatArchetype archetype)
        {
            var offers = new List<MarketOffer> { Market(Item("horse", ItemCategory.Mount, 20f), 100) };
            var hero = new FakeHeroStats().With(Skills.Riding, 200);

            var plan = _planner.Plan(Request(archetype, offers, 10000, hero: hero));

            Assert.DoesNotContain("horse", BoughtIds(plan));
        }

        [Fact]
        public void Horse_BuyHorseIfNoneDisabled_NoFirstHorse()
        {
            var offers = new List<MarketOffer> { Market(Item("horse", ItemCategory.Mount, 20f), 100) };
            var hero = new FakeHeroStats().With(Skills.Riding, 100);
            var settings = Settings();
            settings.BuyHorseIfNone = false;

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 1000, settings, hero));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void Horse_HarnessIsOnlyBoughtWithAMount()
        {
            var offers = new List<MarketOffer> { Market(Item("harness", ItemCategory.MountHarness, 20f), 50) };
            var hero = new FakeHeroStats().With(Skills.Riding, 100);

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 1000, hero: hero));

            Assert.Empty(plan.Purchases);
        }

        [Fact]
        public void Horse_HarnessIsBoughtForAnAlreadyWornMount()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Mount, new WornItem(Item("horse", ItemCategory.Mount, 20f), 100) },
            };
            var offers = new List<MarketOffer> { Market(Item("harness", ItemCategory.MountHarness, 20f), 50) };

            var plan = _planner.Plan(Request(CombatArchetype.Cavalry, offers, 1000, worn: worn));

            Assert.Equal(new List<ShoppingStep> { ShoppingStep.Harness }, Steps(plan));
        }

        // ---- own loot -------------------------------------------------------------------------

        [Fact]
        public void Loot_PreferredOverBetterMarketItemWhenSettingIsOn()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("market_body", ItemCategory.BodyArmor, 30f), 50),
                Loot(Item("loot_body", ItemCategory.BodyArmor, 20f)),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 500));

            Assert.Equal(new List<string> { "loot_body" }, BoughtIds(plan));
            Assert.Equal(0, plan.TotalNetCost);
        }

        [Fact]
        public void Loot_SettingOff_BestItemWinsRegardlessOfSource()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("market_body", ItemCategory.BodyArmor, 30f), 50),
                Loot(Item("loot_body", ItemCategory.BodyArmor, 20f)),
            };
            var settings = Settings();
            settings.UseOwnLootFirst = false;

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 500, settings));

            Assert.Equal(new List<string> { "market_body" }, BoughtIds(plan));
        }

        [Fact]
        public void Loot_BelowMarginIsNotPreferred_MarketItemIsUsed()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Body, new WornItem(Item("old", ItemCategory.BodyArmor, 100f), 10) },
            };
            var offers = new List<MarketOffer>
            {
                Loot(Item("loot_body", ItemCategory.BodyArmor, 101f)),
                Market(Item("market_body", ItemCategory.BodyArmor, 200f), 50),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 500, worn: worn));

            Assert.Equal(new List<string> { "market_body" }, BoughtIds(plan));
        }

        [Fact]
        public void Loot_ZeroBudget_FreeOwnLootCanStillBeEquipped()
        {
            // Assumption: price 0 needs no budget, so a zero allowance does not block own loot.
            var offers = new List<MarketOffer> { Loot(Item("loot_body", ItemCategory.BodyArmor, 20f)) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 0));

            Assert.Equal(new List<string> { "loot_body" }, BoughtIds(plan));
        }

        // ---- determinism ----------------------------------------------------------------------

        [Fact]
        public void Determinism_EqualItems_LowestItemIdWinsRegardlessOfOfferOrder()
        {
            var a = Item("a_body", ItemCategory.BodyArmor, 30f, 2);
            var b = Item("b_body", ItemCategory.BodyArmor, 30f, 2);

            var forward = _planner.Plan(Request(
                CombatArchetype.Infantry, new List<MarketOffer> { Market(a, 40), Market(b, 40) }, 500));
            var reversed = _planner.Plan(Request(
                CombatArchetype.Infantry, new List<MarketOffer> { Market(b, 40), Market(a, 40) }, 500));

            Assert.Equal(new List<string> { "a_body" }, BoughtIds(forward));
            Assert.Equal(BoughtIds(forward), BoughtIds(reversed));
        }

        [Fact]
        public void Determinism_SameInputTwice_YieldsIdenticalPlan()
        {
            var offers = new List<MarketOffer>
            {
                Market(Item("body", ItemCategory.BodyArmor, 30f), 40),
                Market(Item("head", ItemCategory.HeadArmor, 30f), 40),
                Market(Item("leg", ItemCategory.LegArmor, 30f), 40),
            };
            var request = Request(CombatArchetype.Infantry, offers, 100, Settings(share: 0.5));

            var first = _planner.Plan(request);
            var second = _planner.Plan(request);

            Assert.Equal(BoughtIds(first), BoughtIds(second));
            Assert.Equal(Steps(first), Steps(second));
            Assert.Equal(first.TotalNetCost, second.TotalNetCost);
        }

        // ---- edge cases -----------------------------------------------------------------------

        [Fact]
        public void Edge_ZeroBudget_MarketOffersOnly_YieldsEmptyPlan()
        {
            var offers = new List<MarketOffer> { Market(Item("body", ItemCategory.BodyArmor, 30f), 40) };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 0));

            Assert.Empty(plan.Purchases);
            Assert.Equal(0, plan.TotalNetCost);
        }

        [Fact]
        public void Edge_NoOffers_YieldsEmptyPlan()
        {
            var plan = _planner.Plan(Request(CombatArchetype.Infantry, new List<MarketOffer>(), 1000));

            Assert.Empty(plan.Purchases);
            Assert.Equal(0, plan.TotalNetCost);
        }

        [Fact]
        public void Edge_TotalNetCostEqualsSumOfPurchases()
        {
            var worn = new Dictionary<EquipSlot, WornItem>
            {
                { EquipSlot.Head, new WornItem(Item("old_head", ItemCategory.HeadArmor, 5f), 15) },
            };
            var offers = new List<MarketOffer>
            {
                Market(Item("body", ItemCategory.BodyArmor, 30f), 40),
                Market(Item("head", ItemCategory.HeadArmor, 30f), 35),
            };

            var plan = _planner.Plan(Request(CombatArchetype.Infantry, offers, 1000, worn: worn));

            Assert.Equal(2, plan.Purchases.Count);
            Assert.Equal(plan.Purchases.Sum(p => p.NetCost), plan.TotalNetCost);
            Assert.Equal(40 + 35 - 15, plan.TotalNetCost);
        }
    }
}
