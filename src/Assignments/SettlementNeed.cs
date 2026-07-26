namespace CompanionSuite.Assignments
{
    /// <summary>
    /// What a settlement currently needs most. A struggling town and a finished one want different
    /// governors: a place bleeding loyalty needs someone who can hold it together, a half-built one
    /// needs an engineer, and a settled, fully-developed town mainly wants economic upkeep.
    /// </summary>
    public sealed class SettlementNeed
    {
        /// <summary>Loyalty below this is treated as a problem that outranks economic optimisation.</summary>
        public const int LoyaltyConcernThreshold = 50;

        /// <summary>Below this share of buildings completed, construction speed still matters a lot.</summary>
        public const float DevelopedRatio = 0.75f;

        public SettlementNeed(float loyalty, float developmentRatio)
        {
            Loyalty = loyalty;
            DevelopmentRatio = developmentRatio;
        }

        /// <summary>Current loyalty, 0-100.</summary>
        public float Loyalty { get; }

        /// <summary>Share of the settlement's buildings that are at their maximum tier, 0-1.</summary>
        public float DevelopmentRatio { get; }

        public bool LoyaltyIsAProblem => Loyalty < LoyaltyConcernThreshold;

        public bool StillBeingBuiltUp => DevelopmentRatio < DevelopedRatio;

        /// <summary>
        /// A fully-developed, loyal settlement gains little from a governor, so it should not absorb
        /// one while other places or the party could use them.
        /// </summary>
        public bool NeedsGovernorLittle => !LoyaltyIsAProblem && !StillBeingBuiltUp;
    }
}
