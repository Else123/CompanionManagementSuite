using System.Collections.Generic;

namespace CompanionSuite.Development
{
    /// <summary>
    /// Tunables for hero development. Plain object so the pure logic stays game-free; the MCM layer
    /// writes into it. Defaults are the shipped behaviour.
    /// </summary>
    public sealed class DevelopmentSettings
    {
        /// <summary>Perk excluded by default: it changes battle outcomes rather than just strengthening a hero.</summary>
        public const string DoctorsOathPerkId = "MedicineDoctorsOath";

        public static DevelopmentSettings Current { get; set; } = new DevelopmentSettings();

        /// <summary>How far past a milestone the skill must be before the given-up perk is granted.</summary>
        public int PerkExcellenceSkillOffset { get; set; } = PerkExcellenceRule.DefaultSkillOffset;

        /// <summary>Whether the excellence rule runs at all.</summary>
        public bool PerkExcellenceEnabled { get; set; } = true;

        /// <summary>
        /// Perks the excellence rule must never grant. Pre-seeded with Doctor's Oath; the entry can be
        /// removed, which is the point of keeping this a list rather than a hard-coded rule.
        /// </summary>
        public HashSet<string> ExcludedPerkIds { get; } = new HashSet<string> { DoctorsOathPerkId };

        /// <summary>Vanilla's per-skill focus cap, used as the investment policy limit.</summary>
        public int FocusCapPerSkill { get; set; } = 5;

        /// <summary>Whether unspent focus points are spent automatically.</summary>
        public bool SpendFocusPoints { get; set; } = true;

        /// <summary>Whether unspent attribute points are spent automatically.</summary>
        public bool SpendAttributePoints { get; set; } = true;
    }
}
