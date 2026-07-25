namespace CompanionSuite.Equip
{
    /// <summary>
    /// Armor and mount equipment slots (game-free). Weapon slots are handled separately as an ordered
    /// list that fills vanilla Weapon0..Weapon3. Maps 1:1 to vanilla EquipmentIndex in the integration layer.
    /// </summary>
    public enum EquipSlot
    {
        Head,
        Body,
        Leg,
        Gloves,
        Cape,
        Mount,
        MountHarness,
    }
}
