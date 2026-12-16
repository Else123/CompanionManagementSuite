using CompanionSuite.Equip;

namespace CompanionSuite.Core
{
    /// <summary>
    /// The switch for the player's automatic armor (T-0630). A plain static like the other settings the MCM
    /// bridge fills; default OFF. Every path that could touch the player's gear checks this first.
    /// </summary>
    public static class PlayerArmorSettings
    {
        public static bool Enabled { get; set; }
    }

    /// <summary>What an on-demand equip does for the player's own hero. There is deliberately no "full" value.</summary>
    public enum ManualPlayerEquip
    {
        /// <summary>The switch is off: the player's gear is not touched.</summary>
        Skip,

        /// <summary>The switch is on: only the armor-only pass with the hand locks.</summary>
        ArmorOnly,
    }

    /// <summary>Why the mod leaves a player armor slot alone, and the "is it a real upgrade" rule. Engine-free.</summary>
    public static class PlayerArmorRules
    {
        public const string SwitchOff = "switch off";
        public const string LockedByHand = "locked: changed by hand";
        public const string ItemLockedInInventory = "item locked in inventory";
        public const string NothingBetter = "nothing better";

        /// <summary>
        /// What an on-demand equip (the "Equip now" commands) may do for the player's own hero: never the full
        /// companion equip (weapons, horse), only the armor-only path, and only while the switch is on.
        /// </summary>
        public static ManualPlayerEquip ManualPath(bool switchOn)
        {
            return switchOn ? ManualPlayerEquip.ArmorOnly : ManualPlayerEquip.Skip;
        }

        /// <summary>
        /// The first reason that stops the mod from changing the slot, or null when it may swap. Order matters:
        /// the switch beats everything, then the hand lock, then the vanilla inventory lock of the worn item.
        /// </summary>
        public static string SkipReason(bool switchOn, bool lockedByHand, bool wornLockedInInventory, bool hasUpgrade)
        {
            if (!switchOn)
            {
                return SwitchOff;
            }

            if (lockedByHand)
            {
                return LockedByHand;
            }

            if (wornLockedInInventory)
            {
                return ItemLockedInInventory;
            }

            return hasUpgrade ? null : NothingBetter;
        }

        /// <summary>
        /// Never downgrade: a chosen piece replaces a worn one only when it is strictly better (higher
        /// effectiveness, or equal effectiveness and a higher tier - no id tie-break, so equal pieces never
        /// churn). The same item replaces itself only as a strictly better modifier variant. An empty slot
        /// (<paramref name="worn"/> null) takes any piece.
        /// </summary>
        public static bool IsUpgrade(ItemView worn, float wornModifierRank, ItemView chosen, float chosenModifierRank)
        {
            if (chosen == null)
            {
                return false;
            }

            if (worn == null)
            {
                return true;
            }

            if (string.Equals(worn.ItemId, chosen.ItemId, System.StringComparison.Ordinal))
            {
                return chosenModifierRank > wornModifierRank;
            }

            if (chosen.Effectiveness != worn.Effectiveness)
            {
                return chosen.Effectiveness > worn.Effectiveness;
            }

            return chosen.Tier > worn.Tier;
        }
    }
}
