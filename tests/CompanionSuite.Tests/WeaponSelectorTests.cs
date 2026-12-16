using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class WeaponSelectorTests
    {
        private readonly WeaponSelector _selector = new WeaponSelector();

        [Fact]
        public void EmptyCandidates_YieldsEmptyResult()
        {
            var result = _selector.SelectWeapons(CombatArchetype.Infantry, new List<ItemView>(), new FakeHeroStats());
            Assert.Empty(result);
        }

        [Fact]
        public void NullCandidates_YieldsEmptyResultWithoutCrashing()
        {
            var result = _selector.SelectWeapons(CombatArchetype.Infantry, null, new FakeHeroStats());
            Assert.Empty(result);
        }

        [Fact]
        public void Result_NeverExceedsFourItems()
        {
            var candidates = new List<ItemView>
            {
                new ItemView("bow", ItemCategory.Bow, 30f, 3, null, 0),
                new ItemView("arrows", ItemCategory.Arrows, 10f, 1, null, 0),
                new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0),
                new ItemView("axe", ItemCategory.OneHandedWeapon, 18f, 2, null, 0),
                new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0),
                new ItemView("mace", ItemCategory.TwoHandedWeapon, 25f, 2, null, 0),
            };

            var result = _selector.SelectWeapons(CombatArchetype.Bow, candidates, new FakeHeroStats());

            Assert.True(result.Count <= 4);
        }

        [Fact]
        public void Bow_GetsBowArrowsAndMeleeSidearm()
        {
            var bow = new ItemView("bow", ItemCategory.Bow, 30f, 3, null, 0);
            var arrows = new ItemView("arrows", ItemCategory.Arrows, 10f, 1, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { bow, arrows, sword };

            var result = _selector.SelectWeapons(CombatArchetype.Bow, candidates, new FakeHeroStats());

            Assert.Contains(bow, result);
            Assert.Contains(arrows, result);
            Assert.Contains(sword, result);
        }

        [Fact]
        public void Bow_WithoutArrows_FallsBackToMelee()
        {
            var bow = new ItemView("bow", ItemCategory.Bow, 30f, 3, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { bow, sword };

            var result = _selector.SelectWeapons(CombatArchetype.Bow, candidates, new FakeHeroStats());

            Assert.DoesNotContain(bow, result);
            Assert.Contains(sword, result);
        }

        [Fact]
        public void Crossbow_GetsCrossbowBoltsAndSidearm()
        {
            var crossbow = new ItemView("xbow", ItemCategory.Crossbow, 30f, 3, null, 0);
            var bolts = new ItemView("bolts", ItemCategory.Bolts, 10f, 1, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { crossbow, bolts, sword };

            var result = _selector.SelectWeapons(CombatArchetype.Crossbow, candidates, new FakeHeroStats());

            Assert.Contains(crossbow, result);
            Assert.Contains(bolts, result);
            Assert.Contains(sword, result);
        }

        [Fact]
        public void Crossbow_WithoutBolts_FallsBackToMelee()
        {
            var crossbow = new ItemView("xbow", ItemCategory.Crossbow, 30f, 3, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { crossbow, sword };

            var result = _selector.SelectWeapons(CombatArchetype.Crossbow, candidates, new FakeHeroStats());

            Assert.DoesNotContain(crossbow, result);
            Assert.Contains(sword, result);
        }

        private static ItemView It(string id, ItemCategory c, float v = 10f)
        {
            return new ItemView(id, c, v, 2, null, 0);
        }

        private IReadOnlyList<ItemView> Pick(CombatArchetype a, params ItemView[] items)
        {
            return _selector.SelectWeapons(a, new List<ItemView>(items), new FakeHeroStats());
        }

        private static void AssertNoRangedOrHorse(IReadOnlyList<ItemView> result)
        {
            Assert.DoesNotContain(result, i => i.Category == ItemCategory.Bow || i.Category == ItemCategory.Crossbow
                || i.Category == ItemCategory.Mount);
        }

        [Fact]
        public void Skirmisher_GetsInfantryKitThenTwoThrownStacks()
        {
            var sword = It("sword", ItemCategory.OneHandedWeapon, 20f);
            var shield = It("shield", ItemCategory.Shield);
            var javelin = It("javelin", ItemCategory.Thrown, 20f);
            var axe = It("throwing_axe", ItemCategory.Thrown, 15f);
            var spare = It("spare", ItemCategory.OneHandedWeapon, 5f);

            var result = Pick(CombatArchetype.Skirmisher, javelin, axe, spare, sword, shield,
                It("bow", ItemCategory.Bow), It("arrows", ItemCategory.Arrows));
            var infantry = Pick(CombatArchetype.Infantry, spare, sword, shield);

            Assert.Equal(infantry[0], result[0]);
            Assert.Equal(sword, result[0]);
            Assert.Equal(shield, result[1]);
            Assert.Equal(javelin, result[2]);
            Assert.Equal(axe, result[3]);
            Assert.Equal(4, result.Count);
            AssertNoRangedOrHorse(result);
        }

        [Fact]
        public void Skirmisher_TwoHandedMain_HasNoShieldAndKeepsBothThrown()
        {
            var halberd = It("two_h", ItemCategory.TwoHandedWeapon, 30f);
            var result = Pick(CombatArchetype.Skirmisher, halberd, It("shield", ItemCategory.Shield),
                It("j1", ItemCategory.Thrown, 20f), It("j2", ItemCategory.Thrown, 15f));

            Assert.Equal(halberd, result[0]);
            Assert.DoesNotContain(result, i => i.Category == ItemCategory.Shield);
            Assert.Equal(3, result.Count);
        }

        [Fact]
        public void Skirmisher_SingleThrownStack_GetsOne()
        {
            var result = Pick(CombatArchetype.Skirmisher, It("sword", ItemCategory.OneHandedWeapon),
                It("shield", ItemCategory.Shield), It("j1", ItemCategory.Thrown));

            Assert.Equal(3, result.Count);
            Assert.Single(result, i => i.Category == ItemCategory.Thrown);
        }

        [Fact]
        public void Skirmisher_WithoutThrown_IsThePlainInfantryKit()
        {
            var items = new[]
            {
                It("sword", ItemCategory.OneHandedWeapon, 20f), It("axe", ItemCategory.OneHandedWeapon, 10f),
                It("shield", ItemCategory.Shield),
            };

            Assert.Equal(Pick(CombatArchetype.Infantry, items), Pick(CombatArchetype.Skirmisher, items));
        }

        [Fact]
        public void MountedSkirmisher_GetsThrownOneHandedAndShield()
        {
            var sword = It("sword", ItemCategory.OneHandedWeapon, 20f);
            var shield = It("shield", ItemCategory.Shield);
            var j1 = It("j1", ItemCategory.Thrown, 20f);
            var j2 = It("j2", ItemCategory.Thrown, 15f);

            var result = Pick(CombatArchetype.MountedSkirmisher, sword, shield, j2, j1, It("horse", ItemCategory.Mount),
                It("bow", ItemCategory.Bow), It("crossbow", ItemCategory.Crossbow));

            Assert.Equal(4, result.Count);
            Assert.Contains(j1, result);
            Assert.Contains(j2, result);
            Assert.Contains(sword, result);
            Assert.Contains(shield, result);
            AssertNoRangedOrHorse(result);
        }

        [Fact]
        public void MountedSkirmisher_FewItems_DegradesGracefully()
        {
            var sword = It("sword", ItemCategory.OneHandedWeapon);
            var j1 = It("j1", ItemCategory.Thrown);
            var shield = It("shield", ItemCategory.Shield);

            var result = Pick(CombatArchetype.MountedSkirmisher, sword, j1, shield);
            Assert.Equal(new[] { j1, sword, shield }, result);

            Assert.Empty(Pick(CombatArchetype.MountedSkirmisher, It("bow", ItemCategory.Bow)));
        }

        private static void AssertNoAmmo(IReadOnlyList<ItemView> result)
        {
            Assert.DoesNotContain(result, i => i.Category == ItemCategory.Arrows || i.Category == ItemCategory.Bolts);
        }

        [Fact]
        public void MountedSkirmisher_WithoutThrown_IsExactlyTheCavalryLoadout()
        {
            var items = new[]
            {
                It("lance", ItemCategory.Polearm, 30f), It("sword", ItemCategory.OneHandedWeapon, 20f),
                It("shield", ItemCategory.Shield), It("bow", ItemCategory.Bow), It("arrows", ItemCategory.Arrows),
                It("crossbow", ItemCategory.Crossbow), It("bolts", ItemCategory.Bolts),
            };

            var result = Pick(CombatArchetype.MountedSkirmisher, items);

            Assert.Equal(Pick(CombatArchetype.Cavalry, items), result);
            Assert.NotEmpty(result);
            AssertNoRangedOrHorse(result);
            AssertNoAmmo(result);
        }

        [Fact]
        public void MountedSkirmisher_ThrownButNoOneHanded_UsesTheCavalrySidearmFallback()
        {
            var j1 = It("j1", ItemCategory.Thrown, 20f);
            var j2 = It("j2", ItemCategory.Thrown, 15f);
            var polearm = It("polearm", ItemCategory.Polearm, 25f);
            var twoHanded = It("two_h", ItemCategory.TwoHandedWeapon, 30f);
            var shield = It("shield", ItemCategory.Shield);

            var result = Pick(CombatArchetype.MountedSkirmisher, j1, j2, polearm, twoHanded, shield,
                It("bow", ItemCategory.Bow), It("arrows", ItemCategory.Arrows), It("crossbow", ItemCategory.Crossbow),
                It("bolts", ItemCategory.Bolts));

            Assert.Equal(new[] { j1, twoHanded, j2, shield }, result);
            AssertNoRangedOrHorse(result);
            AssertNoAmmo(result);
        }

        [Fact]
        public void Skirmisher_ThrownButNoMelee_StillGetsAShield()
        {
            var j1 = It("j1", ItemCategory.Thrown, 20f);
            var j2 = It("j2", ItemCategory.Thrown, 15f);
            var shield = It("shield", ItemCategory.Shield);

            var result = Pick(CombatArchetype.Skirmisher, j1, j2, shield, It("bow", ItemCategory.Bow),
                It("arrows", ItemCategory.Arrows), It("crossbow", ItemCategory.Crossbow), It("bolts", ItemCategory.Bolts));

            Assert.Equal(new[] { shield, j1, j2 }, result);
            AssertNoRangedOrHorse(result);
            AssertNoAmmo(result);
        }

        [Fact]
        public void MountedSkirmisher_ArmorSelectorAddsHorseAndHarness()
        {
            var candidates = new List<ItemView>
            {
                new ItemView("horse", ItemCategory.Mount, 20f, 3, null, 0),
                new ItemView("barding", ItemCategory.MountHarness, 20f, 3, null, 0),
            };

            var result = new ArmorSelector().SelectArmor(CombatArchetype.MountedSkirmisher, candidates, new FakeHeroStats());

            Assert.True(result.ContainsKey(EquipSlot.Mount));
            Assert.True(result.ContainsKey(EquipSlot.MountHarness));
        }

        [Fact]
        public void Infantry_PicksBestMeleeWeaponAndShieldWhenOneHanded()
        {
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 25f, 3, null, 0);
            var shield = new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0);
            var candidates = new List<ItemView> { sword, shield };

            var result = _selector.SelectWeapons(CombatArchetype.Infantry, candidates, new FakeHeroStats());

            Assert.Contains(sword, result);
            Assert.Contains(shield, result);
        }

        [Fact]
        public void Infantry_PrefersSecondBestMeleeWeaponAsBackup()
        {
            var greatsword = new ItemView("greatsword", ItemCategory.TwoHandedWeapon, 30f, 4, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { greatsword, sword };

            var result = _selector.SelectWeapons(CombatArchetype.Infantry, candidates, new FakeHeroStats());

            Assert.Equal(greatsword, result[0]);
            Assert.Contains(sword, result);
        }

        [Fact]
        public void Cavalry_PrefersPolearmOverOneHandedAndAddsShield()
        {
            var lance = new ItemView("lance", ItemCategory.Polearm, 25f, 3, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 40f, 5, null, 0);
            var shield = new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0);
            var candidates = new List<ItemView> { lance, sword, shield };

            var result = _selector.SelectWeapons(CombatArchetype.Cavalry, candidates, new FakeHeroStats());

            Assert.Equal(lance, result[0]);
            Assert.Contains(shield, result);
        }

        [Fact]
        public void Cavalry_AlsoCarriesMeleeSidearmBesidesLanceAndShield()
        {
            // A lance is useless once the charge is over, so a lancer must keep a close-quarters weapon.
            var lance = new ItemView("lance", ItemCategory.Polearm, 25f, 3, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 40f, 5, null, 0);
            var shield = new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0);
            var candidates = new List<ItemView> { lance, sword, shield };

            var result = _selector.SelectWeapons(CombatArchetype.Cavalry, candidates, new FakeHeroStats());

            Assert.Equal(lance, result[0]);
            Assert.Contains(shield, result);
            Assert.Contains(sword, result);
            Assert.True(result.Count <= 4);
        }

        [Fact]
        public void HorseArcher_GetsBowArrowsAndOneHandedSidearm()
        {
            var bow = new ItemView("bow", ItemCategory.Bow, 30f, 3, null, 0);
            var arrows = new ItemView("arrows", ItemCategory.Arrows, 10f, 1, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { bow, arrows, sword };

            var result = _selector.SelectWeapons(CombatArchetype.HorseArcher, candidates, new FakeHeroStats());

            Assert.Contains(bow, result);
            Assert.Contains(arrows, result);
            Assert.Contains(sword, result);
        }

        [Fact]
        public void SkillGate_ExcludesWeaponHeroCannotUse()
        {
            var tooHard = new ItemView("greatsword", ItemCategory.TwoHandedWeapon, 40f, 5, Skills.TwoHanded, 150);
            var usable = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, Skills.OneHanded, 30);
            var candidates = new List<ItemView> { tooHard, usable };
            var hero = new FakeHeroStats().With(Skills.OneHanded, 50).With(Skills.TwoHanded, 50);

            var result = _selector.SelectWeapons(CombatArchetype.Infantry, candidates, hero);

            Assert.DoesNotContain(tooHard, result);
            Assert.Contains(usable, result);
        }

        [Fact]
        public void NoDuplicateItemsInResult()
        {
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var candidates = new List<ItemView> { sword };

            var result = _selector.SelectWeapons(CombatArchetype.Infantry, candidates, new FakeHeroStats());

            Assert.Equal(result.Count, result.Select(item => item.ItemId).Distinct().Count());
        }

        [Fact]
        public void Determinism_SameInputYieldsSameOutput()
        {
            var candidates = new List<ItemView>
            {
                new ItemView("bow", ItemCategory.Bow, 30f, 3, null, 0),
                new ItemView("arrows", ItemCategory.Arrows, 10f, 1, null, 0),
                new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0),
                new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0),
            };
            var hero = new FakeHeroStats();

            var first = _selector.SelectWeapons(CombatArchetype.Bow, candidates, hero);
            var second = _selector.SelectWeapons(CombatArchetype.Bow, candidates, hero);

            Assert.Equal(first, second);
        }

        [Fact]
        public void Undefined_PicksBestUsableMeleeWeapon()
        {
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var result = _selector.SelectWeapons(CombatArchetype.Undefined, new List<ItemView> { sword }, new FakeHeroStats());

            Assert.Contains(sword, result);
        }
    }
}
