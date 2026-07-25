using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    /// <summary>One proposed party-role assignment, carrying the score that justified it.</summary>
    public sealed class RoleAssignment
    {
        public RoleAssignment(PartySupportRole role, string heroId, int score, string reason)
        {
            Role = role;
            HeroId = heroId;
            Score = score;
            Reason = reason;
        }

        public PartySupportRole Role { get; }

        public string HeroId { get; }

        /// <summary>Relevant skill value of the chosen hero - what made them the best fit.</summary>
        public int Score { get; }

        /// <summary>Short justification shown in the UI, e.g. "Scouting 180".</summary>
        public string Reason { get; }
    }
}
