namespace CompanionSuite.Trips
{
    /// <summary>
    /// Tunables for trips (MCM group "8. Muster and trips"). Plain object so the logic stays game-free.
    /// Defaults are the shipped behaviour.
    /// </summary>
    public sealed class TripSettings
    {
        public static TripSettings Current { get; set; } = new TripSettings();

        /// <summary>Whether leaders go on shopping trips by themselves.</summary>
        public bool AutomaticShoppingTrips { get; set; } = true;

        /// <summary>Days without a purchase after which an automatic trip starts.</summary>
        public int DaysWithoutPurchaseBeforeTrip { get; set; } = 14;

        /// <summary>Smallest available budget (gold) that justifies an automatic trip.</summary>
        public int MinimumTripBudget { get; set; } = 3000;

        /// <summary>Longest a trip may last, in days, before it is cancelled.</summary>
        public int MaxTripDays { get; set; } = 10;
    }
}
