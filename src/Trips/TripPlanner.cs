using System;
using System.Collections.Generic;
using System.Linq;

namespace CompanionSuite.Trips
{
    /// <summary>Engine-free decisions about where and when a party goes on a trip.</summary>
    public static class TripPlanner
    {
        /// <summary>
        /// Nearest eligible town. Never hostile, besieged or unreachable. Shopping needs a market;
        /// Recruitment needs <paramref name="cultureId"/> to match (null/empty = any culture).
        /// Ties on travel time are broken by ordinal settlement id. Returns null when nothing is
        /// eligible, the candidates are null/empty, or the party may not travel (army, battle, siege).
        /// </summary>
        public static TownCandidate ChooseTown(PartySituation situation, IEnumerable<TownCandidate> candidates,
            TripPurpose purpose, string cultureId)
        {
            if (situation == null || candidates == null || !situation.MayTravel)
            {
                return null;
            }

            return candidates
                .Where(c => c != null && IsEligible(c, purpose, cultureId))
                .OrderBy(c => c.TravelDays)
                .ThenBy(c => c.SettlementId, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static bool IsEligible(TownCandidate c, TripPurpose purpose, string cultureId)
        {
            if (c.IsHostile || c.IsBesieged || !c.IsReachable)
            {
                return false;
            }

            if (purpose == TripPurpose.Shopping)
            {
                return c.HasMarket;
            }

            return string.IsNullOrEmpty(cultureId)
                || string.Equals(c.CultureId, cultureId, StringComparison.Ordinal);
        }

        /// <summary>
        /// Whether an automatic shopping trip should start now: the switch is on, no trip is active,
        /// the party may travel and is not inside a town, days since the last purchase reach the threshold (>=) and the
        /// budget reaches the minimum (>=).
        /// </summary>
        public static bool ShouldStartAutomaticTrip(TripSettings settings, int daysSinceLastPurchase,
            int availableBudget, PartySituation situation, bool hasActiveTrip)
        {
            return settings != null
                && settings.AutomaticShoppingTrips
                && !hasActiveTrip
                && situation != null
                && situation.MayTravel
                && !situation.InTown
                && daysSinceLastPurchase >= settings.DaysWithoutPurchaseBeforeTrip
                && availableBudget >= settings.MinimumTripBudget;
        }

        /// <summary>Most days an automatic trip clock is staggered per hero.</summary>
        public const int MaxJitterDays = 3;

        /// <summary>
        /// Stable stagger of 0..<see cref="MaxJitterDays"/> days per hero (FNV-1a over the id, not
        /// <c>string.GetHashCode</c>, which differs between runs), so the leaders of a clan do not all set off on the same day.
        /// </summary>
        public static int JitterDays(string heroId)
        {
            uint hash = 2166136261;
            foreach (char c in heroId ?? string.Empty)
            {
                hash = (hash ^ c) * 16777619;
            }

            return (int)(hash % (MaxJitterDays + 1));
        }

        /// <summary>The day recorded as "last purchase" when a hero's automatic-trip clock starts: today plus the hero's stagger.</summary>
        public static double ClockStartDay(string heroId, double nowDays)
        {
            return nowDays + JitterDays(heroId);
        }
    }
}
