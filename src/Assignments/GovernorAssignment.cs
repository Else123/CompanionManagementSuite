namespace CompanionSuite.Assignments
{
    /// <summary>A proposed governor for one settlement.</summary>
    public sealed class GovernorAssignment
    {
        public GovernorAssignment(string settlementId, string heroId, int score, string reason)
        {
            SettlementId = settlementId;
            HeroId = heroId;
            Score = score;
            Reason = reason;
        }

        public string SettlementId { get; }

        public string HeroId { get; }

        public int Score { get; }

        public string Reason { get; }
    }
}
