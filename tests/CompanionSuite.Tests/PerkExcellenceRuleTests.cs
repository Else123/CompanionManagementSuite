using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Development;
using Xunit;

namespace CompanionSuite.Tests
{
    public class PerkExcellenceRuleTests
    {
        private readonly PerkExcellenceRule _rule = new PerkExcellenceRule();

        private static PerkPair Pair(
            int milestone, int heroSkill, bool hasAlternative = false,
            string alternativeId = "alt", string skill = "Bow")
        {
            return new PerkPair("owned", alternativeId, "Alternative", skill, milestone, heroSkill, hasAlternative);
        }

        [Fact]
        public void NullPairs_GrantNothing()
        {
            Assert.Empty(_rule.SelectGrants(null, 50, null));
        }

        [Fact]
        public void BelowThreshold_GrantsNothing()
        {
            // Milestone 50, offset 50 -> needs 100; hero has 99.
            var pairs = new List<PerkPair> { Pair(milestone: 50, heroSkill: 99) };
            Assert.Empty(_rule.SelectGrants(pairs, 50, null));
        }

        [Fact]
        public void ExactlyAtThreshold_Grants()
        {
            var pairs = new List<PerkPair> { Pair(milestone: 50, heroSkill: 100) };
            var grants = _rule.SelectGrants(pairs, 50, null);
            Assert.Single(grants);
            Assert.Equal("alt", grants[0].PerkId);
        }

        [Fact]
        public void AlreadyOwnedAlternative_IsNotGrantedAgain()
        {
            var pairs = new List<PerkPair> { Pair(milestone: 50, heroSkill: 200, hasAlternative: true) };
            Assert.Empty(_rule.SelectGrants(pairs, 50, null));
        }

        [Fact]
        public void ExcludedPerk_IsNeverGranted()
        {
            // Doctor's Oath changes how battles resolve, so it is not a neutral retroactive bonus.
            var pairs = new List<PerkPair>
            {
                Pair(milestone: 150, heroSkill: 300, alternativeId: "MedicineDoctorsOath", skill: "Medicine"),
            };
            var excluded = new HashSet<string> { "MedicineDoctorsOath" };

            Assert.Empty(_rule.SelectGrants(pairs, 50, excluded));
        }

        [Fact]
        public void RemovingTheExclusion_LetsThePerkThrough()
        {
            // The exclusion list is a default, not a fixed rule.
            var pairs = new List<PerkPair>
            {
                Pair(milestone: 150, heroSkill: 300, alternativeId: "MedicineDoctorsOath", skill: "Medicine"),
            };

            var grants = _rule.SelectGrants(pairs, 50, new HashSet<string>());

            Assert.Single(grants);
            Assert.Equal("MedicineDoctorsOath", grants[0].PerkId);
        }

        [Fact]
        public void LargerOffset_DelaysTheGrant()
        {
            var pairs = new List<PerkPair> { Pair(milestone: 50, heroSkill: 120) };

            Assert.Single(_rule.SelectGrants(pairs, 50, null));
            Assert.Empty(_rule.SelectGrants(pairs, 100, null));
        }

        [Fact]
        public void ZeroOffset_GrantsAtTheMilestoneItself()
        {
            var pairs = new List<PerkPair> { Pair(milestone: 75, heroSkill: 75) };
            Assert.Single(_rule.SelectGrants(pairs, 0, null));
        }

        [Fact]
        public void SameAlternativeFromTwoPairs_IsGrantedOnce()
        {
            var pairs = new List<PerkPair>
            {
                Pair(milestone: 50, heroSkill: 200),
                Pair(milestone: 50, heroSkill: 200),
            };

            Assert.Single(_rule.SelectGrants(pairs, 50, null));
        }

        [Fact]
        public void OnlyDuePairsAreGranted_WhenMixed()
        {
            var pairs = new List<PerkPair>
            {
                Pair(milestone: 25, heroSkill: 200, alternativeId: "due"),
                Pair(milestone: 200, heroSkill: 210, alternativeId: "notdue"),
            };

            var grants = _rule.SelectGrants(pairs, 50, null);

            Assert.Single(grants);
            Assert.Equal("due", grants[0].PerkId);
        }

        [Fact]
        public void ReasonExplainsTheThreshold()
        {
            var pairs = new List<PerkPair> { Pair(milestone: 50, heroSkill: 100) };
            var grants = _rule.SelectGrants(pairs, 50, null);
            Assert.Contains("Bow 100 >= milestone 50 + 50", grants[0].Reason);
        }

        [Fact]
        public void MissingAlternative_IsIgnored()
        {
            var pairs = new List<PerkPair>
            {
                new PerkPair("owned", null, null, "Bow", 50, 300, false),
            };

            Assert.Empty(_rule.SelectGrants(pairs, 50, null));
        }
    }
}
