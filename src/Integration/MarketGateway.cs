using CompanionSuite.Diagnostics;
using CompanionSuite.Equip;
using CompanionSuite.Shopping;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
// Vanilla also defines an ItemCategory (trade goods); alias ours to keep both usable here.
using ItemCategory = CompanionSuite.Equip.ItemCategory;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// The only place market shopping moves gold or items between a party leader and a town.
    /// <para>
    /// Ledger rule (D1): allowance gold stays with the player until the moment of a purchase. Every unit
    /// is pre-funded from the player with its exact price, bought by the leader through the vanilla trade
    /// action, and any difference is reconciled so the leader's own <see cref="Hero.Gold"/> (the party's
    /// wage purse) ends exactly where it started. Sale proceeds go straight back to the player.
    /// </para>
    /// <para>
    /// D17: items only ever transit the leader's own party roster; the player's
    /// <c>MobileParty.MainParty.ItemRoster</c> is never touched.
    /// </para>
    /// </summary>
    public sealed class MarketGateway
    {
        private static readonly EquipSlot[] ArmorSlots =
        {
            EquipSlot.Head, EquipSlot.Body, EquipSlot.Leg, EquipSlot.Gloves,
            EquipSlot.Cape, EquipSlot.Mount, EquipSlot.MountHarness,
        };

        /// <summary>
        /// Reads the town's equipment stock with current buy prices, the leader's own party loot (price 0)
        /// and the leader's worn gear with its resale price into one planner-ready snapshot.
        /// </summary>
        public MarketSnapshot Read(Settlement settlement, Hero leader)
        {
            var snapshot = new MarketSnapshot();
            snapshot.TownGold = TownGold(settlement);
            MobileParty party = leader.PartyBelongedTo;
            Town town = settlement.Town;

            ItemRoster stock = settlement.ItemRoster;
            for (int i = 0; i < stock.Count; i++)
            {
                ItemRosterElement row = stock.GetElementCopyAtIndex(i);
                EquipmentElement element = row.EquipmentElement;
                if (row.Amount <= 0 || !IsEquipment(element.Item))
                {
                    continue;
                }

                int price = town.GetItemPrice(element, party, false);
                snapshot.AddOffer(new MarketOffer(ItemViewMapper.ToView(element), price, OfferSource.TownMarket), element);
            }

            ItemRoster loot = party.ItemRoster;
            for (int i = 0; i < loot.Count; i++)
            {
                ItemRosterElement row = loot.GetElementCopyAtIndex(i);
                EquipmentElement element = row.EquipmentElement;
                if (row.Amount <= 0 || !IsEquipment(element.Item))
                {
                    continue;
                }

                snapshot.AddOffer(new MarketOffer(ItemViewMapper.ToView(element), 0, OfferSource.PartyLoot), element);
            }

            Equipment equipment = leader.BattleEquipment;
            foreach (EquipSlot slot in ArmorSlots)
            {
                EquipmentIndex index = ItemViewMapper.ToEquipmentIndex(slot);
                EquipmentElement worn = equipment.GetEquipmentFromSlot(index);
                if (!worn.IsEmpty)
                {
                    snapshot.AddWornArmor(slot, ToWorn(town, party, worn), index);
                }
            }

            for (int slot = 0; slot < LeaderEquipApplier.MaxWeaponSlots; slot++)
            {
                var index = (EquipmentIndex)((int)EquipmentIndex.Weapon0 + slot);
                EquipmentElement worn = equipment.GetEquipmentFromSlot(index);
                if (!worn.IsEmpty)
                {
                    snapshot.AddWornWeapon(ToWorn(town, party, worn), index);
                }
            }

            return snapshot;
        }

        /// <summary>Current price of one unit the leader would pay the town.</summary>
        public int CurrentBuyPrice(Settlement settlement, Hero leader, EquipmentElement element)
        {
            return settlement.Town.GetItemPrice(element, leader.PartyBelongedTo, false);
        }

        /// <summary>Current price the town pays for one unit of the element.</summary>
        public int CurrentSellPrice(Settlement settlement, Hero leader, EquipmentElement element)
        {
            return settlement.Town.GetItemPrice(element, leader.PartyBelongedTo, true);
        }

        /// <summary>Gold the town can pay out right now.</summary>
        public static int TownGold(Settlement settlement)
        {
            return settlement.SettlementComponent.Gold;
        }

        /// <summary>Whether the town still has at least one unit of exactly this element (item and modifier).</summary>
        public static bool InStock(ItemRoster roster, EquipmentElement element)
        {
            int index = roster.FindIndexOfElement(element);
            return index >= 0 && roster.GetElementNumber(index) > 0;
        }

        /// <summary>
        /// Buys one unit for the leader into the leader's party roster, paid from the player's purse.
        /// Fails without moving anything if the unit is gone or the player cannot pay it without dropping
        /// below <paramref name="playerReserve"/>. <paramref name="paid"/> is the player's actual gold delta.
        /// </summary>
        public bool TryBuyUnit(Settlement settlement, Hero leader, EquipmentElement element, int playerReserve, out int paid, out string failure)
        {
            paid = 0;
            failure = null;
            Hero player = Hero.MainHero;
            MobileParty party = leader.PartyBelongedTo;

            if (!InStock(settlement.ItemRoster, element))
            {
                failure = "no longer in stock: " + element.Item.StringId;
                return false;
            }

            int price = CurrentBuyPrice(settlement, leader, element);
            if (player.Gold - price < playerReserve)
            {
                failure = "player cannot fund " + element.Item.StringId + " (" + price + " gold) above the reserve of " + playerReserve;
                return false;
            }

            int leaderBefore = leader.Gold;
            int playerBefore = player.Gold;

            try
            {
                GiveGoldAction.ApplyBetweenCharacters(player, leader, price, true);
                // First argument is the SELLER, second the BUYER (vanilla parameter names are misleading).
                SellItemsAction.Apply(settlement.Party, party.Party, new ItemRosterElement(element, 1), 1, settlement);
            }
            finally
            {
                // Also after a fault: the pre-funded gold must not stay with the leader.
                Reconcile(leader, leaderBefore, playerReserve, "buy " + element.Item.StringId);
            }

            paid = playerBefore - player.Gold;
            SuiteLog.Detail("bought " + Describe(element) + " for " + price + " (player paid " + paid + ")");
            return true;
        }

        /// <summary>
        /// Sells one unit from the leader's party roster to the town and passes the proceeds to the player.
        /// False if the item is not in the leader's roster; <paramref name="received"/> is the player's actual gold delta.
        /// </summary>
        public bool TrySellUnit(Settlement settlement, Hero leader, EquipmentElement element, out int received)
        {
            received = 0;
            MobileParty party = leader.PartyBelongedTo;
            if (!InStock(party.ItemRoster, element))
            {
                SuiteLog.Warn("cannot sell " + Describe(element) + " - not in " + leader.Name + "'s party roster");
                return false;
            }

            // A town cannot pay out gold it does not have; vanilla would hand the leader the full price anyway
            // and clamp the town at 0, creating gold from nothing. Keep the item instead.
            int offered = CurrentSellPrice(settlement, leader, element);
            if (TownGold(settlement) < offered)
            {
                SuiteLog.Warn("cannot sell " + Describe(element) + " - " + settlement.Name + " holds "
                    + TownGold(settlement) + " gold, the price is " + offered);
                return false;
            }

            Hero player = Hero.MainHero;
            int leaderBefore = leader.Gold;
            int playerBefore = player.Gold;

            try
            {
                // Seller first: the leader's party sells to the town.
                SellItemsAction.Apply(party.Party, settlement.Party, new ItemRosterElement(element, 1), 1, settlement);
            }
            finally
            {
                Reconcile(leader, leaderBefore, CompanionSuite.Allowance.AllowanceSettings.Current.PlayerMinimumReserve, "sell " + element.Item.StringId);
            }

            received = player.Gold - playerBefore;
            SuiteLog.Detail("sold " + Describe(element) + " to the town (player received " + received + ")");
            return true;
        }

        /// <summary>
        /// Safety net after a fault: returns any gold the leader holds above <paramref name="target"/> to the
        /// player, and tops up a shortfall from the player only if that keeps the player at or above
        /// <paramref name="playerReserve"/>; otherwise the shortfall is logged.
        /// </summary>
        public static void RestoreLeaderGold(Hero leader, int target, int playerReserve)
        {
            int drift = leader.Gold - target;
            if (drift > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(leader, Hero.MainHero, drift, true);
            }
            else if (drift < 0)
            {
                int shortfall = -drift;
                if (Hero.MainHero.Gold - shortfall >= playerReserve)
                {
                    GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, leader, shortfall, true);
                }
                else
                {
                    SuiteLog.Warn("leader is " + shortfall + " gold short and the reserve of " + playerReserve + " forbids a top-up");
                }
            }

            if (leader.Gold != target)
            {
                SuiteLog.Warn("leader gold " + leader.Gold + " after restore, expected " + target);
            }
        }

        /// <summary>
        /// Puts the leader's gold back to <paramref name="target"/>: surplus goes to the player, a shortfall
        /// is topped up from the player. Gold transfers clamp silently, so the result is re-read and logged.
        /// </summary>
        private static void Reconcile(Hero leader, int target, int playerReserve, string what)
        {
            int drift = leader.Gold - target;
            if (drift > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(leader, Hero.MainHero, drift, true);
            }
            else if (drift < 0)
            {
                int shortfall = -drift;
                if (Hero.MainHero.Gold - shortfall >= playerReserve)
                {
                    SuiteLog.Warn("    " + what + ": leader paid " + shortfall + " more than pre-funded - topping up from the player");
                    GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, leader, shortfall, true);
                }
                else
                {
                    SuiteLog.Warn("    " + what + ": leader is " + shortfall + " gold short and the reserve of " + playerReserve + " forbids a top-up");
                }
            }

            if (leader.Gold != target)
            {
                SuiteLog.Warn("    " + what + ": leader gold " + leader.Gold + " after reconcile, expected " + target);
            }
        }

        private static WornItem ToWorn(Town town, MobileParty party, EquipmentElement worn)
        {
            return new WornItem(ItemViewMapper.ToView(worn), town.GetItemPrice(worn, party, true));
        }

        /// <summary>Armor, weapons, ammo, shields, riding mounts and harness; no trade goods, pack animals or livestock.</summary>
        private static bool IsEquipment(ItemObject item)
        {
            if (item == null || ItemViewMapper.CategoryOf(item) == ItemCategory.Other)
            {
                return false;
            }

            return item.ItemType != ItemObject.ItemTypeEnum.Horse
                || (item.HorseComponent != null && item.HorseComponent.IsMount);
        }

        internal static string Describe(EquipmentElement element)
        {
            if (element.Item == null)
            {
                return "(empty)";
            }

            return element.ItemModifier != null
                ? element.Item.StringId + " [" + element.ItemModifier.StringId + "]"
                : element.Item.StringId;
        }
    }
}
