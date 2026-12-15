namespace CompanionSuite.Core
{
    /// <summary>The one-word roll-up of a hero's automation facets shown on a roster tile.</summary>
    public enum AutomationSummaryKind
    {
        /// <summary>Every summarised facet is Off: the player does everything by hand.</summary>
        Manual = 0,

        /// <summary>At least one facet differs from the others, or a facet is only on Suggest.</summary>
        Mixed = 1,

        /// <summary>Every summarised facet is Auto.</summary>
        Auto = 2,
    }

    /// <summary>Pure roll-up of the equip, development and party-role automation levels. Engine-free.</summary>
    public static class AutomationSummary
    {
        public static AutomationSummaryKind Of(AutomationLevel equip, AutomationLevel development, AutomationLevel partyRole)
        {
            if (equip == AutomationLevel.Auto && development == AutomationLevel.Auto && partyRole == AutomationLevel.Auto)
            {
                return AutomationSummaryKind.Auto;
            }

            if (equip == AutomationLevel.Off && development == AutomationLevel.Off && partyRole == AutomationLevel.Off)
            {
                return AutomationSummaryKind.Manual;
            }

            return AutomationSummaryKind.Mixed;
        }
    }
}
