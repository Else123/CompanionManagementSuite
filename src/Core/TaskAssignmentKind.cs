namespace CompanionSuite.Core
{
    /// <summary>
    /// The independent task a hero can be assigned to. Mutually exclusive: a hero holds at
    /// most one of these at a time (a party support role is tracked separately per party slot).
    /// Workshop is intentionally absent - vanilla has no companion-manager concept for workshops.
    /// </summary>
    public enum TaskAssignmentKind
    {
        /// <summary>No independent task; the hero stays in the player's party.</summary>
        None = 0,

        /// <summary>Governor of a settlement.</summary>
        Governor = 1,

        /// <summary>Leader of a trade caravan.</summary>
        Caravan = 2,

        /// <summary>Leader of an independent clan party.</summary>
        OwnParty = 3,
    }
}
