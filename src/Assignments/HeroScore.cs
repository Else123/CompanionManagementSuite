namespace CompanionSuite.Assignments
{
    /// <summary>
    /// How well a hero fits a job, with the skill that decided it. Deliberately job-agnostic: the same
    /// shape serves governing and party leadership, and naming it after either would leak that concept
    /// into the other.
    /// </summary>
    public sealed class HeroScore
    {
        public HeroScore(string heroId, int value, string reason)
        {
            HeroId = heroId;
            Value = value;
            Reason = reason;
        }

        public string HeroId { get; }

        public int Value { get; }

        /// <summary>Short justification for the UI, e.g. "Steward 165".</summary>
        public string Reason { get; }
    }
}
