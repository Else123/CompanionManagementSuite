using System.Collections.Generic;
using CompanionSuite.Suitability;

namespace CompanionSuite.Tests
{
    /// <summary>Dictionary-backed <see cref="IHeroStats"/> for tests; unset skills read as 0.</summary>
    internal sealed class FakeHeroStats : IHeroStats
    {
        private readonly Dictionary<string, int> _skills = new Dictionary<string, int>();

        public FakeHeroStats With(string skillId, int value)
        {
            _skills[skillId] = value;
            return this;
        }

        public int GetSkill(string skillId)
        {
            return _skills.TryGetValue(skillId, out int value) ? value : 0;
        }
    }
}
