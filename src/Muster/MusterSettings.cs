namespace CompanionSuite.Muster
{
    /// <summary>Tunables for the Muster execution. Plain object; the MCM layer writes into it.</summary>
    public sealed class MusterSettings
    {
        public static MusterSettings Current { get; set; } = new MusterSettings();

        /// <summary>Release troops that are on no path to the plan (irreversible, so off by default).</summary>
        public bool ReleaseUnwantedTroops { get; set; } = false;

        /// <summary>Maximum number of troops released per party and week.</summary>
        public int MaxReleasedPerWeek { get; set; } = 5;
    }
}
