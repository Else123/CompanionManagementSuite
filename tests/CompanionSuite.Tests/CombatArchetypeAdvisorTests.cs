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
        public void DominantThrowing_Mounted_YieldsMountedSkirmisher()
        {
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, 150).With(Skills.Athletics, 80);
            ArchetypeSuggestion s = _advisor.Suggest(stats);

            Assert.Equal(CombatArchetype.MountedSkirmisher, s.Archetype);
            Assert.Equal(Skills.Throwing, s.SkillId);
            Assert.Equal(120, s.SkillValue);
            Assert.True(s.Mounted);
            Assert.False(s.Kept);
        }

        [Fact]
        public void DominantThrowing_NotMounted_StaysSkirmisher()
        {
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.Riding, 40).With(Skills.Athletics, 90);
            ArchetypeSuggestion s = _advisor.Suggest(stats);

            Assert.Equal(CombatArchetype.Skirmisher, s.Archetype);
            Assert.False(s.Mounted);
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

        [Fact]
        public void Suggestion_Plain_CarriesStructuredFields()
        {
            var stats = new FakeHeroStats().With(Skills.OneHanded, 96).With(Skills.Riding, 10).With(Skills.Athletics, 40);

            ArchetypeSuggestion result = _advisor.Suggest(stats);

            Assert.Equal(Skills.OneHanded, result.SkillId);
            Assert.Equal(96, result.SkillValue);
            Assert.False(result.Mounted);
            Assert.False(result.Kept);
        }

        [Fact]
        public void Suggestion_Mounted_CarriesStructuredFields()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 180).With(Skills.Riding, 150).With(Skills.Athletics, 80);

            ArchetypeSuggestion result = _advisor.Suggest(stats);

            Assert.Equal(CombatArchetype.HorseArcher, result.Archetype);
            Assert.Equal(Skills.Bow, result.SkillId);
            Assert.Equal(180, result.SkillValue);
            Assert.True(result.Mounted);
            Assert.False(result.Kept);
        }

        [Fact]
        public void Suggestion_KeptByHysteresis_IsFlagged()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 101);

            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.Bow);

            Assert.Equal(CombatArchetype.Bow, result.Archetype);
            Assert.True(result.Kept);
            Assert.Equal(Skills.Bow, result.SkillId);
            Assert.Equal(100, result.SkillValue);
        }

        [Fact]
        public void Suggestion_SwitchingWithoutHysteresis_IsNotKept()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 101);

            Assert.False(_advisor.Suggest(stats, CombatArchetype.Infantry).Kept);
        }

        [Fact]
        public void Suggestion_RoleChangedDespiteHysteresis_IsNotKept()
        {
            // Current Infantry, plain HorseArcher (Bow, mounted); the margin check drops Riding, so the result is Bow:
            // neither the plain suggestion nor the current role.
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Bow, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, CombatArchetypeAdvisor.MinimumRidingForMounted + margin - 1).With(Skills.Athletics, 0);

            ArchetypeSuggestion plain = _advisor.Suggest(stats);
            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.Infantry);

            Assert.Equal(CombatArchetype.HorseArcher, plain.Archetype);
            Assert.NotEqual(CombatArchetype.Infantry, result.Archetype);
            Assert.NotEqual(plain.Archetype, result.Archetype);
            Assert.False(result.Kept);
        }

        [Fact]
        public void Skirmisher_BarelyMountedSuggestion_StaysSkirmisherByHysteresis()
        {
            // Plain suggestion is MountedSkirmisher, but riding is below Minimum + margin: an on-foot hero keeps the foot role.
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, CombatArchetypeAdvisor.MinimumRidingForMounted + margin - 1).With(Skills.Athletics, 0);

            ArchetypeSuggestion plain = _advisor.Suggest(stats);
            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.Skirmisher);

            Assert.Equal(CombatArchetype.MountedSkirmisher, plain.Archetype);
            Assert.Equal(CombatArchetype.Skirmisher, result.Archetype);
            Assert.True(result.Kept);
        }

        [Fact]
        public void Skirmisher_ClearlyMountedSuggestion_SwitchesToMountedSkirmisher()
        {
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, CombatArchetypeAdvisor.MinimumRidingForMounted + margin).With(Skills.Athletics, 0);

            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.Skirmisher);

            Assert.Equal(CombatArchetype.MountedSkirmisher, result.Archetype);
            Assert.False(result.Kept);
        }

        [Fact]
        public void MountedSkirmisher_RidingSlightlyBelowMinimum_StaysMountedByHysteresis()
        {
            // Plain suggestion is Skirmisher (riding below the minimum), but a mounted hero keeps the role within the margin.
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, CombatArchetypeAdvisor.MinimumRidingForMounted - margin).With(Skills.Athletics, 0);

            ArchetypeSuggestion plain = _advisor.Suggest(stats);
            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.MountedSkirmisher);

            Assert.Equal(CombatArchetype.Skirmisher, plain.Archetype);
            Assert.Equal(CombatArchetype.MountedSkirmisher, result.Archetype);
            Assert.True(result.Kept);
        }

        [Fact]
        public void MountedSkirmisher_RidingFarBelowMinimum_SwitchesToSkirmisher()
        {
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Throwing, 120).With(Skills.OneHanded, 100)
                .With(Skills.Riding, CombatArchetypeAdvisor.MinimumRidingForMounted - margin - 1).With(Skills.Athletics, 0);

            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.MountedSkirmisher);

            Assert.Equal(CombatArchetype.Skirmisher, result.Archetype);
            Assert.False(result.Kept);
        }

        [Fact]
        public void Suggestion_NoWeaponSkills_HasNoSkill()
        {
            ArchetypeSuggestion result = _advisor.Suggest(new FakeHeroStats());

            Assert.Equal(CombatArchetype.Undefined, result.Archetype);
            Assert.Null(result.SkillId);
            Assert.Equal(0, result.SkillValue);
            Assert.False(result.Mounted);
            Assert.False(result.Kept);
        }
    }
}
