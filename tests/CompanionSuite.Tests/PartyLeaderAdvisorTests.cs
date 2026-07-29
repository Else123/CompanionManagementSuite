using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Assignments;
using CompanionSuite.PartyRoles;
using CompanionSuite.Suitability;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PartyLeaderAdvisorTests
    {
        private readonly PartyLeaderAdvisor _advisor = new PartyLeaderAdvisor();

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
        public void NoFreeSlots_SuggestsNobody()
        {
            var candidates = new List<RoleCandidate> { Candidate("leader", (Skills.Leadership, 200)) };
            Assert.Empty(_advisor.Suggest(candidates, 0));
        }

        [Fact]
        public void SuggestionsAreCappedByFreeSlots()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("a", (Skills.Leadership, 200)),
                Candidate("b", (Skills.Leadership, 150)),
                Candidate("c", (Skills.Leadership, 100)),
            };

            var result = _advisor.Suggest(candidates, 2);

            Assert.Equal(2, result.Count);
            Assert.Equal("a", result[0].HeroId);
            Assert.Equal("b", result[1].HeroId);
        }

        [Fact]
        public void HeroWithoutLeadership_IsNeverProposed()
        {
            // A party led by someone who cannot hold it together is a wage drain, not an asset.
            var candidates = new List<RoleCandidate> { Candidate("brawler", (Skills.OneHanded, 250)) };
            Assert.Empty(_advisor.Suggest(candidates, 3));
        }

        [Fact]
        public void CommittedHeroes_AreLeftWhereTheyAre()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("quartermaster", (Skills.Leadership, 250)),
                Candidate("free", (Skills.Leadership, 80)),
            };
            var committed = new HashSet<string> { "quartermaster" };

            var result = _advisor.Suggest(candidates, 2, committed);

            Assert.Single(result);
            Assert.Equal("free", result[0].HeroId);
        }

        [Fact]
        public void LeadershipOutweighsTactics()
        {
            var leader = Candidate("leader", (Skills.Leadership, 100));
            var tactician = Candidate("tactician", (Skills.Tactics, 100));

            Assert.True(_advisor.Score(leader).Value > _advisor.Score(tactician).Value);
        }

        [Fact]
        public void SuggestionIsDeterministic_OnTiedScores()
        {
            var candidates = new List<RoleCandidate>
            {
                Candidate("zeta", (Skills.Leadership, 100)),
                Candidate("alpha", (Skills.Leadership, 100)),
            };

            Assert.Equal("alpha", _advisor.Suggest(candidates, 1).First().HeroId);
        }

        [Fact]
        public void ReasonNamesTheStrongestSkill()
        {
            var candidates = new List<RoleCandidate> { Candidate("leader", (Skills.Leadership, 175)) };
            Assert.Contains("Leadership 175", _advisor.Suggest(candidates, 1)[0].Reason);
        }
    }
}

