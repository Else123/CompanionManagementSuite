using CompanionSuite.Core;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class ArchetypeHysteresisTests
    {
        private readonly CombatArchetypeAdvisor _advisor = new CombatArchetypeAdvisor();

        [Fact]
        public void NoHistory_GivesThePlainSuggestion()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 101);

            Assert.Equal(_advisor.Suggest(stats).Archetype, _advisor.Suggest(stats, CombatArchetype.Undefined).Archetype);
            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats).Archetype);
        }

        [Fact]
        public void WithinMargin_KeepsTheCurrentRole()
        {
            // Plain suggestion is Infantry (101 > 100), but only by 1 point.
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 101);

            ArchetypeSuggestion result = _advisor.Suggest(stats, CombatArchetype.Bow);

            Assert.Equal(CombatArchetype.Bow, result.Archetype);
        }

        [Fact]
        public void ExactlyAtMargin_Switches()
        {
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 100 + margin);

            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats, CombatArchetype.Bow).Archetype);
        }

        [Fact]
        public void JustBelowMargin_Stays()
        {
            int margin = CombatArchetypeAdvisor.SwitchMargin;
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 100 + margin - 1);

            Assert.Equal(CombatArchetype.Bow, _advisor.Suggest(stats, CombatArchetype.Bow).Archetype);
        }

        [Fact]
        public void BeyondMargin_Switches()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 160);

            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats, CombatArchetype.Bow).Archetype);
        }

        [Fact]
        public void RidingHoveringAroundTheFloor_DoesNotFlipBetweenInfantryAndCavalry()
        {
            // Mounted by the plain rule (Riding 52 >= 50, > Athletics 20), but current is Infantry: needs 65.
            var stats = new FakeHeroStats().With(Skills.OneHanded, 120).With(Skills.Riding, 52).With(Skills.Athletics, 20);
            Assert.Equal(CombatArchetype.Cavalry, _advisor.Suggest(stats).Archetype);
            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(stats, CombatArchetype.Infantry).Archetype);

            // And a cavalry hero dipping just under the floor stays mounted.
            var dipped = new FakeHeroStats().With(Skills.OneHanded, 120).With(Skills.Riding, 48).With(Skills.Athletics, 20);
            Assert.Equal(CombatArchetype.Infantry, _advisor.Suggest(dipped).Archetype);
            Assert.Equal(CombatArchetype.Cavalry, _advisor.Suggest(dipped, CombatArchetype.Cavalry).Archetype);
        }

        [Fact]
        public void ClearlyMounted_SwitchesFromInfantryToCavalry()
        {
            var stats = new FakeHeroStats().With(Skills.OneHanded, 120).With(Skills.Riding, 90).With(Skills.Athletics, 20);

            Assert.Equal(CombatArchetype.Cavalry, _advisor.Suggest(stats, CombatArchetype.Infantry).Archetype);
        }

        [Fact]
        public void NoWeaponSkills_StaysUndefinedWhateverTheHistory()
        {
            Assert.Equal(CombatArchetype.Undefined, _advisor.Suggest(new FakeHeroStats(), CombatArchetype.Bow).Archetype);
        }

        [Fact]
        public void PinnedArchetype_IsNeverChangedByASuggestion()
        {
            var stats = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 300);
            var profile = new CompanionProfile();
            profile.SetManualArchetype(CombatArchetype.Bow);

            profile.ApplySuggestedArchetype(_advisor.Suggest(stats, profile.Archetype).Archetype);

            Assert.Equal(CombatArchetype.Bow, profile.Archetype);
            Assert.Equal(ValueSource.ManualOverride, profile.ArchetypeSource);
        }

        [Fact]
        public void AppliedSuggestion_FeedsTheNextRound()
        {
            var profile = new CompanionProfile();
            var day1 = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 90);
            profile.ApplySuggestedArchetype(_advisor.Suggest(day1, profile.Archetype).Archetype);
            Assert.Equal(CombatArchetype.Bow, profile.Archetype);

            var day2 = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 105);
            profile.ApplySuggestedArchetype(_advisor.Suggest(day2, profile.Archetype).Archetype);
            Assert.Equal(CombatArchetype.Bow, profile.Archetype);

            var day3 = new FakeHeroStats().With(Skills.Bow, 100).With(Skills.OneHanded, 120);
            profile.ApplySuggestedArchetype(_advisor.Suggest(day3, profile.Archetype).Archetype);
            Assert.Equal(CombatArchetype.Infantry, profile.Archetype);
        }
    }
}
