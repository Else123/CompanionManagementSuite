using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PartyRoleAdvisorTests
    {
        private readonly PartyRoleAdvisor _advisor = new PartyRoleAdvisor();

        private static RoleCandidate Candidate(string id, params (string skill, int value)[] skills)
        {
            var stats = new FakeHeroStats();
            foreach ((string skill, int value) in skills)
            {
                stats.With(skill, value);
            }

            return new RoleCandidate(id, stats);
        }

        private static string HolderOf(IReadOnlyList<RoleAssignment> result, PartySupportRole role)
        {
            return result.FirstOrDefault(a => a.Role == role)?.HeroId;
        }

        [Fact]
        public void NoCandidates_AssignsNothing()
        {
            Assert.Empty(_advisor.Assign(new List<RoleCandidate>(), 1));
        }

        [Fact]
        public void EachRoleGoesToItsStrongestSpecialist()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("scout", (Skills.Scouting, 200)),
                Candidate("steward", (Skills.Steward, 180)),
                Candidate("engineer", (Skills.Engineering, 160)),
                Candidate("medic", (Skills.Medicine, 140)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Equal("scout", HolderOf(result, PartySupportRole.Scout));
            Assert.Equal("steward", HolderOf(result, PartySupportRole.Quartermaster));
            Assert.Equal("engineer", HolderOf(result, PartySupportRole.Engineer));
            Assert.Equal("medic", HolderOf(result, PartySupportRole.Surgeon));
        }

        [Fact]
        public void HeroWithNoRelevantSkill_IsNeverAssigned()
        {
            // An empty role is no worse than a holder contributing nothing.
            var candidates = new List<RoleCandidate> { Candidate("useless") };

            Assert.Empty(_advisor.Assign(candidates, 1));
        }

        [Fact]
        public void RoleCapPerHero_IsRespected()
        {
            // One hero is best at everything, but the cap applies to every hero alike: with a cap of
            // one and two heroes, only two roles can be filled at all.
            var candidates = new List<RoleCandidate>
            {
                Candidate("allrounder",
                    (Skills.Scouting, 200), (Skills.Steward, 200),
                    (Skills.Engineering, 200), (Skills.Medicine, 200)),
                Candidate("backup",
                    (Skills.Scouting, 50), (Skills.Steward, 50),
                    (Skills.Engineering, 50), (Skills.Medicine, 50)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Equal(2, result.Count);
            Assert.Equal(1, result.Count(a => a.HeroId == "allrounder"));
            Assert.Equal(1, result.Count(a => a.HeroId == "backup"));

            // The all-rounder takes the role sorted first among equal top scores, and no hero is
            // assigned twice.
            Assert.Equal(result.Select(a => a.HeroId).Distinct().Count(), result.Count);
        }

        [Fact]
        public void RolesHeldOutsideTheManagedSet_ConsumeTheCap()
        {
            // The hero already holds a War Sails role (first mate or navigator). With a cap of one,
            // giving them a managed role too would make vanilla silently drop the naval one, so they
            // must be passed over in favour of the weaker candidate.
            var candidates = new List<RoleCandidate>
            {
                Candidate("navigator", (Skills.Scouting, 200)),
                Candidate("spare", (Skills.Scouting, 60)),
            };
            var held = new Dictionary<string, int> { { "navigator", 1 } };

            var result = _advisor.Assign(candidates, 1, held);

            Assert.Equal("spare", HolderOf(result, PartySupportRole.Scout));
            Assert.DoesNotContain(result, a => a.HeroId == "navigator");
        }

        [Fact]
        public void HigherCap_StillAllowsAHeroWithAnUnmanagedRole()
        {
            var candidates = new List<RoleCandidate> { Candidate("navigator", (Skills.Scouting, 200)) };
            var held = new Dictionary<string, int> { { "navigator", 1 } };

            var result = _advisor.Assign(candidates, 2, held);

            Assert.Equal("navigator", HolderOf(result, PartySupportRole.Scout));
        }

        [Fact]
        public void EnoughHeroes_FillEveryRoleEvenUnderACapOfOne()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Scouting, 100)),
                Candidate("b", (Skills.Steward, 100)),
                Candidate("c", (Skills.Engineering, 100)),
                Candidate("d", (Skills.Medicine, 100)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Equal(4, result.Count);
        }

        [Fact]
        public void HigherCap_LetsOneHeroHoldSeveralRoles()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("allrounder",
                    (Skills.Scouting, 200), (Skills.Steward, 200),
                    (Skills.Engineering, 200), (Skills.Medicine, 200)),
            };

            var result = _advisor.Assign(candidates, 2);

            Assert.Equal(2, result.Count);
            Assert.All(result, a => Assert.Equal("allrounder", a.HeroId));
        }

        [Fact]
        public void StrongestOverallPairWins_WhenTwoHeroesCompeteForOneRole()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Scouting, 100), (Skills.Medicine, 90)),
                Candidate("b", (Skills.Scouting, 120)),
            };

            var result = _advisor.Assign(candidates, 1);

            // b is the better scout; a is pushed to the role they still contribute to.
            Assert.Equal("b", HolderOf(result, PartySupportRole.Scout));
            Assert.Equal("a", HolderOf(result, PartySupportRole.Surgeon));
        }

        [Fact]
        public void EachRoleHasAtMostOneHolder()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Scouting, 100)),
                Candidate("b", (Skills.Scouting, 90)),
                Candidate("c", (Skills.Scouting, 80)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Single(result);
            Assert.Equal("a", HolderOf(result, PartySupportRole.Scout));
        }

        [Fact]
        public void AssignmentIsDeterministic_OnTiedScores()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("zeta", (Skills.Scouting, 100)),
                Candidate("alpha", (Skills.Scouting, 100)),
            };

            var first = _advisor.Assign(candidates, 1);
            var second = _advisor.Assign(candidates, 1);

            Assert.Equal(HolderOf(first, PartySupportRole.Scout), HolderOf(second, PartySupportRole.Scout));
            Assert.Equal("alpha", HolderOf(first, PartySupportRole.Scout));
        }

        [Fact]
        public void ReasonNamesTheDecidingSkill()
        {
            var candidates = new List<RoleCandidate> { Candidate("scout", (Skills.Scouting, 175)) };

            var result = _advisor.Assign(candidates, 1);

            Assert.Contains("Scouting 175", result[0].Reason);
        }

        [Fact]
        public void LockedRole_IsNeverProposed_OthersStillAre()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("scout", (Skills.Scouting, 200)),
                Candidate("steward", (Skills.Steward, 180)),
            };
            var locked = new HashSet<PartySupportRole> { PartySupportRole.Quartermaster };

            var result = _advisor.Assign(candidates, 1, null, locked);

            Assert.Equal("scout", HolderOf(result, PartySupportRole.Scout));
            Assert.Null(HolderOf(result, PartySupportRole.Quartermaster));
        }

        [Fact]
        public void NoLockedRoles_BehavesAsBefore()
        {
            var candidates = new List<RoleCandidate> { Candidate("steward", (Skills.Steward, 180)) };

            var result = _advisor.Assign(candidates, 1, null, new HashSet<PartySupportRole>());

            Assert.Equal("steward", HolderOf(result, PartySupportRole.Quartermaster));
        }
    }
}
