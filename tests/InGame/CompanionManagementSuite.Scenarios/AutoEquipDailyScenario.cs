using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using TestRig.Harness.Logic;
// Vanilla also defines an ItemCategory (trade goods); alias ours to keep both usable here.
using ItemCategory = CompanionSuite.Equip.ItemCategory;
using DailyEquipSummary = CompanionSuite.Equip.DailyEquipSummary;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// Q4: a freshly hired companion with no profile resolves to Equip Auto; the daily tick then moves a
    /// clearly better body armor from the party inventory onto it, returns the old piece, leaves a
    /// locked better helmet alone, never touches the player hero, logs an "equip ...: swap" decision line and shows exactly
    /// one summary line. A second call the same day (lock removed, better leg armor added) equips both
    /// and shows no second summary line - which also proves the lock was the only reason for the skip.
    /// </summary>
    public sealed class AutoEquipDailyScenario : IScenario
    {
        private const string WornItemId = "padded_leather_shirt";
        private const string BetterItemId = "lamellar_with_scale_skirt";
        private const string SummaryLogText = "equip-chat day";

        public string Id => "companion.auto-equip-daily";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            ItemObject worn = MBObjectManager.Instance.GetObject<ItemObject>(WornItemId);
            ItemObject better = MBObjectManager.Instance.GetObject<ItemObject>(BetterItemId);
            ItemObject helmet = FindBest(ItemObject.ItemTypeEnum.HeadArmor);
            ItemObject legs = FindBest(ItemObject.ItemTypeEnum.LegArmor);
            ctx.Check("setup.items", worn != null && better != null,
                WornItemId + " and " + BetterItemId + " exist",
                (worn != null ? "worn ok" : "worn missing") + ", " + (better != null ? "better ok" : "better missing"));
            ctx.Check("setup.items-gated", helmet != null && legs != null,
                "a head and a leg armor without skill gate exist",
                (helmet != null ? "helmet " + helmet.StringId : "no helmet") + ", " + (legs != null ? "legs " + legs.StringId : "no legs"));
            if (worn == null || better == null || helmet == null || legs == null)
            {
                yield break;
            }

            bool betterRanksHigher = better.Effectiveness > worn.Effectiveness;
            ctx.Check("setup.effectiveness", betterRanksHigher, BetterItemId + " Effectiveness > " + WornItemId,
                better.Effectiveness + " vs " + worn.Effectiveness);

            IViewDataTracker tracker = Campaign.Current.GetCampaignBehavior<IViewDataTracker>();
            ctx.Check("setup.locks-reachable", tracker != null, "IViewDataTracker behavior present", tracker != null ? "ok" : "null");

            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            MethodInfo dailyHandler = typeof(CompanionSuiteBehavior).GetMethod("OnDailyTick", BindingFlags.Instance | BindingFlags.NonPublic);
            ctx.Check("setup.daily-handler", dailyHandler != null, "CompanionSuiteBehavior.OnDailyTick found", dailyHandler != null ? "ok" : "null");

            ItemRoster roster = MobileParty.MainParty.ItemRoster;
            if (!betterRanksHigher || tracker == null || dailyHandler == null)
            {
                yield break;
            }

            List<string> originalLocks = (tracker.GetInventoryLocks() ?? Enumerable.Empty<string>()).ToList();
            string mainBefore = MainHeroEquipment();

            // Other companions must not compete for the items: park their profiles (put back in Restore).
            // A null entry means the hero had no stored profile before.
            var originalProfiles = new Dictionary<Hero, CompanionProfile>();
            Hero hero = null;
            var parkedGear = new List<KeyValuePair<EquipmentElement, int>>();
            int gearRowsAfter = -1;
            DailyEquipSummary previousSummary = null;
            try
            {
                // Earlier scenarios may have reported this game day already: give this one its own summary.
                previousSummary = CompanionFixture.SwapDailySummary(behavior, new DailyEquipSummary());
                ctx.Check("setup.fresh-summary", previousSummary != null, "CompanionSuiteBehavior._dailySummary replaced for the scenario",
                    previousSummary != null ? "ok" : "field not found");

                // Leftover gear from earlier scenarios is parked and put back in finally, not required to be absent.
                parkedGear = ParkGear(roster);
                ctx.Check("setup.parked-gear", true, "informational: gear rows parked from the main inventory",
                    DescribeParked(parkedGear));
                int gearRows = CountGearRows(roster);
                ctx.Check("setup.clean-inventory", gearRows == 0, "no armor, weapon or mount rows after parking", gearRows + " gear row(s)");
                if (gearRows != 0)
                {
                    yield break;
                }

                foreach (Hero other in behavior.ManagedHeroes().ToList())
                {
                    originalProfiles[other] = behavior.HasProfile(other) ? behavior.GetProfile(other) : null;
                    CompanionProfile parked = behavior.GetProfile(other);
                    parked.DefaultsApplied = true;
                    parked.EquipAutomation = AutomationLevel.Off;
                    behavior.SetProfile(other, parked);
                }

                hero = CompanionFixture.Hire(ctx, "Q4");
                if (!CompanionFixture.CheckJoined(ctx, hero, "Q4"))
                {
                    yield break;
                }

                // 1. No profile existed before the hire: the join hook must have produced the defaults.
                CompanionProfile profile = behavior.GetProfile(hero);
                ctx.Check("defaults.equip-auto", profile.EquipAutomation == AutomationLevel.Auto,
                    "Equip Auto after joining the clan", profile.EquipAutomation.ToString());
                ctx.Check("defaults.roles-auto", profile.PartyRoleAutomation == AutomationLevel.Auto,
                    "PartyRole Auto after joining the clan", profile.PartyRoleAutomation.ToString());
                ctx.Check("defaults.archetype-not-pinned", profile.ArchetypeSource == ValueSource.Suggested,
                    "archetype stays a live suggestion", profile.ArchetypeSource.ToString());
                if (profile.EquipAutomation != AutomationLevel.Auto)
                {
                    yield break;
                }

                CompanionFixture.ClearBattleEquipment(hero);
                hero.BattleEquipment.AddEquipmentToSlotWithoutAgent(EquipmentIndex.Body, new EquipmentElement(worn));
                CompanionFixture.SetSkill(hero, DefaultSkills.OneHanded, 100);

                // 2. A clearly better body armor, and a better helmet the player locked.
                roster.AddToCounts(better, 1);
                roster.AddToCounts(helmet, 1);
                tracker.SetInventoryLocks(originalLocks.Concat(new[] { helmet.StringId }).Distinct().ToList());

                yield return ScenarioStep.Ticks(1);

                int helmetBefore = CountOf(roster, helmet);
                int wornBefore = CountOf(roster, worn);
                int betterBefore = CountOf(roster, better);
                long logOffset = CompanionFixture.LogLength();

                // 3. The daily handler, invoked as the game's DailyTickEvent would.
                dailyHandler.Invoke(behavior, null);

                // 4. Checks.
                ItemObject body = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("equip.body", body != null && body.StringId == BetterItemId, BetterItemId,
                    body != null ? body.StringId : "(empty)");
                ctx.Check("inventory.better-taken", CountOf(roster, better) == betterBefore - 1,
                    BetterItemId + " " + betterBefore + " -> " + (betterBefore - 1), betterBefore + " -> " + CountOf(roster, better));
                ctx.Check("inventory.old-returned", CountOf(roster, worn) == wornBefore + 1,
                    WornItemId + " " + wornBefore + " -> " + (wornBefore + 1), wornBefore + " -> " + CountOf(roster, worn));

                ItemObject head = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Head).Item;
                bool lockedKept = CountOf(roster, helmet) == helmetBefore && head == null;
                ctx.Check("locked.not-taken", lockedKept, "locked " + helmet.StringId + " stays in the inventory, head slot empty",
                    "inventory " + helmetBefore + " -> " + CountOf(roster, helmet) + ", worn head " + (head != null ? head.StringId : "(empty)"));

                string mainAfter = MainHeroEquipment();
                ctx.Check("mainhero.unchanged", mainAfter == mainBefore, "MainHero equipment unchanged",
                    mainAfter == mainBefore ? "ok" : "changed");

                string appended = CompanionFixture.ReadLogSince(logOffset);
                string[] lines = appended == null ? new string[0] : appended.Split('\n');
                string heroName = hero.Name.ToString();
                bool equipLine = lines.Any(l => l.Contains("equip " + heroName + ": swap Body"));
                ctx.Check("log.equip-line", equipLine, "log has an 'equip " + heroName + ": swap Body' line",
                    appended == null ? "no mod log file" : (equipLine ? "ok" : "not found in " + appended.Length + " appended chars"));
                int summaries = lines.Count(l => l.Contains(SummaryLogText));
                ctx.Check("log.one-summary", summaries == 1, "exactly 1 '" + SummaryLogText + "' line", summaries.ToString());

                // 5. Second call, same day: the lock goes (control for locked.not-taken: the selector does
                // want the helmet) and a clearly better leg armor arrives. Both must be equipped, with no
                // further summary line.
                tracker.SetInventoryLocks(originalLocks);
                roster.AddToCounts(legs, 1);
                long secondOffset = CompanionFixture.LogLength();
                dailyHandler.Invoke(behavior, null);

                ItemObject headAfter = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Head).Item;
                ctx.Check("locked.control-taken-when-unlocked", headAfter != null && headAfter.StringId == helmet.StringId,
                    "helmet " + helmet.StringId + " worn once unlocked", headAfter != null ? headAfter.StringId : "(empty)");
                ItemObject legAfter = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Leg).Item;
                ctx.Check("equip.second-pass-item", legAfter != null && legAfter.StringId == legs.StringId,
                    "leg armor " + legs.StringId + " worn", legAfter != null ? legAfter.StringId : "(empty)");

                string second = CompanionFixture.ReadLogSince(secondOffset);
                int secondSummaries = second == null ? -1 : second.Split('\n').Count(l => l.Contains(SummaryLogText));
                ctx.Check("log.no-second-summary", secondSummaries == 0,
                    "no summary line on a second pass the same day", secondSummaries < 0 ? "no mod log file" : secondSummaries.ToString());

                string mainFinal = MainHeroEquipment();
                ctx.Check("mainhero.unchanged-final", mainFinal == mainBefore, "MainHero equipment unchanged after both passes",
                    mainFinal == mainBefore ? "ok" : "changed");
            }
            finally
            {
                // First, so a throwing restore below cannot leave the scenario's summary in place for later scenarios.
                if (previousSummary != null)
                {
                    CompanionFixture.SwapDailySummary(behavior, previousSummary);
                }

                // 6. Put everything back, synchronously: the hired hero and its profile, the test items, the
                // locks, the other profiles.
                Restore(behavior, tracker, roster, originalProfiles, originalLocks, hero, worn, better, helmet, legs);
                gearRowsAfter = CountGearRows(roster);
                UnparkGear(roster, parkedGear);
            }

            bool parkedBack = ParkedRestored(roster, parkedGear);
            ctx.Check("cleanup.parked-gear-restored", parkedBack, parkedGear.Count + " parked gear row(s) back with their amounts",
                parkedBack ? "ok" : "counts differ");

            if (hero == null)
            {
                yield break;
            }

            bool gone = hero.Clan != Clan.PlayerClan && !behavior.ManagedHeroes().Contains(hero) && !behavior.HasProfile(hero);
            ctx.Check("cleanup.companion-removed", gone, "hired companion left the clan, is not managed, has no profile",
                gone ? "ok" : "still present");
            bool locksBack = (tracker.GetInventoryLocks() ?? Enumerable.Empty<string>()).OrderBy(x => x).SequenceEqual(originalLocks.OrderBy(x => x));
            ctx.Check("cleanup.locks-restored", locksBack, "inventory locks as before", locksBack ? "ok" : "differ");
            ctx.Check("cleanup.inventory-clean", gearRowsAfter == 0, "no gear rows left (before the parked rows go back)", gearRowsAfter + " gear row(s)");
        }

        /// <summary>Removes every gear row from the roster and returns what was removed.</summary>
        private static List<KeyValuePair<EquipmentElement, int>> ParkGear(ItemRoster roster)
        {
            var parked = new List<KeyValuePair<EquipmentElement, int>>();
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement row = roster.GetElementCopyAtIndex(i);
                if (row.EquipmentElement.Item != null && ItemViewMapper.ToView(row.EquipmentElement.Item).Category != ItemCategory.Other)
                {
                    parked.Add(new KeyValuePair<EquipmentElement, int>(row.EquipmentElement, row.Amount));
                }
            }

            foreach (KeyValuePair<EquipmentElement, int> entry in parked)
            {
                roster.AddToCounts(entry.Key, -entry.Value);
            }

            return parked;
        }

        private static void UnparkGear(ItemRoster roster, List<KeyValuePair<EquipmentElement, int>> parked)
        {
            foreach (KeyValuePair<EquipmentElement, int> entry in parked)
            {
                roster.AddToCounts(entry.Key, entry.Value);
            }
        }

        private static bool ParkedRestored(ItemRoster roster, List<KeyValuePair<EquipmentElement, int>> parked)
        {
            if (CountGearRows(roster) != parked.Count)
            {
                return false;
            }

            foreach (KeyValuePair<EquipmentElement, int> entry in parked)
            {
                int index = roster.FindIndexOfElement(entry.Key);
                if (index < 0 || roster.GetElementNumber(index) != entry.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private static string DescribeParked(List<KeyValuePair<EquipmentElement, int>> parked)
        {
            return parked.Count == 0
                ? "none"
                : parked.Count + " row(s): " + string.Join(", ", parked.Select(p => p.Key.Item.StringId + " x" + p.Value));
        }

        /// <summary>Best item of a type with no skill gate, ties broken by id, so the choice is stable.</summary>
        private static ItemObject FindBest(ItemObject.ItemTypeEnum type)
        {
            return MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                .Where(i => i.ItemType == type && i.Difficulty == 0)
                .OrderByDescending(i => i.Effectiveness)
                .ThenBy(i => i.StringId, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static int CountGearRows(ItemRoster roster)
        {
            int rows = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                ItemObject item = roster.GetElementCopyAtIndex(i).EquipmentElement.Item;
                if (item != null && ItemViewMapper.ToView(item).Category != ItemCategory.Other)
                {
                    rows++;
                }
            }

            return rows;
        }

        private static string MainHeroEquipment()
        {
            var parts = new List<string>();
            for (int slot = 0; slot < (int)EquipmentIndex.NumEquipmentSetSlots; slot++)
            {
                EquipmentElement element = Hero.MainHero.BattleEquipment.GetEquipmentFromSlot((EquipmentIndex)slot);
                parts.Add(element.Item != null
                    ? element.Item.StringId + "/" + (element.ItemModifier != null ? element.ItemModifier.StringId : string.Empty)
                    : "-");
            }

            return string.Join(";", parts);
        }

        private static int CountOf(ItemRoster roster, ItemObject item)
        {
            int index = roster.FindIndexOfElement(new EquipmentElement(item));
            return index >= 0 ? roster.GetElementNumber(index) : 0;
        }

        /// <summary>
        /// Removes the hired hero, its profile, the worn items and every test item from the inventory,
        /// and puts back the locks and the parked profiles (heroes that had none get theirs removed).
        /// Synchronous, so it runs inside finally.
        /// </summary>
        private static void Restore(
            CompanionSuiteBehavior behavior,
            IViewDataTracker tracker,
            ItemRoster roster,
            Dictionary<Hero, CompanionProfile> originalProfiles,
            List<string> originalLocks,
            Hero hero,
            params ItemObject[] testItems)
        {
            tracker.SetInventoryLocks(originalLocks);

            if (hero != null)
            {
                CompanionFixture.ClearBattleEquipment(hero);
                if (hero.Clan == Clan.PlayerClan)
                {
                    RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, hero);
                }

                behavior.RemoveProfile(hero);
            }

            // The test items were absent after parking (setup.clean-inventory), so whatever is left goes.
            foreach (ItemObject item in testItems)
            {
                int left = CountOf(roster, item);
                if (left > 0)
                {
                    roster.AddToCounts(item, -left);
                }
            }

            foreach (KeyValuePair<Hero, CompanionProfile> entry in originalProfiles)
            {
                if (entry.Value == null)
                {
                    behavior.RemoveProfile(entry.Key);
                }
                else
                {
                    behavior.SetProfile(entry.Key, entry.Value);
                }
            }
        }
    }
}
