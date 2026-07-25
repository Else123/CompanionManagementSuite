namespace CompanionSuite.Core
{
    /// <summary>
    /// Party support roles the suite assigns. Maps onto vanilla <c>PartyRole</c> in the integration
    /// layer. Deliberately limited to the four land roles; the naval roles that ship with War Sails
    /// (FirstMate, Navigator) are a separate concern and not assigned here.
    /// </summary>
    public enum PartySupportRole
    {
        Scout = 0,
        Quartermaster = 1,
        Engineer = 2,
        Surgeon = 3,
    }
}
