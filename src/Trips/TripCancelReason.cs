namespace CompanionSuite.Trips
{
    /// <summary>Why a trip was cancelled.</summary>
    public enum TripCancelReason
    {
        None,
        Army,
        Battle,
        Siege,
        War,
        TownBesieged,
        Timeout,
        TargetLost,
        Manual,
        /// <summary>The leader died, was replaced, or no longer leads the party (appended: values are saved).</summary>
        LeaderLost,
    }
}
