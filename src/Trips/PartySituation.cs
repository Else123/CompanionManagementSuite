namespace CompanionSuite.Trips
{
    /// <summary>Snapshot of what the travelling party is currently doing.</summary>
    public sealed class PartySituation
    {
        public PartySituation(bool inArmy, bool inMapEvent, bool inSiege, bool inTown = false)
        {
            InTown = inTown;
            InArmy = inArmy;
            InMapEvent = inMapEvent;
            InSiege = inSiege;
        }

        /// <summary>A situation in which nothing blocks a trip.</summary>
        public static PartySituation Free => new PartySituation(false, false, false);

        public bool InArmy { get; }

        /// <summary>In a battle or other map event.</summary>
        public bool InMapEvent { get; }

        /// <summary>Besieging or besieged.</summary>
        public bool InSiege { get; }

        /// <summary>The party is inside a settlement (town or other); does not block a manual trip.</summary>
        public bool InTown { get; }

        /// <summary>True when none of army, battle, siege applies.</summary>
        public bool MayTravel => !InArmy && !InMapEvent && !InSiege;
    }
}
