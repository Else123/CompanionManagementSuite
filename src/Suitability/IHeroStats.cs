namespace CompanionSuite.Suitability
{
    /// <summary>
    /// Read-only view of the hero attributes the suitability engine needs, decoupled from
    /// the game's <c>Hero</c>. The integration layer adapts this onto <c>Hero.GetSkillValue</c>;
    /// tests supply a plain fake. Skill ids match vanilla <c>DefaultSkills</c> StringIds (see <see cref="Skills"/>).
    /// </summary>
    public interface IHeroStats
    {
        /// <summary>Effective skill value for the given vanilla skill StringId, or 0 if unknown.</summary>
        int GetSkill(string skillId);
    }
}
