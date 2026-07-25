using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Equip;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
// Vanilla also defines an ItemCategory (trade goods); alias ours to keep both usable here.
using ItemCategory = CompanionSuite.Equip.ItemCategory;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Applies a selected loadout to a hero's battle equipment, taking items out of the party
    /// inventory and returning whatever they displace. Every swap is inventory-neutral: an item
    /// leaves the roster only when the previously worn one goes back in, so the operation is
    /// reversible by simply re-running it with different choices.
    /// </summary>
    public sealed class EquipApplier
    {
        // Vanilla weapon slots Weapon0..Weapon3.
        private const int MaxWeaponSlots = 4;

        private readonly IArmorSelector _armorSelector;
        private readonly IWeaponSelector _weaponSelector;

        public EquipApplier(IArmorSelector armorSelector, IWeaponSelector weaponSelector)
        {
            _armorSelector = armorSelector;
            _weaponSelector = weaponSelector;
        }

        /// <summary>
        /// Equip one hero from the main party inventory according to its archetype.
        /// Returns the number of slots actually changed.
        /// </summary>
        public int EquipHero(Hero hero, CombatArchetype archetype)
        {
            ItemRoster roster = MobileParty.MainParty?.ItemRoster;
            if (hero == null || roster == null || archetype == CombatArchetype.Undefined)
            {
                return 0;
            }

            var stats = new HeroStatsAdapter(hero);
            HashSet<string> locked = LockedItemIds();

            // Snapshot the inventory as candidate views, keeping the exact roster element behind each
            // one. The element (item *plus* its modifier) is what the roster indexes on: deducting via
            // the bare ItemObject would look up a different, non-existent row and silently fail to
            // remove anything - duplicating the item - while also dropping the modifier's bonuses.
            var elementsById = new Dictionary<string, EquipmentElement>();
            var candidates = new List<ItemView>();
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement rosterElement = roster.GetElementCopyAtIndex(i);
                EquipmentElement element = rosterElement.EquipmentElement;
                ItemObject item = element.Item;
                if (item == null || rosterElement.Amount <= 0 || locked.Contains(item.StringId))
                {
                    continue;
                }

                ItemView view = ItemViewMapper.ToView(item);
                if (view.Category == ItemCategory.Other)
                {
                    continue;
                }

                // Several roster rows can share an item id (same item, different modifiers). Keep the
                // best-scoring row so the hero gets the "Fine" variant rather than the plain one.
                if (elementsById.TryGetValue(item.StringId, out EquipmentElement known))
                {
                    if (ModifierRank(element) <= ModifierRank(known))
                    {
                        continue;
                    }

                    elementsById[item.StringId] = element;
                    continue;
                }

                elementsById[item.StringId] = element;
                candidates.Add(view);
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            Equipment equipment = hero.BattleEquipment;
            if (equipment == null)
            {
                return 0;
            }

            int changed = 0;

            IReadOnlyDictionary<EquipSlot, ItemView> armor = _armorSelector.SelectArmor(archetype, candidates, stats);
            foreach (KeyValuePair<EquipSlot, ItemView> pick in armor)
            {
                EquipmentIndex index = ItemViewMapper.ToEquipmentIndex(pick.Key);
                if (index != EquipmentIndex.None && TrySwapSlot(equipment, index, pick.Value, elementsById, roster))
                {
                    changed++;
                }
            }

            IReadOnlyList<ItemView> weapons = _weaponSelector.SelectWeapons(archetype, candidates, stats);
            for (int slot = 0; slot < weapons.Count && slot < MaxWeaponSlots; slot++)
            {
                var index = (EquipmentIndex)((int)EquipmentIndex.Weapon0 + slot);
                if (TrySwapSlot(equipment, index, weapons[slot], elementsById, roster))
                {
                    changed++;
                }
            }

            return changed;
        }

        /// <summary>
        /// Put the chosen item into a slot, returning the displaced one to the inventory.
        /// No-op when the slot already holds that item, so re-running is idempotent.
        /// </summary>
        private static bool TrySwapSlot(
            Equipment equipment,
            EquipmentIndex index,
            ItemView chosen,
            Dictionary<string, EquipmentElement> elementsById,
            ItemRoster roster)
        {
            if (!elementsById.TryGetValue(chosen.ItemId, out EquipmentElement element) || element.Item == null)
            {
                return false;
            }

            EquipmentElement current = equipment.GetEquipmentFromSlot(index);
            if (current.IsEqualTo(element))
            {
                return false;
            }

            // The exact element must still be in stock: an earlier slot in this same pass may have
            // taken the last one. Checking the element (not just the item) keeps the deduction below
            // guaranteed to hit an existing roster row.
            int stockIndex = roster.FindIndexOfElement(element);
            if (stockIndex < 0 || roster.GetElementNumber(stockIndex) <= 0)
            {
                return false;
            }

            // Return the displaced item first, then take the new one: if anything went wrong in
            // between, the party would be up an item rather than silently down one.
            if (current.Item != null)
            {
                roster.AddToCounts(current, 1);
            }

            roster.AddToCounts(element, -1);
            equipment.AddEquipmentToSlotWithoutAgent(index, element);
            return true;
        }

        /// <summary>
        /// Ranks two roster rows of the same item so the better-modified one wins ("Fine" over plain,
        /// plain over "Rusty"). Unmodified items rank neutral.
        /// </summary>
        private static float ModifierRank(EquipmentElement element)
        {
            return element.ItemModifier?.PriceMultiplier ?? 1f;
        }

        /// <summary>
        /// Item ids the player locked in the inventory UI. Locked gear is never moved, so a
        /// deliberate manual choice always survives an automatic pass.
        /// </summary>
        private static HashSet<string> LockedItemIds()
        {
            var locked = new HashSet<string>();
            IViewDataTracker tracker = Campaign.Current?.GetCampaignBehavior<IViewDataTracker>();
            if (tracker == null)
            {
                return locked;
            }

            foreach (string id in tracker.GetInventoryLocks() ?? Enumerable.Empty<string>())
            {
                locked.Add(id);
            }

            return locked;
        }
    }
}
