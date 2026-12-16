using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using CompanionSuite.Lords;
using Xunit;

namespace CompanionSuite.Tests
{
    public class EquipmentSetScorerTests
    {
        private readonly EquipmentSetScorer _scorer = new EquipmentSetScorer();

        private static List<ItemCategory> Set(params ItemCategory[] categories)
        {
            return new List<ItemCategory>(categories);
        }

        [Fact]
        public void EmptySet_ScoresZero()
        {
            Assert.Equal(0, _scorer.Score(CombatArchetype.Infantry, Set()));
            Assert.Equal(0, _scorer.Score(CombatArchetype.Infantry, null));
        }

        [Fact]
        public void UndefinedArchetype_ScoresZero()
        {
            Assert.Equal(0, _scorer.Score(CombatArchetype.Undefined, Set(ItemCategory.OneHandedWeapon)));
        }

        [Fact]
        public void ArcherSetWithoutBow_ScoresZero()
        {
            // A mismatched random set must never beat a real fit.
            Assert.Equal(0, _scorer.Score(CombatArchetype.Bow, Set(ItemCategory.OneHandedWeapon, ItemCategory.Shield)));
        }

        [Fact]
        public void BowWithArrows_BeatsBowWithout()
        {
            int withAmmo = _scorer.Score(CombatArchetype.Bow, Set(ItemCategory.Bow, ItemCategory.Arrows));
            int withoutAmmo = _scorer.Score(CombatArchetype.Bow, Set(ItemCategory.Bow));
            Assert.True(withAmmo > withoutAmmo);
        }

        [Fact]
        public void HorseArcher_RequiresAMount()
        {
            int mounted = _scorer.Score(CombatArchetype.HorseArcher, Set(ItemCategory.Bow, ItemCategory.Arrows, ItemCategory.Mount));
            int onFoot = _scorer.Score(CombatArchetype.HorseArcher, Set(ItemCategory.Bow, ItemCategory.Arrows));
            Assert.True(mounted > onFoot);
        }

        [Fact]
        public void Cavalry_WithoutMount_ScoresZero()
        {
            Assert.Equal(0, _scorer.Score(CombatArchetype.Cavalry, Set(ItemCategory.Polearm, ItemCategory.Shield)));
        }

        [Fact]
        public void Cavalry_PrefersLanceOverPlainSword()
        {
            int lance = _scorer.Score(CombatArchetype.Cavalry, Set(ItemCategory.Mount, ItemCategory.Polearm));
            int sword = _scorer.Score(CombatArchetype.Cavalry, Set(ItemCategory.Mount, ItemCategory.OneHandedWeapon));
            Assert.True(lance > sword);
        }

        [Fact]
        public void MountedSkirmisher_NeedsThrowingAndRewardsMount()
        {
            Assert.Equal(0, _scorer.Score(CombatArchetype.MountedSkirmisher, Set(ItemCategory.Mount)));
            Assert.True(_scorer.Score(CombatArchetype.MountedSkirmisher, Set(ItemCategory.Thrown, ItemCategory.Mount))
                > _scorer.Score(CombatArchetype.MountedSkirmisher, Set(ItemCategory.Thrown)));
        }

        [Fact]
        public void Skirmisher_NeedsThrowingWeapons()
        {
            Assert.Equal(0, _scorer.Score(CombatArchetype.Skirmisher, Set(ItemCategory.OneHandedWeapon)));
            Assert.True(_scorer.Score(CombatArchetype.Skirmisher, Set(ItemCategory.Thrown)) > 0);
        }

        [Fact]
        public void Crossbow_NeedsBolts_NotArrows()
        {
            int withBolts = _scorer.Score(CombatArchetype.Crossbow, Set(ItemCategory.Crossbow, ItemCategory.Bolts));
            int withArrows = _scorer.Score(CombatArchetype.Crossbow, Set(ItemCategory.Crossbow, ItemCategory.Arrows));
            Assert.True(withBolts > withArrows);
        }

        [Fact]
        public void Infantry_PrefersSwordAndShield()
        {
            int swordShield = _scorer.Score(CombatArchetype.Infantry, Set(ItemCategory.OneHandedWeapon, ItemCategory.Shield));
            int polearmOnly = _scorer.Score(CombatArchetype.Infantry, Set(ItemCategory.Polearm));
            Assert.True(swordShield > polearmOnly);
        }
    }
}
