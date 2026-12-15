using System;
using System.Collections.Generic;

namespace CompanionSuite.Shopping
{
    /// <summary>Ordered purchases (priority order) for one hero in one town.</summary>
    public sealed class ShoppingPlan
    {
        public ShoppingPlan(IReadOnlyList<Purchase> purchases)
        {
            if (purchases == null)
            {
                throw new ArgumentNullException("purchases");
            }

            Purchases = purchases;
            int total = 0;
            for (int i = 0; i < purchases.Count; i++)
            {
                total += purchases[i].NetCost;
            }

            TotalNetCost = total;
        }

        public IReadOnlyList<Purchase> Purchases { get; }

        /// <summary>Sum of <see cref="Purchase.NetCost"/> over all purchases.</summary>
        public int TotalNetCost { get; }
    }
}
