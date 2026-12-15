using System;
using CompanionSuite.Equip;

namespace CompanionSuite.Shopping
{
    /// <summary>Where an offered item comes from.</summary>
    public enum OfferSource
    {
        /// <summary>Sold by the town market at a real price.</summary>
        TownMarket = 0,

        /// <summary>Already in the leader's own party inventory (loot); costs nothing (price 0).</summary>
        PartyLoot = 1,
    }

    /// <summary>An item the hero could acquire, with its buy price. Game-free.</summary>
    public sealed class MarketOffer
    {
        public MarketOffer(ItemView item, int buyPrice, OfferSource source)
        {
            if (item == null)
            {
                throw new ArgumentNullException("item");
            }

            Item = item;
            BuyPrice = buyPrice;
            Source = source;
        }

        public ItemView Item { get; }

        /// <summary>Gold to pay; 0 for <see cref="OfferSource.PartyLoot"/>.</summary>
        public int BuyPrice { get; }

        public OfferSource Source { get; }
    }
}
