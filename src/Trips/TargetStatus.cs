namespace CompanionSuite.Trips
{
    /// <summary>Current state of the trip's target town, read by the watchdog each hour.</summary>
    public sealed class TargetStatus
    {
        public TargetStatus(bool exists, bool atWarWithOwner, bool isBesieged, bool partyIsAtTarget)
        {
            Exists = exists;
            AtWarWithOwner = atWarWithOwner;
            IsBesieged = isBesieged;
            PartyIsAtTarget = partyIsAtTarget;
        }

        /// <summary>The town still exists (not destroyed, not lost track of).</summary>
        public bool Exists { get; }

        /// <summary>The party's faction is at war with the town owner.</summary>
        public bool AtWarWithOwner { get; }

        public bool IsBesieged { get; }

        public bool PartyIsAtTarget { get; }

        public static TargetStatus Fine(bool partyIsAtTarget = false)
        {
            return new TargetStatus(true, false, false, partyIsAtTarget);
        }
    }
}
