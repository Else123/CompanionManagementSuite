namespace CompanionSuite.Trips
{
    /// <summary>Why an order to go on a shopping trip was refused; the UI maps each value to a localised text.</summary>
    public enum TripRefusal
    {
        None,
        AllowanceOff,
        NotLeader,
        InMainParty,
        NoAccount,
        ShoppingOff,
        AlreadyOnTrip,
        InArmy,
        InBattle,
        InSiege,
        NoTown,
        NoRoute,
        Error,
    }
}
