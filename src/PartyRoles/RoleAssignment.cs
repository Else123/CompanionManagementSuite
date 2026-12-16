using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    /// <summary>One proposed party-role assignment, carrying the score that justified it.</summary>
    public sealed class RoleAssignment
    {
        public RoleAssignment(PartySupportRole role, string heroId, int score, string reason, int perkCount = 0)
        {
            Role = role;
            HeroId = heroId;
            Score = score;
            Reason = reason;
            PerkCount = perkCount;
        }

        public PartySupportRole Role { get; }

        public string HeroId { get; }

        /// <summary>Relevant skill value of the chosen hero - what made them the best fit.</summary>
        public int Score { get; }

        /// <summary>Perks the chosen hero owns in the role's skill (tie-break after skill).</summary>
        public int PerkCount { get; }

        /// <summary>Log-only justification, e.g. "Engineering 56, 2 perk(s)".</summary>
        public string Reason { get; }
    }
}
