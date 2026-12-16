using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Development;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class DevelopmentAdvisorTests
    {
        private readonly DevelopmentAdvisor _advisor = new DevelopmentAdvisor();

        [Fact]
        public void UndefinedArchetype_HasNoFocusTarget()
        {
            Assert.Null(_advisor.NextFocusSkill(CombatArchetype.Undefined, new Dictionary<string, int>(), 5));
        }

        [Fact]
        public void FreshHero_InvestsInThePrimarySkillFirst()
        {
            Assert.Equal(Skills.Bow, _advisor.NextFocusSkill(CombatArchetype.Bow, new Dictionary<string, int>(), 5));
        }

        [Fact]
        public void CappedPrimary_MovesToTheNextSkill()
        {
            var focus = new Dictionary<string, int> { { Skills.Bow, 5 } };
            Assert.Equal(Skills.Athletics, _advisor.NextFocusSkill(CombatArchetype.Bow, focus, 5));
        }

        [Fact]
        public void EverythingCapped_YieldsNoTarget()
        {
            var focus = new Dictionary<string, int>
            {
                { Skills.Bow, 5 }, { Skills.Athletics, 5 }, { Skills.OneHanded, 5 },
            };

            Assert.Null(_advisor.NextFocusSkill(CombatArchetype.Bow, focus, 5));
        }

        [Fact]
        public void MountedSkirmisher_DevelopsThrowingRidingOneHanded()
        {
            Assert.Equal(
                new[] { Skills.Throwing, Skills.Riding, Skills.OneHanded },
                ArchetypeSkills.For(CombatArchetype.MountedSkirmisher));
        }

        [Fact]
        public void PartiallyInvestedPrimary_KeepsGettingPoints()
        {
            // Specialise before spreading: the primary is topped up before the secondary starts.
            var focus = new Dictionary<string, int> { { Skills.Throwing, 3 } };
            Assert.Equal(Skills.Throwing, _advisor.NextFocusSkill(CombatArchetype.Skirmisher, focus, 5));
        }

        [Fact]
        public void NullFocusMap_IsTreatedAsNothingInvested()
        {
            Assert.Equal(Skills.Riding, _advisor.NextFocusSkill(CombatArchetype.Cavalry, null, 5));
        }

        [Fact]
        public void MountedArchetypes_PrioritiseRiding()
        {
            Assert.Equal(Skills.Riding, _advisor.PrimarySkill(CombatArchetype.HorseArcher));
            Assert.Equal(Skills.Riding, _advisor.PrimarySkill(CombatArchetype.Cavalry));
        }

        [Fact]
        public void PrimarySkill_MatchesTheArchetype()
        {
            Assert.Equal(Skills.OneHanded, _advisor.PrimarySkill(CombatArchetype.Infantry));
            Assert.Equal(Skills.Crossbow, _advisor.PrimarySkill(CombatArchetype.Crossbow));
            Assert.Null(_advisor.PrimarySkill(CombatArchetype.Undefined));
        }
    }
}
