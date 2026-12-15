namespace CompanionSuite.Trips
{
    /// <summary>One town a party could travel to, as read from the engine by the connector layer.</summary>
    public sealed class TownCandidate
    {
        public TownCandidate(string settlementId, double travelDays, bool isHostile, bool isBesieged,
            bool isReachable, bool hasMarket, string cultureId)
        {
            SettlementId = settlementId;
            TravelDays = travelDays;
            IsHostile = isHostile;
            IsBesieged = isBesieged;
            IsReachable = isReachable;
            HasMarket = hasMarket;
            CultureId = cultureId;
        }

        public string SettlementId { get; }

        /// <summary>Travel time (or distance) from the party; smaller is nearer.</summary>
        public double TravelDays { get; }

        /// <summary>The party's faction is at war with the town's owner.</summary>
        public bool IsHostile { get; }

        public bool IsBesieged { get; }

        /// <summary>A path to the town exists for the party.</summary>
        public bool IsReachable { get; }

        public bool HasMarket { get; }

        /// <summary>Culture of the town (for recruitment trips).</summary>
        public string CultureId { get; }
    }
}
