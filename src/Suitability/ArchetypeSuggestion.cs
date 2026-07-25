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
        {
            Archetype = archetype;
            Reason = reason;
        }

        public CombatArchetype Archetype { get; }

        public string Reason { get; }
    }
}
