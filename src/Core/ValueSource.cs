namespace CompanionSuite.Core
{
    /// <summary>
    /// Where a facet value came from. A manual override pins the value so automatic
    /// suggestions never silently overwrite a deliberate player choice.
    /// </summary>
    public enum ValueSource
    {
        /// <summary>Value was proposed by the suite and may be refreshed by future suggestions.</summary>
        Suggested = 0,

        /// <summary>Value was set by the player and is locked against automatic changes until reset.</summary>
        ManualOverride = 1,
    }
}
