using CompanionSuite.Core;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class CombatArchetypeAdvisorTests
    {
        private readonly CombatArchetypeAdvisor _advisor = new CombatArchetypeAdvisor();

        [Fact]
        public void NoWeaponSkills_YieldsUndefined()
        {
            var stats = new FakeHeroStats().With(Skills.Riding, 100).With(Skills.Athletics, 50);
            Assert.Equal(CombatArchetype.Undefined, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantBow_OnFoot_YieldsBow()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 180).With(Skills.OneHanded, 60)
                .With(Skills.Riding, 40).With(Skills.Athletics, 90);
            Assert.Equal(CombatArchetype.Bow, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantBow_Mounted_YieldsHorseArcher()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 180)
                .With(Skills.Riding, 150).With(Skills.Athletics, 80);
            Assert.Equal(CombatArchetype.HorseArcher, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantCrossbow_YieldsCrossbow()
        {
            var stats = new FakeHeroStats().With(Skills.Crossbow, 140).With(Skills.Bow, 90);
            Assert.Equal(CombatArchetype.Crossbow, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantThrowing_YieldsSkirmisher()
        {
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100);
            Assert.Equal(CombatArchetype.Skirmisher, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantMelee_OnFoot_YieldsInfantry()
        {
            var stats = new FakeHeroStats().With(Skills.Polearm, 160)
                .With(Skills.Riding, 50).With(Skills.Athletics, 120);
            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void DominantMelee_Mounted_YieldsCavalry()
        {
            var stats = new FakeHeroStats().With(Skills.OneHanded, 160)
                .With(Skills.Riding, 150).With(Skills.Athletics, 70);
            Assert.Equal(CombatArchetype.Cavalry, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void TrivialRidingSkill_DoesNotCountAsMounted()
        {
            // A raw recruit with Riding 15 and Athletics 0 is not cavalry - comparing two near-zero
            // values says nothing about how the hero fights.
            var stats = new FakeHeroStats().With(Skills.OneHanded, 90)
                .With(Skills.Riding, 15).With(Skills.Athletics, 0);

            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void TrivialRidingSkill_KeepsArcherOnFoot()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 120)
                .With(Skills.Riding, 20).With(Skills.Athletics, 5);

            Assert.Equal(CombatArchetype.Bow, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void Suggestion_ExplainsDominantSkillInReason()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 180);
            Assert.Contains("Bow 180", _advisor.Suggest(stats).Reason);
        }
    }
}
