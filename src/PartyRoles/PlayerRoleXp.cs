namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// Whether the player's own hero still gains skill XP from a party role he holds implicitly
    /// (an unassigned role makes the party leader the effective holder).
    /// </summary>
    public static class PlayerRoleXp
    {
        /// <summary>
        /// Vanilla stops granting skill XP at skill 1023 (the game's skill cap); the learning rate
        /// itself only drops to 0 when the skill is far above the learning limit.
        /// </summary>
        public const int XpSkillCap = 1023;

        /// <param name="learningRate">The game's learning rate for the role's skill, computed by the integration layer.</param>
        /// <param name="skillValue">The player's current value in that skill.</param>
        public static bool CanGainXp(double learningRate, int skillValue)
        {
            return learningRate > 0 && skillValue < XpSkillCap;
        }
    }
}
