namespace CompanionSuite.Development
{
    /// <summary>
    /// A perk the hero already owns together with the milestone alternative they gave up for it.
    /// Built by the game layer from vanilla's PerkObject (Skill, RequiredSkillValue, AlternativePerk).
    /// </summary>
    public sealed class PerkPair
    {
        public PerkPair(
            string ownedPerkId,
            string alternativePerkId,
            string alternativePerkName,
            string skillId,
            int requiredSkillValue,
            int heroSkillValue,
            bool heroHasAlternative)
        {
            OwnedPerkId = ownedPerkId;
            AlternativePerkId = alternativePerkId;
            AlternativePerkName = alternativePerkName;
            SkillId = skillId;
            RequiredSkillValue = requiredSkillValue;
            HeroSkillValue = heroSkillValue;
            HeroHasAlternative = heroHasAlternative;
        }

        public string OwnedPerkId { get; }

        public string AlternativePerkId { get; }

        /// <summary>Display name of the alternative, used in the preview and the log.</summary>
        public string AlternativePerkName { get; }

        public string SkillId { get; }

        /// <summary>Skill level of the milestone this pair belongs to.</summary>
        public int RequiredSkillValue { get; }

        public int HeroSkillValue { get; }

        public bool HeroHasAlternative { get; }
    }
}
