using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using CompanionSuite.UI.Gauntlet;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ObjectSystem;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;
// Vanilla also defines an ItemCategory (trade goods); alias ours to keep both usable here.
using ItemCategory = CompanionSuite.Equip.ItemCategory;
using EquipSlot = CompanionSuite.Equip.EquipSlot;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// T-0630: the player's automatic armor. With the MCM switch OFF the daily pass leaves the player's gear alone
    /// (and says so); with it ON a strictly better body armor from the party inventory goes on, the old piece goes
    /// back, and nothing but armor is touched; a body piece the player changed by hand is locked and skipped; the
    /// Release button of the Alt+A "Your character" view (a real click through the engine's hit test) clears the lock
    /// and the next pass equips the better armor; an item locked in the inventory is never taken. The pass is run
    /// through AutoEquipService.RunPlayerArmorPass (private, reached by reflection): the exact method the daily pass
    /// calls for the player, without the other heroes and without the daily summary line. Everything the scenario
    /// touches is snapshotted first and put back in the finally (restore first): the player's battle and civilian
    /// equipment, the whole main party inventory, the inventory locks, the MCM switch and the player's lock state.
    /// </summary>
    public sealed class PlayerArmorScenario : IScenario
    {
        private const string LowItemId = "padded_leather_shirt";
        private const string MidItemId = "lamellar_with_scale_skirt";
        private const int ScreenWaitTicks = 60;
        private const string Surface = "player detail";

        public string Id => "companion.player-armor";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            ItemObject low;
            ItemObject mid;
            ItemObject top;
            bool itemsOk = PickBodyArmors(out low, out mid, out top);
            ctx.Check("setup.items", itemsOk, "three ungated body armors with strictly rising effectiveness (low < mid < top)",
                itemsOk ? DescribeItems(low, mid, top) : "not found (low " + (low != null) + ", mid " + (mid != null) + ", top " + (top != null) + ")");

            IViewDataTracker tracker = Campaign.Current.GetCampaignBehavior<IViewDataTracker>();
            ctx.Check("setup.locks-reachable", tracker != null, "IViewDataTracker behavior present", tracker != null ? "ok" : "null");
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            MethodInfo pass = typeof(AutoEquipService).GetMethod("RunPlayerArmorPass", BindingFlags.Instance | BindingFlags.NonPublic);
            ctx.Check("setup.pass-hook", pass != null && SuiteServices.EquipService != null,
                "AutoEquipService.RunPlayerArmorPass(string) found and the service is set", pass != null ? "ok" : "method not found");
            if (!itemsOk || tracker == null || pass == null || SuiteServices.EquipService == null)
            {
                yield break;
            }

            Hero player = Hero.MainHero;
            string name = player.Name.ToString();
            ItemRoster roster = MobileParty.MainParty.ItemRoster;

            // Snapshot everything the scenario touches.
            EquipmentElement[] battleBefore = Snapshot(player.BattleEquipment);
            EquipmentElement[] civilianBefore = Snapshot(player.CivilianEquipment);
            List<KeyValuePair<EquipmentElement, int>> rosterBefore = SnapshotRoster(roster);
            List<string> locksBefore = (tracker.GetInventoryLocks() ?? Enumerable.Empty<string>()).ToList();
            bool switchBefore = PlayerArmorSettings.Enabled;
            string armorStateBefore = behavior.PlayerArmor.Serialize();
            ctx.Check("setup.snapshot", true, "informational: what is put back afterwards",
                rosterBefore.Count + " inventory row(s), " + locksBefore.Count + " inventory lock(s), switch "
                + (switchBefore ? "on" : "off") + ", lock state '" + armorStateBefore + "'");

            RosterVM windowVm = null;
            try
            {
                // Leftover gear in the inventory would compete with the test items: park it (the full snapshot puts it back).
                foreach (KeyValuePair<EquipmentElement, int> row in SnapshotRoster(roster))
                {
                    if (row.Key.Item != null && ItemViewMapper.ToView(row.Key.Item).Category != ItemCategory.Other)
                    {
                        roster.AddToCounts(row.Key, -row.Value);
                    }
                }

                int gearRows = CountGearRows(roster);
                ctx.Check("setup.clean-inventory", gearRows == 0, "no armor, weapon or mount rows after parking", gearRows + " gear row(s)");
                if (gearRows != 0)
                {
                    yield break;
                }

                // Known start: the low piece on the body, nothing remembered, nothing locked in the inventory.
                SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(low));
                behavior.PlayerArmor.Load(string.Empty);
                tracker.SetInventoryLocks(locksBefore);
                EquipmentElement[] baseline = Snapshot(player.BattleEquipment);
                EquipmentElement[] civilianBaseline = Snapshot(player.CivilianEquipment);
                yield return ScenarioStep.Ticks(1);

                // ---- (a) switch OFF: the player's gear is unchanged, with the skip line.
                PlayerArmorSettings.Enabled = false;
                roster.AddToCounts(mid, 1);
                SuiteLog.ResetSkips();
                long offsetA = CompanionFixture.LogLength();
                int changedA = RunPass(pass);
                string diffA = Diff(baseline, player.BattleEquipment, -1) ?? Diff(civilianBaseline, player.CivilianEquipment, -1);
                ctx.Check("a.off-gear-unchanged", changedA == 0 && diffA == null && CountOf(roster, mid) == 1,
                    "switch off: 0 slots changed, battle and civilian equipment identical, " + MidItemId + " still in the inventory",
                    changedA + " changed, " + (diffA ?? "equipment identical") + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logA = CompanionFixture.ReadLogSince(offsetA);
                bool skipA = HasLine(logA, "skip equip " + name + ": " + PlayerArmorRules.SwitchOff);
                ctx.Check("a.off-skip-line", skipA, "log has 'skip equip " + name + ": " + PlayerArmorRules.SwitchOff + "'", DescribeLog(logA, skipA));

                // ---- (b) switch ON: the body goes to the better piece, the old piece comes back, only armor is touched.
                PlayerArmorSettings.Enabled = true;
                SuiteLog.ResetSkips();
                long offsetB = CompanionFixture.LogLength();
                int changedB = RunPass(pass);
                ItemObject bodyB = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("b.on-body-swapped", changedB == 1 && bodyB == mid, "1 slot changed, body " + MidItemId,
                    changedB + " changed, body " + (bodyB != null ? bodyB.StringId : "(empty)"));
                ctx.Check("b.on-old-returned", CountOf(roster, low) == 1 && CountOf(roster, mid) == 0,
                    LowItemId + " back in the inventory (x1), " + MidItemId + " taken (x0)",
                    LowItemId + " x" + CountOf(roster, low) + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logB = CompanionFixture.ReadLogSince(offsetB);
                string swapPrefix = "equip " + name + ": swap Body [player, daily] (";
                bool swapB = Lines(logB).Any(l => l.Contains(swapPrefix) && l.Contains("[" + low.StringId + "] -> ") && l.Contains("[" + mid.StringId + "])"));
                ctx.Check("b.on-swap-line", swapB, "log has '" + swapPrefix + "... [" + low.StringId + "] -> ... [" + mid.StringId + "])'", DescribeLog(logB, swapB));
                string diffB = Diff(baseline, player.BattleEquipment, (int)EquipmentIndex.Body) ?? Diff(civilianBaseline, player.CivilianEquipment, -1);
                ctx.Check("b.on-only-body-changed", diffB == null,
                    "weapons, horse and every other slot of the battle set, and the civilian set, unchanged", diffB ?? "identical");

                // ---- (c) hand change: another body piece on the player, an even better one in the inventory: the body stays, locked.
                SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(low));
                roster.AddToCounts(low, -CountOf(roster, low));
                roster.AddToCounts(mid, 1);
                roster.AddToCounts(top, 1);
                SuiteLog.ResetSkips();
                long offsetC = CompanionFixture.LogLength();
                int changedC = RunPass(pass);
                ItemObject bodyC = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("c.hand-body-kept", changedC == 0 && bodyC == low && CountOf(roster, top) == 1,
                    "the hand-placed " + LowItemId + " stays, " + top.StringId + " stays in the inventory",
                    changedC + " changed, body " + (bodyC != null ? bodyC.StringId : "(empty)") + ", " + top.StringId + " x" + CountOf(roster, top));
                string logC = CompanionFixture.ReadLogSince(offsetC);
                string lockedLine = "skip equip " + name + " Body: " + PlayerArmorRules.LockedByHand;
                bool skipC = HasLine(logC, lockedLine);
                ctx.Check("c.hand-skip-line", skipC, "log has '" + lockedLine + "'", DescribeLog(logC, skipC));
                ctx.Check("c.hand-locked", behavior.PlayerArmor.IsLocked(EquipSlot.Body), "Body slot is locked", behavior.PlayerArmor.Serialize());

                // ---- (d) + (f) the Alt+A player detail: screenshot, then a real click on the Body "Release" button.
                Opened opened = new Opened();
                foreach (ScenarioStep step in OpenWindow(opened))
                {
                    yield return step;
                }

                ctx.Check("d.window-open", opened.Vm != null, "TopScreen is RosterGauntletScreen with a VM and the container widget",
                    opened.Vm != null ? "ok" : "not opened: " + ScreenManager.TopScreen);
                if (opened.Vm == null)
                {
                    yield break;
                }

                windowVm = opened.Vm;
                windowVm.ExecuteSelectPlayer();
                yield return ScenarioStep.Ticks(4);

                Widget detail = FindVisible(opened.Root, "PlayerDetail");
                Widget bodyRelease = opened.Root.FindChild("PlayerArmorReleaseBody", true);
                Widget releaseAll = opened.Root.FindChild("PlayerArmorReleaseAllButton", true);
                string otherVisible = string.Join(",", new[] { "Head", "Gloves", "Leg", "Cape" }
                    .Where(s => IsUsable(opened.Root.FindChild("PlayerArmorRelease" + s, true))));
                bool shown = detail != null && windowVm.ShowPlayerArmor && IsUsable(bodyRelease) && IsUsable(releaseAll) && otherVisible.Length == 0
                    && windowVm.PlayerArmorBody.IsLocked && windowVm.PlayerArmorBody.StateText.Contains("locked");
                ctx.Check("f.detail-shown", shown,
                    "player detail visible, switch line On, Body Release and Release all visible, no other slot has a Release button, Body state 'locked'",
                    "detail " + (detail != null) + ", armor list " + windowVm.ShowPlayerArmor + ", body release " + IsUsable(bodyRelease)
                    + ", release all " + IsUsable(releaseAll) + ", other release buttons '" + otherVisible + "', body state '" + windowVm.PlayerArmorBody.StateText
                    + "', status '" + windowVm.PlayerStatusText + "'");

                foreach (ScenarioStep step in ctx.Screenshot("player-detail-armor"))
                {
                    yield return step;
                }

                if (!IsUsable(bodyRelease))
                {
                    yield break;
                }

                long offsetD = CompanionFixture.LogLength();
                UiClickResult click = UiClick.Click(bodyRelease);
                ctx.Check("d.release-points-inside", click.PointInsideTarget, "the click point lies inside the Release button", click.Describe());
                ctx.Check("d.release-hit", click.HitTarget && click.Clicked, "the button itself takes the click (no child or sibling steals it)",
                    click.Describe() + " (button " + UiClick.Describe(bodyRelease) + ")");
                string logD = CompanionFixture.ReadLogSince(offsetD);
                bool clickLogged = HasLine(logD, "UI click: " + Surface + " release Body") && HasLine(logD, "UI result: " + Surface + " release Body: locked Body -> none locked");
                ctx.Check("d.release-logged", clickLogged, "log has the click and 'locked Body -> none locked' result", DescribeLog(logD, clickLogged));
                ctx.Check("d.release-lock-cleared", !behavior.PlayerArmor.IsLocked(EquipSlot.Body), "Body slot no longer locked",
                    "lock state '" + behavior.PlayerArmor.Serialize() + "'");
                yield return ScenarioStep.Ticks(3);
                bool bodyButtonGone = !IsUsable(bodyRelease) && !IsUsable(releaseAll) && !windowVm.ShowReleaseAll;
                ctx.Check("d.release-buttons-hidden", bodyButtonGone, "after the release no slot is locked: Body Release and Release all are hidden",
                    "body release " + IsUsable(bodyRelease) + ", release all " + IsUsable(releaseAll));

                windowVm.ExecuteClose();
                yield return ScenarioStep.Ticks(3);
                ctx.Check("d.window-closed", !(ScreenManager.TopScreen is RosterGauntletScreen), "the roster window is closed", "top " + ScreenManager.TopScreen);
                windowVm = null;

                int changedD = RunPass(pass);
                ItemObject bodyD = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("d.after-release-upgraded", changedD >= 1 && bodyD == top && CountOf(roster, low) == 1,
                    "the next pass puts " + top.StringId + " on the body and returns " + LowItemId,
                    changedD + " changed, body " + (bodyD != null ? bodyD.StringId : "(empty)") + ", " + LowItemId + " x" + CountOf(roster, low));

                // ---- (e) a better piece that is locked in the inventory is never taken (control: taken once unlocked).
                SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(low));
                roster.AddToCounts(low, -CountOf(roster, low));
                roster.AddToCounts(mid, -CountOf(roster, mid));
                roster.AddToCounts(top, 1 - CountOf(roster, top));
                behavior.PlayerArmor.Release(EquipSlot.Body);
                tracker.SetInventoryLocks(locksBefore.Concat(new[] { top.StringId }).Distinct().ToList());
                int changedE = RunPass(pass);
                ItemObject bodyE = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("e.inventory-lock-not-taken", changedE == 0 && bodyE == low && CountOf(roster, top) == 1,
                    "locked " + top.StringId + " stays in the inventory, body stays " + LowItemId,
                    changedE + " changed, body " + (bodyE != null ? bodyE.StringId : "(empty)") + ", " + top.StringId + " x" + CountOf(roster, top));
                tracker.SetInventoryLocks(locksBefore);
                int changedE2 = RunPass(pass);
                ItemObject bodyE2 = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("e.control-taken-when-unlocked", changedE2 >= 1 && bodyE2 == top, top.StringId + " is worn once unlocked (the lock was the only reason)",
                    changedE2 + " changed, body " + (bodyE2 != null ? bodyE2.StringId : "(empty)"));
            }
            finally
            {
                // Restore first, synchronously: window, equipment, inventory, locks, switch, lock state.
                for (int guard = 0; guard < 4 && ScreenManager.TopScreen is RosterGauntletScreen; guard++)
                {
                    ScreenManager.PopScreen();
                }

                Apply(player.BattleEquipment, battleBefore);
                Apply(player.CivilianEquipment, civilianBefore);
                RestoreRoster(roster, rosterBefore);
                tracker.SetInventoryLocks(locksBefore);
                PlayerArmorSettings.Enabled = switchBefore;
                behavior.PlayerArmor.Load(armorStateBefore);
            }

            // ---- (g) cleanup, asserted after the restore.
            string battleDiff = Diff(battleBefore, player.BattleEquipment, -1);
            string civilianDiff = Diff(civilianBefore, player.CivilianEquipment, -1);
            ctx.Check("g.equipment-restored", battleDiff == null && civilianDiff == null,
                "every slot of the player's battle and civilian equipment as before", (battleDiff ?? "battle identical") + "; " + (civilianDiff ?? "civilian identical"));
            List<string> rosterAfter = RosterRows(roster);
            List<string> rosterExpected = RosterRows(rosterBefore);
            ctx.Check("g.inventory-restored", rosterAfter.SequenceEqual(rosterExpected), "main party inventory as before (" + rosterExpected.Count + " row(s))",
                rosterAfter.SequenceEqual(rosterExpected) ? "ok" : rosterAfter.Count + " row(s), differs");
            bool locksBack = (tracker.GetInventoryLocks() ?? Enumerable.Empty<string>()).OrderBy(x => x).SequenceEqual(locksBefore.OrderBy(x => x));
            ctx.Check("g.locks-restored", locksBack, "inventory locks as before", locksBack ? "ok" : "differ");
            ctx.Check("g.switch-restored", PlayerArmorSettings.Enabled == switchBefore, "switch " + (switchBefore ? "on" : "off") + " as before",
                PlayerArmorSettings.Enabled ? "on" : "off");
            string armorStateAfter = behavior.PlayerArmor.Serialize();
            ctx.Check("g.lock-state-restored", armorStateAfter == armorStateBefore, "player armor lock state '" + armorStateBefore + "' as before", "'" + armorStateAfter + "'");
            bool noWindow = !(ScreenManager.TopScreen is RosterGauntletScreen);
            ctx.Check("g.no-window", noWindow, "no roster window left on top", noWindow ? "ok" : "still " + ScreenManager.TopScreen);
        }

        private static int RunPass(MethodInfo pass)
        {
            return (int)pass.Invoke(SuiteServices.EquipService, new object[] { "daily" });
        }

        /// <summary>low = the known cheap shirt, top = the best ungated body armor, mid = the known lamellar if it lies strictly between, else any piece between.</summary>
        private static bool PickBodyArmors(out ItemObject low, out ItemObject mid, out ItemObject top)
        {
            ItemObject lowItem = MBObjectManager.Instance.GetObject<ItemObject>(LowItemId);
            ItemObject midItem = MBObjectManager.Instance.GetObject<ItemObject>(MidItemId);
            ItemObject topItem = MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                .Where(i => i.ItemType == ItemObject.ItemTypeEnum.BodyArmor && i.Difficulty == 0)
                .OrderByDescending(Effectiveness)
                .ThenBy(i => i.StringId, StringComparer.Ordinal)
                .FirstOrDefault();
            if (lowItem != null && topItem != null
                && (midItem == null || !(Effectiveness(midItem) > Effectiveness(lowItem) && Effectiveness(midItem) < Effectiveness(topItem))))
            {
                midItem = MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                    .Where(i => i.ItemType == ItemObject.ItemTypeEnum.BodyArmor && i.Difficulty == 0
                        && Effectiveness(i) > Effectiveness(lowItem) && Effectiveness(i) < Effectiveness(topItem))
                    .OrderBy(i => i.StringId, StringComparer.Ordinal)
                    .FirstOrDefault();
            }

            low = lowItem;
            mid = midItem;
            top = topItem;
            return low != null && mid != null && top != null;
        }

        private static float Effectiveness(ItemObject item)
        {
            return ItemViewMapper.ToView(item).Effectiveness;
        }

        private static string DescribeItems(ItemObject low, ItemObject mid, ItemObject top)
        {
            return low.StringId + " " + Effectiveness(low) + " < " + mid.StringId + " " + Effectiveness(mid) + " < " + top.StringId + " " + Effectiveness(top);
        }

        private static EquipmentElement[] Snapshot(Equipment equipment)
        {
            var saved = new EquipmentElement[(int)EquipmentIndex.NumEquipmentSetSlots];
            for (int slot = 0; slot < saved.Length; slot++)
            {
                saved[slot] = equipment.GetEquipmentFromSlot((EquipmentIndex)slot);
            }

            return saved;
        }

        private static void Apply(Equipment equipment, EquipmentElement[] saved)
        {
            for (int slot = 0; slot < saved.Length; slot++)
            {
                equipment.AddEquipmentToSlotWithoutAgent((EquipmentIndex)slot, saved[slot]);
            }
        }

        private static void SetSlot(Equipment equipment, EquipmentIndex slot, EquipmentElement element)
        {
            equipment.AddEquipmentToSlotWithoutAgent(slot, element);
        }

        /// <summary>First slot (by name) that differs from the snapshot, ignoring <paramref name="ignoreSlot"/>; null when identical.</summary>
        private static string Diff(EquipmentElement[] expected, Equipment actual, int ignoreSlot)
        {
            for (int slot = 0; slot < expected.Length; slot++)
            {
                if (slot == ignoreSlot)
                {
                    continue;
                }

                EquipmentElement now = actual.GetEquipmentFromSlot((EquipmentIndex)slot);
                if (now.Item != expected[slot].Item || now.ItemModifier != expected[slot].ItemModifier)
                {
                    return "slot " + (EquipmentIndex)slot + ": " + Describe(expected[slot]) + " -> " + Describe(now);
                }
            }

            return null;
        }

        private static string Describe(EquipmentElement element)
        {
            return element.Item == null
                ? "(empty)"
                : (element.ItemModifier != null ? element.ItemModifier.StringId + " " : string.Empty) + element.Item.StringId;
        }

        private static List<KeyValuePair<EquipmentElement, int>> SnapshotRoster(ItemRoster roster)
        {
            var rows = new List<KeyValuePair<EquipmentElement, int>>();
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement row = roster.GetElementCopyAtIndex(i);
                if (row.EquipmentElement.Item != null && row.Amount > 0)
                {
                    rows.Add(new KeyValuePair<EquipmentElement, int>(row.EquipmentElement, row.Amount));
                }
            }

            return rows;
        }

        private static void RestoreRoster(ItemRoster roster, List<KeyValuePair<EquipmentElement, int>> saved)
        {
            foreach (KeyValuePair<EquipmentElement, int> row in SnapshotRoster(roster))
            {
                roster.AddToCounts(row.Key, -row.Value);
            }

            foreach (KeyValuePair<EquipmentElement, int> row in saved)
            {
                roster.AddToCounts(row.Key, row.Value);
            }
        }

        private static List<string> RosterRows(ItemRoster roster)
        {
            return RosterRows(SnapshotRoster(roster));
        }

        private static List<string> RosterRows(List<KeyValuePair<EquipmentElement, int>> rows)
        {
            return rows.Select(r => Describe(r.Key) + " x" + r.Value).OrderBy(x => x, StringComparer.Ordinal).ToList();
        }

        private static int CountGearRows(ItemRoster roster)
        {
            return SnapshotRoster(roster).Count(r => ItemViewMapper.ToView(r.Key.Item).Category != ItemCategory.Other);
        }

        private static int CountOf(ItemRoster roster, ItemObject item)
        {
            int index = roster.FindIndexOfElement(new EquipmentElement(item));
            return index >= 0 ? roster.GetElementNumber(index) : 0;
        }

        private static IEnumerable<string> Lines(string log)
        {
            return log == null ? Enumerable.Empty<string>() : log.Split('\n').Select(l => l.TrimEnd('\r'));
        }

        private static bool HasLine(string log, string needle)
        {
            return Lines(log).Any(l => l.Contains(needle));
        }

        private static string DescribeLog(string log, bool found)
        {
            return log == null ? "no mod log file" : (found ? "ok" : "not found in " + log.Length + " appended chars");
        }

        private static bool IsUsable(Widget widget)
        {
            return widget != null && widget.IsRecursivelyVisible() && widget.IsEnabled && widget.Right - widget.Left > 0f && widget.Bottom - widget.Top > 0f;
        }

        private static Widget FindVisible(Widget root, string id)
        {
            Widget widget = root == null ? null : root.FindChild(id, true);
            return widget != null && widget.IsRecursivelyVisible() ? widget : null;
        }

        private sealed class Opened
        {
            public RosterVM Vm;
            public Widget Root;
        }

        private static IEnumerable<ScenarioStep> OpenWindow(Opened result)
        {
            RosterGauntletScreen.Open();
            for (int tick = 0; tick < ScreenWaitTicks; tick++)
            {
                yield return ScenarioStep.Ticks(1);
                RosterGauntletScreen screen = ScreenManager.TopScreen as RosterGauntletScreen;
                if (screen == null)
                {
                    continue;
                }

                FieldInfo field = typeof(RosterGauntletScreen).GetField("_dataSource", BindingFlags.Instance | BindingFlags.NonPublic);
                RosterVM vm = field == null ? null : field.GetValue(screen) as RosterVM;
                Widget root = null;
                for (int i = 0; i < screen.Layers.Count; i++)
                {
                    GauntletLayer layer = screen.Layers[i] as GauntletLayer;
                    if (layer != null && layer.UIContext != null && layer.UIContext.Root != null)
                    {
                        root = layer.UIContext.Root;
                        break;
                    }
                }

                if (vm != null && root != null && root.FindChild("RosterContainer", true) != null)
                {
                    result.Vm = vm;
                    result.Root = root;
                    yield break;
                }
            }
        }
    }
}
