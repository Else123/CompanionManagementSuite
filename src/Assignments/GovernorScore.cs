namespace CompanionSuite.Assignments
{
    /// <summary>How well a hero would govern, with the skill that drove the score.</summary>
    public sealed class GovernorScore
    {
        public GovernorScore(string heroId, int value, string reason)
        {
            HeroId = heroId;
            Value = value;
            Reason = reason;
        }

        public string HeroId { get; }

        public int Value { get; }

        public string Reason { get; }
    }
}
