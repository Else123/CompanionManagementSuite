using CompanionSuite.Suitability;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// A hero considered for party support roles, identified by a stable id so the pure logic never
    /// touches the game's Hero type.
    /// </summary>
    public sealed class RoleCandidate
    {
        public RoleCandidate(string heroId, IHeroStats stats)
        {
            HeroId = heroId;
            Stats = stats;
        }

        public string HeroId { get; }

        public IHeroStats Stats { get; }
    }
}
