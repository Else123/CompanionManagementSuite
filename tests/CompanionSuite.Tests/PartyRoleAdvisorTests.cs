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

        private static RoleCandidate WithPerks(string id, (PartySupportRole role, int perks)[] perks, params (string skill, int value)[] skills)
        {
            var stats = new FakeHeroStats();
            foreach ((string skill, int value) in skills)
            {
                stats.With(skill, value);
            }

            var dict = new Dictionary<PartySupportRole, int>();
            foreach ((PartySupportRole role, int count) in perks)
            {
                dict[role] = count;
            }

            return new RoleCandidate(id, stats, dict);
        }

        [Fact]
        public void Optimum_BeatsGreedy_UnderTheCap()
        {
            // Greedy would give "a" Scout (100) and leave Surgeon empty because "a" is capped and "b" cannot
            // heal: total 100. The optimum is a=Surgeon 99 + b=Scout 98 = 197.
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Scouting, 100), (Skills.Medicine, 99)),
                Candidate("b", (Skills.Scouting, 98)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Equal("a", HolderOf(result, PartySupportRole.Surgeon));
            Assert.Equal("b", HolderOf(result, PartySupportRole.Scout));
            Assert.Equal(197, result.Sum(x => x.Score));
        }

        [Fact]
        public void PerkCount_BreaksTiesInSkill()
        {
            var candidates = new List<RoleCandidate>
            {
                WithPerks("a", new[] { (PartySupportRole.Scout, 0) }, (Skills.Scouting, 100)),
                WithPerks("b", new[] { (PartySupportRole.Scout, 2) }, (Skills.Scouting, 100)),
            };

            var result = _advisor.Assign(candidates, 1);

            Assert.Equal("b", HolderOf(result, PartySupportRole.Scout));
            Assert.Equal(2, result[0].PerkCount);
            Assert.Equal("Scouting 100, 2 perk(s)", result[0].Reason);
        }

        [Fact]
        public void SkillBeatsPerks()
        {
            var candidates = new List<RoleCandidate>
            {
                WithPerks("a", new[] { (PartySupportRole.Scout, 0) }, (Skills.Scouting, 101)),
                WithPerks("b", new[] { (PartySupportRole.Scout, 5) }, (Skills.Scouting, 100)),
            };

            Assert.Equal("a", HolderOf(_advisor.Assign(candidates, 1), PartySupportRole.Scout));
        }

        [Fact]
        public void ThirtyHeroes_RunFast()
        {
            var candidates = new List<RoleCandidate>();
            for (int i = 0; i < 30; i++)
            {
                candidates.Add(Candidate("h" + i.ToString("D2"),
                    (Skills.Scouting, 10 + i), (Skills.Steward, 40 - i), (Skills.Engineering, 5 + i * 2), (Skills.Medicine, 1 + i)));
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = _advisor.Assign(candidates, 2);
            watch.Stop();

            Assert.Equal(4, result.Count);
            Assert.True(watch.ElapsedMilliseconds < 100, "took " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
