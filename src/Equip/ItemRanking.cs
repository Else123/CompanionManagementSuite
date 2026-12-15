namespace CompanionSuite.Equip
{
    /// <summary>
    /// The single rule for "is this item the better pick". Shared by the armour and weapon selectors so
    /// the two can never rank the same pair differently.
    /// </summary>
    public static class ItemRanking
    {
        /// <summary>
        /// Effectiveness decides, tier breaks a tie, and the item id breaks the remainder - the last
        /// step exists only so repeated passes over the same inventory always reach the same answer.
        /// </summary>
        public static bool IsBetter(ItemView candidate, ItemView current)
        {
            if (candidate.Effectiveness != current.Effectiveness)
            {
                return candidate.Effectiveness > current.Effectiveness;
            }

            if (candidate.Tier != current.Tier)
            {
                return candidate.Tier > current.Tier;
            }

            return string.CompareOrdinal(candidate.ItemId, current.ItemId) < 0;
        }

        /// <summary>
        /// Whether a chosen item may replace what the hero already wears in the slot. The selectors
        /// rank by item id only, so "Fine X" worn against plain "X" in the inventory looks like a tie to
        /// them; here the modifier decides: the same item replaces the worn one only as a strictly better
        /// variant. A different item was chosen on its merits and always replaces.
        /// </summary>
        /// <param name="wornModifierRank">Modifier rank of the worn variant (price multiplier; 1 = unmodified).</param>
        /// <param name="chosenModifierRank">Modifier rank of the chosen variant.</param>
        public static bool ReplacesWorn(string wornItemId, float wornModifierRank, string chosenItemId, float chosenModifierRank)
        {
            if (!string.Equals(wornItemId, chosenItemId, System.StringComparison.Ordinal))
            {
                return true;
            }

            return chosenModifierRank > wornModifierRank;
        }
    }
}
