namespace CompanionSuite.Core
{
    /// <summary>
    /// How aggressively a single profile facet (equip, development, party role, task)
    /// is driven by the suite. Applied uniformly across every facet.
    /// </summary>
    public enum AutomationLevel
    {
        /// <summary>The suite ignores this facet entirely.</summary>
        Off = 0,

        /// <summary>The suite computes a recommendation and surfaces it, but never changes state.</summary>
        Suggest = 1,

        /// <summary>The suite applies its recommendation automatically when the facet's trigger fires.</summary>
        Auto = 2,
    }
}
