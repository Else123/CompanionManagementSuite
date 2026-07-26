namespace CompanionSuite.Building
{
    /// <summary>
    /// What a building mainly does for a settlement, mapped from vanilla's BuildingEffectEnum by the
    /// integration layer. Coarse on purpose: the planner only has to answer "does this address what
    /// the town is short of right now".
    /// </summary>
    public enum BuildingFocus
    {
        Other = 0,
        Loyalty,
        Food,
        Prosperity,
        Construction,
        Security,
        Military,
    }
}
