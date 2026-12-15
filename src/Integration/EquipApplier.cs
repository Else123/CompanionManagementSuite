using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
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
        /// Returns the number of slots actually changed. <paramref name="trigger"/> only labels the
        /// per-change log line ("daily", "inventory", "manual").
        /// </summary>
        public int EquipHero(Hero hero, CombatArchetype archetype, string trigger = "manual")
        {
            ItemRoster roster = MobileParty.MainParty?.ItemRoster;
            if (hero == null || roster == null || archetype == CombatArchetype.Undefined)
            {
                SuiteLog.Skip("equip", hero != null ? hero.Name.ToString() : "(null hero)",
                    roster == null ? "no party inventory" : "archetype undefined");
                return 0;
            }

            SuiteLog.Section("Equip " + hero.Name + " as " + archetype);
            SuiteLog.Trace("inventory rows: " + roster.Count);

            Equipment equipment = hero.BattleEquipment;
            if (equipment == null)
            {
                SuiteLog.Skip("equip", hero.Name.ToString(), "no battle equipment");
                SuiteLog.EndSection("hero has no battle equipment - no changes");
                return 0;
            }

            var stats = new HeroStatsAdapter(hero);
            HashSet<string> locked = LockedItemIds();
            SuiteLog.Trace("locked item ids: " + locked.Count);
            LogHeroSkills(stats);
            LogCurrentEquipment(hero);

            int skippedLocked = 0;
            int skippedIrrelevant = 0;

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
                if (item == null || rosterElement.Amount <= 0)
                {
                    continue;
                }

                if (locked.Contains(item.StringId))
                {
                    skippedLocked++;
                    SuiteLog.Trace("locked, ignored: " + Describe(element) + " x" + rosterElement.Amount);
                    continue;
                }

                ItemView view = ItemViewMapper.ToView(item);
                if (view.Category == ItemCategory.Other)
                {
                    skippedIrrelevant++;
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

                    SuiteLog.Trace("better variant of " + item.StringId + ": " + Describe(element)
                        + " replaces " + Describe(known) + " as candidate");
                    elementsById[item.StringId] = element;
                    continue;
                }

                elementsById[item.StringId] = element;
                candidates.Add(view);
            }

            // What the hero already wears must compete with the inventory. Without this the selector
            // only ever sees stored items and will swap a better worn piece for a worse stored one -
            // and because the displaced item lands back in the roster, repeated passes never settle.
            int wornAdded = AddWornAsCandidates(equipment, elementsById, candidates);

            SuiteLog.Trace("usable candidates: " + candidates.Count
                + " (" + wornAdded + " currently worn, skipped: " + skippedLocked + " locked, "
                + skippedIrrelevant + " not equippable)");
            LogCandidates(candidates, stats);

            if (candidates.Count == 0)
            {
                SuiteLog.Skip("equip", hero.Name.ToString(), "nothing usable in the inventory");
                SuiteLog.EndSection("nothing usable in the inventory - no changes");
                return 0;
            }

            int changed = 0;

            IReadOnlyDictionary<EquipSlot, ItemView> armor = _armorSelector.SelectArmor(archetype, candidates, stats);
            SuiteLog.Trace("armor picks: " + armor.Count);
            foreach (KeyValuePair<EquipSlot, ItemView> pick in armor)
            {
                EquipmentIndex index = ItemViewMapper.ToEquipmentIndex(pick.Key);
                if (index == EquipmentIndex.None)
                {
                    SuiteLog.Trace(pick.Key + ": no vanilla slot mapping - skipped");
                    continue;
                }

                if (TrySwapSlot(equipment, index, pick.Value, elementsById, roster, pick.Key.ToString(), hero, archetype, trigger))
                {
                    changed++;
                }
            }

            IReadOnlyList<ItemView> weapons = _weaponSelector.SelectWeapons(archetype, candidates, stats);
            SuiteLog.Trace("weapon picks: " + weapons.Count);
            for (int slot = 0; slot < weapons.Count && slot < MaxWeaponSlots; slot++)
            {
                var index = (EquipmentIndex)((int)EquipmentIndex.Weapon0 + slot);
                if (TrySwapSlot(equipment, index, weapons[slot], elementsById, roster, "Weapon" + slot, hero, archetype, trigger))
                {
                    changed++;
                }
            }

            if (changed == 0)
            {
                SuiteLog.Skip("equip", hero.Name.ToString(), "already wearing the best available (" + archetype + ")");
            }

            SuiteLog.EndSection(changed + " slot(s) changed for " + hero.Name);
            return changed;
        }

        /// <summary>
        /// Put the chosen item into a slot, returning the displaced one to the inventory.
        /// No-op when the slot already holds that item, so re-running is idempotent.
        /// </summary>
        private static bool TrySwapSlot(
            Hero hero,
            CombatArchetype archetype,
            Equipment equipment,
            EquipmentIndex index,
            ItemView chosen,
            Dictionary<string, EquipmentElement> elementsById,
            ItemRoster roster,
            string slotLabel,
            Hero hero,
            CombatArchetype archetype,
            string trigger)
        {
            if (!elementsById.TryGetValue(chosen.ItemId, out EquipmentElement element) || element.Item == null)
            {
                SuiteLog.Trace(slotLabel + ": chosen item " + chosen.ItemId + " no longer in candidate map - skipped");
                return false;
            }

            EquipmentElement current = equipment.GetEquipmentFromSlot(index);
            if (current.IsEqualTo(element))
            {
                SuiteLog.Trace(slotLabel + ": already wearing " + Describe(element) + " - no change");
                return false;
            }

            // Same item in another modifier variant: only a strictly better variant replaces the worn one,
            // otherwise "Fine X" worn and plain "X" stored would swap back and forth every pass.
            if (current.Item != null && !ItemRanking.ReplacesWorn(
                current.Item.StringId, ModifierRank(current), element.Item.StringId, ModifierRank(element)))
            {
                SuiteLog.Detail(slotLabel + ": worn " + Describe(current) + " is not worse than "
                    + Describe(element) + " - no change");
                return false;
            }

            // The exact element must still be in stock: an earlier slot in this same pass may have
            // taken the last one. Checking the element (not just the item) keeps the deduction below
            // guaranteed to hit an existing roster row.
            int stockIndex = roster.FindIndexOfElement(element);
            if (stockIndex < 0 || roster.GetElementNumber(stockIndex) <= 0)
            {
                // Either another slot took the last one this pass, or the pick is a piece the hero
                // already wears in a different slot - in both cases there is nothing to take.
                SuiteLog.Trace(slotLabel + ": " + Describe(element)
                    + " not available in the inventory (already worn or taken earlier this pass) - skipped");
                return false;
            }

            int stockBefore = roster.GetElementNumber(stockIndex);
            int displacedBefore = current.Item != null ? CountOf(roster, current) : 0;

            // Return the displaced item first, then take the new one: if anything went wrong in
            // between, the party would be up an item rather than silently down one.
            if (current.Item != null)
            {
                roster.AddToCounts(current, 1);
            }

            roster.AddToCounts(element, -1);
            equipment.AddEquipmentToSlotWithoutAgent(index, element);

            int stockAfter = CountOf(roster, element);
            int displacedAfter = current.Item != null ? CountOf(roster, current) : 0;

            SuiteLog.Decision("equip", hero.Name.ToString(),
                archetype + ", eff " + chosen.Effectiveness.ToString("0.#", CultureInfo.InvariantCulture)
                    + ", tier " + chosen.Tier,
                "swap " + slotLabel,
                current.Item != null ? Describe(current) : "(empty)",
                Describe(element));
            SuiteLog.Count("equip", ProofOutcome.Changed);

            // One plain, greppable line per change: who, slot, old -> new, why.
            SuiteLog.Line("equip " + hero.Name + " | " + slotLabel + " | "
                + (current.Item != null ? Describe(current) : "(empty)") + " -> " + Describe(element)
                + " | " + trigger + ": better for " + archetype
                + " (eff " + chosen.Effectiveness.ToString("0.#", CultureInfo.InvariantCulture)
                + ", tier " + chosen.Tier + ")");

            // Inventory bookkeeping, spelled out so a dupe or a vanished item is obvious in review:
            // the equipped item must drop by exactly one, the displaced one must rise by exactly one.
            SuiteLog.Trace("    inventory: " + element.Item.StringId + " " + stockBefore + " -> " + stockAfter
                + (current.Item != null
                    ? " | " + current.Item.StringId + " " + displacedBefore + " -> " + displacedAfter
                    : " | nothing displaced"));

            if (stockAfter != stockBefore - 1)
            {
                SuiteLog.Warn("    equipped item count changed by " + (stockAfter - stockBefore)
                    + ", expected -1 - possible duplication");
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }

            if (current.Item != null && displacedAfter != displacedBefore + 1)
            {
                SuiteLog.Warn("    displaced item count changed by " + (displacedAfter - displacedBefore)
                    + ", expected +1 - possible item loss");
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }

            return true;
        }

        /// <summary>
        /// Adds the hero's currently equipped items to the candidate pool so a swap only happens when
        /// the inventory genuinely holds something better. Worn items are not in the roster, so they
        /// are never deducted - <see cref="TrySwapSlot"/> leaves them where they are.
        /// </summary>
        private static int AddWornAsCandidates(
            Equipment equipment,
            Dictionary<string, EquipmentElement> elementsById,
            List<ItemView> candidates)
        {
            int added = 0;
            foreach (EquipmentIndex index in LoggedSlots())
            {
                EquipmentElement worn = equipment.GetEquipmentFromSlot(index);
                if (worn.Item == null || elementsById.ContainsKey(worn.Item.StringId))
                {
                    continue;
                }

                ItemView view = ItemViewMapper.ToView(worn.Item);
                if (view.Category == ItemCategory.Other)
                {
                    continue;
                }

                elementsById[worn.Item.StringId] = worn;
                candidates.Add(view);
                added++;
            }

            return added;
        }

        private static int CountOf(ItemRoster roster, EquipmentElement element)
        {
            int index = roster.FindIndexOfElement(element);
            return index >= 0 ? roster.GetElementNumber(index) : 0;
        }

        /// <summary>Item name including its modifier, so "Fine" vs plain variants are distinguishable.</summary>
        private static string Describe(EquipmentElement element)
        {
            if (element.Item == null)
            {
                return "(empty)";
            }

            string modifier = element.ItemModifier != null ? "{" + element.ItemModifier.Name + "} " : string.Empty;
            return modifier + element.Item.Name + " [" + element.Item.StringId + "]";
        }

        /// <summary>
        /// Lists the candidate pool per category, best first, so a pick can be judged against the
        /// alternatives it beat. Long tails are truncated - the top few are what the choice turns on.
        /// </summary>
        private static void LogCandidates(List<ItemView> candidates, HeroStatsAdapter stats)
        {
            if (!SuiteLog.DebugTrace)
            {
                return;
            }

            const int shownPerCategory = 5;
            foreach (IGrouping<ItemCategory, ItemView> group in candidates.GroupBy(c => c.Category))
            {
                List<ItemView> ranked = group
                    .OrderByDescending(c => c.Effectiveness)
                    .ThenByDescending(c => c.Tier)
                    .ToList();

                SuiteLog.Trace(group.Key + " (" + ranked.Count + "):");
                foreach (ItemView view in ranked.Take(shownPerCategory))
                {
                    string gate = string.Empty;
                    if (!string.IsNullOrEmpty(view.RequiredSkillId) && view.Difficulty > 0)
                    {
                        int heroSkill = stats.GetSkill(view.RequiredSkillId);
                        gate = "  requires " + view.RequiredSkillId + " " + view.Difficulty
                            + " (hero has " + heroSkill + ")"
                            + (heroSkill < view.Difficulty ? "  -> UNUSABLE" : string.Empty);
                    }

                    SuiteLog.Trace("    eff " + view.Effectiveness.ToString("0.#", CultureInfo.InvariantCulture)
                        + ", tier " + view.Tier + "  " + view.ItemId + gate);
                }

                if (ranked.Count > shownPerCategory)
                {
                    SuiteLog.Trace("    ... and " + (ranked.Count - shownPerCategory) + " more");
                }
            }
        }

        private static void LogHeroSkills(HeroStatsAdapter stats)
        {
            SuiteLog.Trace("skills: "
                + "1H " + stats.GetSkill(Suitability.Skills.OneHanded)
                + ", 2H " + stats.GetSkill(Suitability.Skills.TwoHanded)
                + ", Pole " + stats.GetSkill(Suitability.Skills.Polearm)
                + ", Bow " + stats.GetSkill(Suitability.Skills.Bow)
                + ", Xbow " + stats.GetSkill(Suitability.Skills.Crossbow)
                + ", Throw " + stats.GetSkill(Suitability.Skills.Throwing)
                + ", Ride " + stats.GetSkill(Suitability.Skills.Riding)
                + ", Ath " + stats.GetSkill(Suitability.Skills.Athletics));
        }

        private static void LogCurrentEquipment(Hero hero)
        {
            Equipment equipment = hero.BattleEquipment;
            if (equipment == null)
            {
                return;
            }

            var sb = new System.Text.StringBuilder("before: ");
            foreach (EquipmentIndex index in LoggedSlots())
            {
                EquipmentElement element = equipment.GetEquipmentFromSlot(index);
                if (element.Item != null)
                {
                    sb.Append(index).Append("=").Append(element.Item.Name).Append("  ");
                }
            }

            SuiteLog.Trace(sb.ToString());
        }

        private static IEnumerable<EquipmentIndex> LoggedSlots()
        {
            yield return EquipmentIndex.Weapon0;
            yield return EquipmentIndex.Weapon1;
            yield return EquipmentIndex.Weapon2;
            yield return EquipmentIndex.Weapon3;
            yield return EquipmentIndex.Head;
            yield return EquipmentIndex.Body;
            yield return EquipmentIndex.Leg;
            yield return EquipmentIndex.Gloves;
            yield return EquipmentIndex.Cape;
            yield return EquipmentIndex.Horse;
            yield return EquipmentIndex.HorseHarness;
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
