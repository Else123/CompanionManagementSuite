using System;
using CompanionSuite.Equip;

namespace CompanionSuite.Shopping
{
    /// <summary>An item the hero currently wears/carries and what the town would pay for it.</summary>
    public sealed class WornItem
    {
        public WornItem(ItemView item, int resalePrice)
        {
            if (item == null)
            {
                throw new ArgumentNullException("item");
            }

            Item = item;
            ResalePrice = resalePrice;
        }

        public ItemView Item { get; }

        /// <summary>Gold the town pays if the item is replaced and sold back.</summary>
        public int ResalePrice { get; }
    }
}
