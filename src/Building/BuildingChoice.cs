namespace CompanionSuite.Building
{
    /// <summary>The building the planner would start next, with the reason shown to the player.</summary>
    public sealed class BuildingChoice
    {
        public BuildingChoice(BuildingCandidate candidate, int score, string reason)
        {
            Candidate = candidate;
            Score = score;
            Reason = reason;
        }

        public BuildingCandidate Candidate { get; }

        public int Score { get; }

        /// <summary>Plain-language justification, e.g. "loyalty is low (32)".</summary>
        public string Reason { get; }
    }
}
