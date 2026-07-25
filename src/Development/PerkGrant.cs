namespace CompanionSuite.Development
{
    /// <summary>A perk the excellence rule would grant, with the reasoning shown in the preview.</summary>
    public sealed class PerkGrant
    {
        public PerkGrant(string perkId, string perkName, string reason)
        {
            PerkId = perkId;
            PerkName = perkName;
            Reason = reason;
        }

        public string PerkId { get; }

        public string PerkName { get; }

        /// <summary>e.g. "Bow 100 >= milestone 50 + 50".</summary>
        public string Reason { get; }
    }
}
