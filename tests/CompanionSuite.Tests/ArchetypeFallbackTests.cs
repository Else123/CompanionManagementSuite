using CompanionSuite.Core;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class ArchetypeFallbackTests
    {
        private static ArchetypeSuggestion Undefined()
        {
            return new ArchetypeSuggestion(CombatArchetype.Undefined, "no weapon skills");
        }

        [Fact]
        public void RealSuggestionIsKept()
        {
            var suggestion = new ArchetypeSuggestion(CombatArchetype.Bow, "Bow 120");

            ArchetypeSuggestion result = ArchetypeFallback.Resolve(suggestion, new FakeHeroStats());

            Assert.Equal(CombatArchetype.Bow, result.Archetype);
            Assert.Equal("Bow 120", result.Reason);
        }

        [Fact]
        public void NoSkillsFallsBackToInfantry()
        {
            ArchetypeSuggestion result = ArchetypeFallback.Resolve(Undefined(), new FakeHeroStats());

            Assert.Equal(CombatArchetype.Infantry, result.Archetype);
        }

        [Fact]
        public void ClearRiderFallsBackToCavalry()
        {
            var stats = new FakeHeroStats().With(Skills.Riding, 80).With(Skills.Athletics, 10);

            Assert.Equal(CombatArchetype.Cavalry, ArchetypeFallback.Resolve(Undefined(), stats).Archetype);
        }

        [Fact]
        public void LowRidingOrBetterAthleticsStaysInfantry()
        {
            var lowRiding = new FakeHeroStats().With(Skills.Riding, 49);
            var athlete = new FakeHeroStats().With(Skills.Riding, 80).With(Skills.Athletics, 90);

            Assert.Equal(CombatArchetype.Infantry, ArchetypeFallback.Resolve(Undefined(), lowRiding).Archetype);
            Assert.Equal(CombatArchetype.Infantry, ArchetypeFallback.Resolve(Undefined(), athlete).Archetype);
        }

        [Fact]
        public void FallbackAgreesWithAdvisorForUnskilledHero()
        {
            var stats = new FakeHeroStats();
            ArchetypeSuggestion raw = new CombatArchetypeAdvisor().Suggest(stats);

            Assert.Equal(CombatArchetype.Undefined, raw.Archetype);
            Assert.NotEqual(CombatArchetype.Undefined, ArchetypeFallback.Resolve(raw, stats).Archetype);
        }
    }
}
