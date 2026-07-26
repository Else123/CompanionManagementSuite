using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Building;
using Xunit;

namespace CompanionSuite.Tests
{
    public class BuildingPlannerTests
    {
        private readonly BuildingPlanner _planner = new BuildingPlanner();

        private static BuildingCandidate Candidate(
            string id, BuildingFocus focus = BuildingFocus.Other, int level = 0, int max = 3)
        {
            return new BuildingCandidate(id, id, focus, level, max);
        }

        [Fact]
        public void NoCandidates_PicksNothing()
        {
            Assert.Null(_planner.PickNext(null, null));
            Assert.Null(_planner.PickNext(new List<BuildingCandidate>(), null));
        }

        [Fact]
        public void EverythingAtMaxLevel_PicksNothing()
        {
            // A fully developed settlement has nothing left to start.
            var candidates = new List<BuildingCandidate> { Candidate("done", level: 3, max: 3) };
            Assert.Null(_planner.PickNext(candidates, null));
        }

        [Fact]
        public void UnbuiltBuilding_BeatsAnUpgrade()
        {
            var candidates = new List<BuildingCandidate>
            {
                Candidate("upgrade", level: 2, max: 3),
                Candidate("fresh", level: 0, max: 3),
            };

            Assert.Equal("fresh", _planner.PickNext(candidates, null).Candidate.BuildingId);
        }

        [Fact]
        public void LowLoyalty_PrioritisesALoyaltyBuilding()
        {
            var candidates = new List<BuildingCandidate>
            {
                Candidate("granary", BuildingFocus.Food),
                Candidate("shrine", BuildingFocus.Loyalty),
            };
            var need = new SettlementNeed(loyalty: 20f, developmentRatio: 0.5f);

            BuildingChoice choice = _planner.PickNext(candidates, need);

            Assert.Equal("shrine", choice.Candidate.BuildingId);
            Assert.Contains("loyalty is low", choice.Reason);
        }

        [Fact]
        public void HealthyLoyalty_DoesNotForceALoyaltyBuilding()
        {
            var candidates = new List<BuildingCandidate>
            {
                Candidate("granary", BuildingFocus.Food),
                Candidate("shrine", BuildingFocus.Loyalty),
            };
            var need = new SettlementNeed(loyalty: 90f, developmentRatio: 0.5f);

            Assert.Equal("granary", _planner.PickNext(candidates, need).Candidate.BuildingId);
        }

        [Fact]
        public void UnderdevelopedSettlement_PrefersConstructionSpeed()
        {
            var candidates = new List<BuildingCandidate>
            {
                Candidate("workshop", BuildingFocus.Construction),
                Candidate("barracks", BuildingFocus.Military),
            };
            var need = new SettlementNeed(loyalty: 80f, developmentRatio: 0.1f);

            BuildingChoice choice = _planner.PickNext(candidates, need);

            Assert.Equal("workshop", choice.Candidate.BuildingId);
            Assert.Contains("further construction", choice.Reason);
        }

        [Fact]
        public void ChoiceAlwaysExplainsItself()
        {
            var candidates = new List<BuildingCandidate> { Candidate("anything") };
            Assert.False(string.IsNullOrEmpty(_planner.PickNext(candidates, null).Reason));
        }

        [Fact]
        public void FullyDevelopedAndLoyal_SettlementNeedsLittleGovernance()
        {
            Assert.True(new SettlementNeed(90f, 1f).NeedsGovernorLittle);
            Assert.False(new SettlementNeed(20f, 1f).NeedsGovernorLittle);
            Assert.False(new SettlementNeed(90f, 0.2f).NeedsGovernorLittle);
        }
    }
}
