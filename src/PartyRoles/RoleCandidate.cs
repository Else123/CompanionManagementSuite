using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Suitability;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// A hero considered for party support roles, identified by a stable id so the pure logic never
    /// touches the game's Hero type.
    /// </summary>
    public sealed class RoleCandidate
    {
        private readonly IReadOnlyDictionary<PartySupportRole, int> _perkCounts;

        public RoleCandidate(string heroId, IHeroStats stats)
            : this(heroId, stats, null)
        {
        }

        /// <param name="perkCounts">Per role, how many perks the hero owns in that role's skill. May be null (= 0).</param>
        public RoleCandidate(string heroId, IHeroStats stats, IReadOnlyDictionary<PartySupportRole, int> perkCounts)
        {
            HeroId = heroId;
            Stats = stats;
            _perkCounts = perkCounts;
        }

        public string HeroId { get; }

        public IHeroStats Stats { get; }

        /// <summary>Perks the hero owns in the skill that governs <paramref name="role"/>; 0 if unknown.</summary>
        public int PerkCount(PartySupportRole role)
        {
            return _perkCounts != null && _perkCounts.TryGetValue(role, out int count) ? count : 0;
        }
    }
}
