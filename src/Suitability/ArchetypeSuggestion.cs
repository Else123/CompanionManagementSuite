using CompanionSuite.Core;

namespace CompanionSuite.Suitability
{
    /// <summary>
    /// A suggested combat archetype plus a short human-readable justification, which the UI
    /// surfaces as the badge tooltip ("suggested because Bow 180").
    /// </summary>
    public readonly struct ArchetypeSuggestion
    {
        public ArchetypeSuggestion(CombatArchetype archetype, string reason)
            : this(archetype, reason, null, 0, false, false)
        {
        }

        public ArchetypeSuggestion(
            CombatArchetype archetype, string reason, string skillId, int skillValue, bool mounted, bool kept)
        {
            Archetype = archetype;
            Reason = reason;
            SkillId = skillId;
            SkillValue = skillValue;
            Mounted = mounted;
            Kept = kept;
        }

        public CombatArchetype Archetype { get; }

        /// <summary>English log text; the UI builds its own localized text from the fields below.</summary>
        public string Reason { get; }

        /// <summary>The deciding weapon skill (a <see cref="Skills"/> id), or null when there is none.</summary>
        public string SkillId { get; }

        public int SkillValue { get; }

        /// <summary>The role rides a horse (cavalry or horse archer).</summary>
        public bool Mounted { get; }

        /// <summary>Hysteresis kept the current role although the plain suggestion differs.</summary>
        public bool Kept { get; }
    }
}
