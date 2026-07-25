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

        [Fact]
        public void Skirmisher_GetsThrownSidearmAndShield()
        {
            var javelin = new ItemView("javelin", ItemCategory.Thrown, 20f, 2, null, 0);
            var throwingAxe = new ItemView("throwing_axe", ItemCategory.Thrown, 15f, 1, null, 0);
            var sword = new ItemView("sword", ItemCategory.OneHandedWeapon, 20f, 2, null, 0);
            var shield = new ItemView("shield", ItemCategory.Shield, 15f, 2, null, 0);
            var candidates = new List<ItemView> { javelin, throwingAxe, sword, shield };

            var result = _selector.SelectWeapons(CombatArchetype.Skirmisher, candidates, new FakeHeroStats());

            Assert.Contains(javelin, result);
            Assert.Contains(throwingAxe, result);
            Assert.Contains(sword, result);
            Assert.Contains(shield, result);
            Assert.Equal(4, result.Count);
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
