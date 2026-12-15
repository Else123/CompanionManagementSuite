using CompanionSuite.Trips;

namespace CompanionSuite.Integration
{
    /// <summary>Outcome of an order to send a party leader to a market (see <see cref="TripService.SendToMarket"/>).</summary>
    public sealed class TripResult
    {
        private TripResult(bool started, TripRefusal refusal, string townId, string townName, bool arrivedAtOnce)
        {
            Started = started;
            Refusal = refusal;
            TownId = townId;
            TownName = townName;
            ArrivedAtOnce = arrivedAtOnce;
        }

        /// <summary>True when the trip began (the party travels, or shopped at once because it already was in the town).</summary>
        public bool Started { get; }

        /// <summary>Why no trip began; <see cref="TripRefusal.None"/> when <see cref="Started"/>.</summary>
        public TripRefusal Refusal { get; }

        public string TownId { get; }

        /// <summary>The chosen town; also set for <see cref="TripRefusal.NoRoute"/> (the town that could not be reached).</summary>
        public string TownName { get; }

        /// <summary>The party was already in the chosen town, so the shopping visit ran immediately.</summary>
        public bool ArrivedAtOnce { get; }

        public static TripResult Success(string townId, string townName, bool arrivedAtOnce)
        {
            return new TripResult(true, TripRefusal.None, townId, townName, arrivedAtOnce);
        }

        public static TripResult Refused(TripRefusal refusal)
        {
            return new TripResult(false, refusal, null, null, false);
        }

        public static TripResult Refused(TripRefusal refusal, string townName)
        {
            return new TripResult(false, refusal, null, townName, false);
        }
    }
}
