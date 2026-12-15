using System.Collections.Generic;
using CompanionSuite.Equip;
using CompanionSuite.Shopping;
using TaleWorlds.Core;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// What <see cref="MarketGateway"/> read for one leader in one town: the planner input plus the exact
    /// vanilla element behind every offer and worn item, so the executed purchase hits the same roster row
    /// (item and modifier) the planner priced.
    /// </summary>
    public sealed class MarketSnapshot
    {
        // Keyed by reference: two offers can share an item id (same item, different modifiers).
        private readonly Dictionary<MarketOffer, EquipmentElement> _offerElements =
            new Dictionary<MarketOffer, EquipmentElement>();

        private readonly Dictionary<WornItem, EquipmentIndex> _wornSlots = new Dictionary<WornItem, EquipmentIndex>();

        private readonly List<MarketOffer> _offers = new List<MarketOffer>();
        private readonly Dictionary<EquipSlot, WornItem> _wornArmor = new Dictionary<EquipSlot, WornItem>();
        private readonly List<WornItem> _wornWeapons = new List<WornItem>();

        /// <summary>Gold the town held when the snapshot was read; resale cannot exceed it (review W4).</summary>
        public int TownGold { get; internal set; } = int.MaxValue;

        public IReadOnlyList<MarketOffer> Offers
        {
            get { return _offers; }
        }

        public IReadOnlyDictionary<EquipSlot, WornItem> WornArmor
        {
            get { return _wornArmor; }
        }

        public IReadOnlyList<WornItem> WornWeapons
        {
            get { return _wornWeapons; }
        }

        internal void AddOffer(MarketOffer offer, EquipmentElement element)
        {
            _offers.Add(offer);
            _offerElements[offer] = element;
        }

        internal void AddWornArmor(EquipSlot slot, WornItem worn, EquipmentIndex index)
        {
            _wornArmor[slot] = worn;
            _wornSlots[worn] = index;
        }

        internal void AddWornWeapon(WornItem worn, EquipmentIndex index)
        {
            _wornWeapons.Add(worn);
            _wornSlots[worn] = index;
        }

        /// <summary>The roster element behind an offer the planner returned.</summary>
        public bool TryGetElement(MarketOffer offer, out EquipmentElement element)
        {
            if (offer != null && _offerElements.TryGetValue(offer, out element))
            {
                return true;
            }

            element = EquipmentElement.Invalid;
            return false;
        }

        /// <summary>The equipment slot a worn item the planner returned is sitting in.</summary>
        public bool TryGetSlot(WornItem worn, out EquipmentIndex index)
        {
            if (worn != null && _wornSlots.TryGetValue(worn, out index))
            {
                return true;
            }

            index = EquipmentIndex.None;
            return false;
        }
    }
}
