using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Trips;
using Xunit;

namespace CompanionSuite.Tests
{
    public class TripPlannerTests
    {
        private static TownCandidate Town(string id, double days = 1, bool hostile = false, bool besieged = false,
            bool reachable = true, bool market = true, string culture = "empire")
        {
            return new TownCandidate(id, days, hostile, besieged, reachable, market, culture);
        }

        private static TownCandidate Shop(IEnumerable<TownCandidate> c, PartySituation s = null)
        {
            return TripPlanner.ChooseTown(s ?? PartySituation.Free, c, TripPurpose.Shopping, null);
        }

        // ---- AC4: town eligibility ----

        [Fact]
        public void ChooseTown_PicksNearest()
        {
            var r = Shop(new[] { Town("far", 5), Town("near", 2), Town("mid", 3) });
            Assert.Equal("near", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_SkipsHostile()
        {
            var r = Shop(new[] { Town("enemy", 1, hostile: true), Town("friend", 4) });
            Assert.Equal("friend", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_SkipsBesieged()
        {
            var r = Shop(new[] { Town("siege", 1, besieged: true), Town("calm", 4) });
            Assert.Equal("calm", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_SkipsUnreachable()
        {
            var r = Shop(new[] { Town("island", 1, reachable: false), Town("land", 4) });
            Assert.Equal("land", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_OnlyIneligible_ReturnsNull()
        {
            var r = Shop(new[] { Town("a", hostile: true), Town("b", besieged: true), Town("c", reachable: false) });
            Assert.Null(r);
        }

        [Fact]
        public void ChooseTown_EmptyOrNullCandidates_ReturnsNull()
        {
            Assert.Null(Shop(new TownCandidate[0]));
            Assert.Null(Shop(null));
        }

        [Fact]
        public void ChooseTown_Shopping_RequiresMarket()
        {
            var r = Shop(new[] { Town("nomarket", 1, market: false), Town("market", 3) });
            Assert.Equal("market", r.SettlementId);
        }

        // ---- AC4: no start while in army/battle/siege ----

        [Fact]
        public void ChooseTown_InArmy_ReturnsNull()
        {
            Assert.Null(Shop(new[] { Town("a") }, new PartySituation(true, false, false)));
        }

        [Fact]
        public void ChooseTown_InBattle_ReturnsNull()
        {
            Assert.Null(Shop(new[] { Town("a") }, new PartySituation(false, true, false)));
        }

        [Fact]
        public void ChooseTown_InSiege_ReturnsNull()
        {
            Assert.Null(Shop(new[] { Town("a") }, new PartySituation(false, false, true)));
        }

        // ---- recruitment culture filter ----

        [Fact]
        public void ChooseTown_Recruitment_FiltersByCulture()
        {
            var towns = new[] { Town("e", 1, culture: "empire"), Town("v", 3, culture: "vlandia") };
            var r = TripPlanner.ChooseTown(PartySituation.Free, towns, TripPurpose.Recruitment, "vlandia");
            Assert.Equal("v", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_Recruitment_NoMatchingCulture_ReturnsNull()
        {
            var r = TripPlanner.ChooseTown(PartySituation.Free, new[] { Town("e", culture: "empire") },
                TripPurpose.Recruitment, "battania");
            Assert.Null(r);
        }

        [Fact]
        public void ChooseTown_Recruitment_StillSkipsHostile()
        {
            var towns = new[] { Town("v1", 1, hostile: true, culture: "vlandia"), Town("v2", 5, culture: "vlandia") };
            var r = TripPlanner.ChooseTown(PartySituation.Free, towns, TripPurpose.Recruitment, "vlandia");
            Assert.Equal("v2", r.SettlementId);
        }

        [Fact]
        public void ChooseTown_Recruitment_DoesNotRequireMarket()
        {
            var r = TripPlanner.ChooseTown(PartySituation.Free, new[] { Town("v", market: false, culture: "vlandia") },
                TripPurpose.Recruitment, "vlandia");
            Assert.Equal("v", r.SettlementId);
        }

        // ---- determinism ----

        [Fact]
        public void ChooseTown_Tie_BrokenByOrdinalId_RegardlessOfOrder()
        {
            var a = Town("b_town", 2);
            var b = Town("a_town", 2);
            Assert.Equal("a_town", Shop(new[] { a, b }).SettlementId);
            Assert.Equal("a_town", Shop(new[] { b, a }).SettlementId);
        }

        [Fact]
        public void ChooseTown_SameInputTwice_SameResult()
        {
            var towns = new[] { Town("x", 3), Town("y", 3), Town("z", 1) };
            Assert.Equal(Shop(towns).SettlementId, Shop(towns.Reverse().ToArray()).SettlementId);
        }

        // ---- automatic trigger ----

        private static bool Auto(TripSettings s = null, int days = 14, int budget = 3000,
            PartySituation sit = null, bool active = false)
        {
            return TripPlanner.ShouldStartAutomaticTrip(s ?? new TripSettings(), days, budget,
                sit ?? PartySituation.Free, active);
        }

        // ---- V3: no automatic trip from inside a town; stable per-hero stagger ----

        [Fact]
        public void Auto_PartyInsideTown_DoesNotStart()
        {
            Assert.False(Auto(sit: new PartySituation(false, false, false, true)));
            Assert.True(Auto(sit: new PartySituation(false, false, false, false)));
        }

        [Fact]
        public void ManualTravel_InsideTown_IsStillAllowed()
        {
            Assert.True(new PartySituation(false, false, false, true).MayTravel);
            Assert.NotNull(Shop(new[] { Town("here") }, new PartySituation(false, false, false, true)));
        }

        // FNV-1a (32 bit) pinned: a different hash would reshuffle every saved clock and is not stable across runs.
        [Theory]
        [InlineData("a", 0)]
        [InlineData("Hero_1", 1)]
        [InlineData("lord_1_2", 3)]
        [InlineData("", 1)]
        public void JitterDays_IsPinnedAndInRange(string id, int expected)
        {
            Assert.Equal(expected, TripPlanner.JitterDays(id));
            Assert.InRange(TripPlanner.JitterDays(id), 0, TripPlanner.MaxJitterDays);
        }

        [Fact]
        public void JitterDays_Null_IsSameAsEmpty()
        {
            Assert.Equal(TripPlanner.JitterDays(string.Empty), TripPlanner.JitterDays(null));
        }

        [Fact]
        public void JitterDays_SpreadsAcrossAllFourValues()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                seen.Add(TripPlanner.JitterDays("Hero_" + i));
            }

            Assert.Equal(4, seen.Count);
        }

        [Fact]
        public void ClockStartDay_IsNowPlusJitter()
        {
            Assert.Equal(500 + TripPlanner.JitterDays("lord_9"), TripPlanner.ClockStartDay("lord_9", 500));
        }

        [Fact]
        public void Settings_Defaults_MatchSpec()
        {
            var s = new TripSettings();
            Assert.True(s.AutomaticShoppingTrips);
            Assert.Equal(14, s.DaysWithoutPurchaseBeforeTrip);
            Assert.Equal(3000, s.MinimumTripBudget);
            Assert.Equal(10, s.MaxTripDays);
        }

        [Fact]
        public void Auto_AtThresholds_Starts()
        {
            Assert.True(Auto(days: 14, budget: 3000));
        }

        [Fact]
        public void Auto_OneDayBelow_DoesNotStart()
        {
            Assert.False(Auto(days: 13));
        }

        [Fact]
        public void Auto_BudgetBelowMinimum_DoesNotStart()
        {
            Assert.False(Auto(budget: 2999));
        }

        [Fact]
        public void Auto_WellAboveThresholds_Starts()
        {
            Assert.True(Auto(days: 60, budget: 50000));
        }

        [Fact]
        public void Auto_SwitchOff_DoesNotStart()
        {
            Assert.False(Auto(new TripSettings { AutomaticShoppingTrips = false }, days: 99, budget: 99999));
        }

        [Fact]
        public void Auto_ActiveTrip_DoesNotStart()
        {
            Assert.False(Auto(active: true, days: 99, budget: 99999));
        }

        [Fact]
        public void Auto_CustomThresholds_AreRespected()
        {
            var s = new TripSettings { DaysWithoutPurchaseBeforeTrip = 3, MinimumTripBudget = 100 };
            Assert.True(Auto(s, days: 3, budget: 100));
            Assert.False(Auto(s, days: 2, budget: 100));
        }

        [Theory]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, true)]
        public void Auto_ArmyBattleOrSiege_DoesNotStart(bool army, bool battle, bool siege)
        {
            Assert.False(Auto(sit: new PartySituation(army, battle, siege), days: 99, budget: 99999));
        }
    }
}
