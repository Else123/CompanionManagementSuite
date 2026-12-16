using TaleWorlds.Core;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Turns the mod's engine-free skill ids (see <c>Skills</c>) into the game's localized skill names for
    /// player-visible text. Logs keep the raw ids.
    /// </summary>
    public static class SkillNames
    {
        /// <summary>Localized skill name; the raw id only when the game has no such skill.</summary>
        public static string Localized(string skillId)
        {
            if (string.IsNullOrEmpty(skillId))
            {
                return string.Empty;
            }

            SkillObject skill = HeroStatsAdapter.SkillFor(skillId);
            string name = skill?.Name?.ToString();
            return string.IsNullOrEmpty(name) ? skillId : name;
        }
    }
}
