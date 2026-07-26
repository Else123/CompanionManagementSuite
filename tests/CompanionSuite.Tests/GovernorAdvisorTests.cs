using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Assignments;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class GovernorAdvisorTests
    {
        private readonly GovernorAdvisor _advisor = new GovernorAdvisor();

        private static RoleCandidate Candidate(string id, params (string skill, int value)[] skills)
        {
            var stats = new FakeHeroStats();
            foreach ((string skill, int value) in skills)
            {
                stats.With(skill, value);
            }

            return new RoleCandidate(id, stats);
        }

        [Fact]
        public void NoCandidates_AssignsNobody()
        {
            Assert.Empty(_advisor.Assign(new[] { "town1" }, new List<RoleCandidate>()));
        }

        [Fact]
        public void HeroWithoutAdministrativeSkills_IsNeverProposed()
        {
            // A great warrior is not automatically a great governor.
            var candidates = new List<RoleCandidate> { Candidate("warrior", (Skills.OneHanded, 250)) };
            Assert.Empty(_advisor.Assign(new[] { "town1" }, candidates));
        }

        [Fact]
        public void StewardWeighsHeaviest()
        {
            var steward = Candidate("steward", (Skills.Steward, 100));
            var charmer = Candidate("charmer", (Skills.Charm, 100));

            Assert.True(_advisor.Score(steward).Value > _advisor.Score(charmer).Value);
        }

        [Fact]
        public void BestAdministratorTakesTheFirstSettlement()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("weak", (Skills.Steward, 40)),
                Candidate("strong", (Skills.Steward, 200)),
            };

            var result = _advisor.Assign(new[] { "town1" }, candidates);

            Assert.Single(result);
            Assert.Equal("strong", result[0].HeroId);
        }

        [Fact]
        public void OneSettlementPerHero()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Steward, 200)),
                Candidate("b", (Skills.Steward, 100)),
            };

            var result = _advisor.Assign(new[] { "town1", "town2" }, candidates);

            Assert.Equal(2, result.Count);
            Assert.Equal(2, result.Select(r => r.HeroId).Distinct().Count());
            Assert.Equal("a", result[0].HeroId);
            Assert.Equal("b", result[1].HeroId);
        }

        [Fact]
        public void MoreSettlementsThanCandidates_LeavesSeatsEmpty()
        {
            var candidates = new List<RoleCandidate> { Candidate("only", (Skills.Steward, 100)) };

            var result = _advisor.Assign(new[] { "town1", "town2", "town3" }, candidates);

            Assert.Single(result);
        }

        [Fact]
        public void SittingGovernor_IsKeptAgainstAMarginallyBetterCandidate()
        {
            // Replacing a governor sends two heroes across the map; a small score gain is not worth it.
            var candidates = new List<RoleCandidate>
            {
                Candidate("incumbent", (Skills.Steward, 100)),
                Candidate("slightlyBetter", (Skills.Steward, 110)),
            };
            var incumbents = new Dictionary<string, string> { { "town1", "incumbent" } };

            var result = _advisor.Assign(new[] { "town1" }, candidates, incumbents);

            Assert.Empty(result);
        }

        [Fact]
        public void SittingGovernor_IsReplacedByAClearlyBetterCandidate()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("incumbent", (Skills.Steward, 20)),
                Candidate("muchBetter", (Skills.Steward, 250)),
            };
            var incumbents = new Dictionary<string, string> { { "town1", "incumbent" } };

            var result = _advisor.Assign(new[] { "town1" }, candidates, incumbents);

            Assert.Single(result);
            Assert.Equal("muchBetter", result[0].HeroId);
        }

        [Fact]
        public void SittingGovernor_IsNotPoachedForAnotherSettlement()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("governingT1", (Skills.Steward, 250)),
                Candidate("free", (Skills.Steward, 80)),
            };
            var incumbents = new Dictionary<string, string> { { "town1", "governingT1" } };

            var result = _advisor.Assign(new[] { "town1", "town2" }, candidates, incumbents);

            // town1 keeps its governor; town2 gets the free hero, not the one already governing.
            Assert.Single(result);
            Assert.Equal("town2", result[0].SettlementId);
            Assert.Equal("free", result[0].HeroId);
        }

        [Fact]
        public void PartyRoleHolders_AreNotSentOffToGovern()
        {
            // Governing and quartermastering need the same skills, so the best administrator is also
            // the party's best quartermaster. Party roles win.
            var candidates = new List<RoleCandidate>
            {
                Candidate("quartermaster", (Skills.Steward, 250)),
                Candidate("free", (Skills.Steward, 60)),
            };
            var unavailable = new HashSet<string> { "quartermaster" };

            var result = _advisor.Assign(new[] { "town1" }, candidates, null, null, null, unavailable);

            Assert.Single(result);
            Assert.Equal("free", result[0].HeroId);
        }

        [Fact]
        public void MatchingCulture_BeatsAModeratelyBetterForeigner()
        {
            // Vanilla swings settlement loyalty by a full point per day on governor culture, which
            // compounds and outweighs a moderate skill gap.
            var candidates = new List<RoleCandidate>
            {
                Candidate("local", (Skills.Steward, 100)),
                Candidate("foreigner", (Skills.Steward, 160)),
            };
            var settlementCultures = new Dictionary<string, string> { { "town1", "vlandia" } };
            var heroCultures = new Dictionary<string, string>
            {
                { "local", "vlandia" }, { "foreigner", "battania" },
            };

            var result = _advisor.Assign(new[] { "town1" }, candidates, null, settlementCultures, heroCultures);

            Assert.Equal("local", result[0].HeroId);
            Assert.Contains("same culture", result[0].Reason);
        }

        [Fact]
        public void MatchingCulture_DoesNotSaveAHopelessCandidate()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("localNovice", (Skills.Steward, 10)),
                Candidate("foreignExpert", (Skills.Steward, 300)),
            };
            var settlementCultures = new Dictionary<string, string> { { "town1", "vlandia" } };
            var heroCultures = new Dictionary<string, string>
            {
                { "localNovice", "vlandia" }, { "foreignExpert", "battania" },
            };

            var result = _advisor.Assign(new[] { "town1" }, candidates, null, settlementCultures, heroCultures);

            Assert.Equal("foreignExpert", result[0].HeroId);
        }

        [Fact]
        public void CultureIsScoredPerSettlement_NotGlobally()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("vlandian", (Skills.Steward, 100)),
                Candidate("battanian", (Skills.Steward, 100)),
            };
            var settlementCultures = new Dictionary<string, string>
            {
                { "vlandiaTown", "vlandia" }, { "battaniaTown", "battania" },
            };
            var heroCultures = new Dictionary<string, string>
            {
                { "vlandian", "vlandia" }, { "battanian", "battania" },
            };

            var result = _advisor.Assign(
                new[] { "vlandiaTown", "battaniaTown" }, candidates, null, settlementCultures, heroCultures);

            Assert.Equal("vlandian", result.First(r => r.SettlementId == "vlandiaTown").HeroId);
            Assert.Equal("battanian", result.First(r => r.SettlementId == "battaniaTown").HeroId);
        }

        [Fact]
        public void ReasonNamesTheStrongestSkill()
        {
            var candidate = Candidate("gov", (Skills.Steward, 60), (Skills.Engineering, 150));
            Assert.Contains("Engineering 150", _advisor.Score(candidate).Reason);
        }

        [Fact]
        public void AssignmentIsDeterministic_OnTiedScores()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("zeta", (Skills.Steward, 100)),
                Candidate("alpha", (Skills.Steward, 100)),
            };

            var first = _advisor.Assign(new[] { "town1" }, candidates);
            var second = _advisor.Assign(new[] { "town1" }, candidates);

            Assert.Equal(first[0].HeroId, second[0].HeroId);
            Assert.Equal("alpha", first[0].HeroId);
        }
    }
}
