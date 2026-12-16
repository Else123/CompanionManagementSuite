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
    /// touches is snapshotted first and put back in the finally (restore first, each step guarded on its own): the
    /// battle and civilian equipment of the player and of the other heroes in the party (the manual "equip all" and
    /// the inventory pass also equip them), the whole main party inventory, the inventory locks, the MCM switch and
    /// the player's lock state. Further checks: a strictly better weapon, mount and other armor pieces in the
    /// inventory are never taken (weapons/horse), other armor slots only ever upgrade; a downgrade is refused; the
    /// manual paths (EquipNow, EquipAllNow) are gated by the switch and armor-only; the inventory trigger
    /// (AutoEquipService.RunAutomaticPass, public) equips armor only, its rollback restores the lock memory and a
    /// skipped pass leaves no stale rollback snapshot. The switch is set again right before every pass and click
    /// (the MCM bridge may reset it between ticks).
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
            ctx.Check("setup.behavior", behavior != null, "CompanionSuiteBehavior present", behavior != null ? "ok" : "null");
            if (!itemsOk || tracker == null || behavior == null || pass == null || SuiteServices.EquipService == null)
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

            List<HeroGear> othersBefore = SnapshotOthers(player);
            var restoreErrors = new List<string>();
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
                roster.AddToCounts(mid, 1);
                SuiteLog.ResetSkips();
                long offsetA = CompanionFixture.LogLength();
                int changedA = RunPass(pass, false);
                string diffA = Diff(baseline, player.BattleEquipment, -1) ?? Diff(civilianBaseline, player.CivilianEquipment, -1);
                ctx.Check("a.off-gear-unchanged", changedA == 0 && diffA == null && CountOf(roster, mid) == 1,
                    "switch off: 0 slots changed, battle and civilian equipment identical, " + MidItemId + " still in the inventory",
                    changedA + " changed, " + (diffA ?? "equipment identical") + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logA = CompanionFixture.ReadLogSince(offsetA);
                bool skipA = HasLine(logA, "skip equip " + name + ": " + PlayerArmorRules.SwitchOff);
                ctx.Check("a.off-skip-line", skipA, "log has 'skip equip " + name + ": " + PlayerArmorRules.SwitchOff + "'", DescribeLog(logA, skipA));

                // ---- (b) switch ON: the body goes to the better piece, the old piece comes back, only armor is touched.
                // Bait: a strictly better weapon, a mount and (if available) better Head/Gloves/Leg/Cape pieces.
                ItemObject extraWeapon = BestOf(ItemObject.ItemTypeEnum.OneHandedWeapon, ItemObject.ItemTypeEnum.TwoHandedWeapon, ItemObject.ItemTypeEnum.Polearm);
                ItemObject extraMount = BestOf(ItemObject.ItemTypeEnum.Horse);
                var extraArmor = new List<ItemObject>();
                for (int e = 0; e < OtherArmorTypes.Length; e++)
                {
                    ItemObject best = BestOf(OtherArmorTypes[e]);
                    ItemObject wornNow = player.BattleEquipment.GetEquipmentFromSlot(OtherArmorSlots[e]).Item;
                    if (best != null && Effectiveness(best) > (wornNow != null ? Effectiveness(wornNow) : -1f))
                    {
                        extraArmor.Add(best);
                    }
                }

                AddIfNotNull(roster, extraWeapon);
                AddIfNotNull(roster, extraMount);
                foreach (ItemObject piece in extraArmor)
                {
                    roster.AddToCounts(piece, 1);
                }

                ctx.Check("b.extras-added", true, "informational: weapon, mount and better armor pieces put into the inventory as bait",
                    "weapon " + (extraWeapon != null ? extraWeapon.StringId : "(none)") + ", mount " + (extraMount != null ? extraMount.StringId : "(none)")
                    + ", armor " + (extraArmor.Count == 0 ? "(none)" : string.Join(",", extraArmor.Select(i => i.StringId))));

                SuiteLog.ResetSkips();
                long offsetB = CompanionFixture.LogLength();
                int changedB = RunPass(pass, true);
                ItemObject bodyB = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("b.on-body-swapped", changedB >= 1 && bodyB == mid, ">= 1 slot changed (the body plus any upgraded other armor slot), body " + MidItemId,
                    changedB + " changed, body " + (bodyB != null ? bodyB.StringId : "(empty)"));
                ctx.Check("b.on-old-returned", CountOf(roster, low) == 1 && CountOf(roster, mid) == 0,
                    LowItemId + " back in the inventory (x1), " + MidItemId + " taken (x0)",
                    LowItemId + " x" + CountOf(roster, low) + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logB = CompanionFixture.ReadLogSince(offsetB);
                string swapPrefix = "equip " + name + ": swap Body [player, daily] (";
                bool swapB = Lines(logB).Any(l => l.Contains(swapPrefix) && l.Contains("[" + low.StringId + "] -> ") && l.Contains("[" + mid.StringId + "])"));
                ctx.Check("b.on-swap-line", swapB, "log has '" + swapPrefix + "... [" + low.StringId + "] -> ... [" + mid.StringId + "])'", DescribeLog(logB, swapB));
                string diffB = DiffSlots(baseline, player.BattleEquipment, FixedSlots) ?? Diff(civilianBaseline, player.CivilianEquipment, -1);
                bool baitKept = (extraWeapon == null || CountOf(roster, extraWeapon) == 1) && (extraMount == null || CountOf(roster, extraMount) == 1);
                ctx.Check("b.on-weapons-horse-unchanged", diffB == null && baitKept,
                    "Weapon0-3, Horse, HorseHarness and the civilian set unchanged, the bait weapon and mount still in the inventory",
                    (diffB ?? "identical") + ", bait weapon/mount kept " + baitKept);
                string armorReport;
                int armorChangedB;
                bool onlyUpgrades = ArmorChanges(baseline, player.BattleEquipment, out armorReport, out armorChangedB);
                ctx.Check("b.on-armor-only-upgraded", onlyUpgrades && armorChangedB == changedB,
                    "every changed armor slot is a strict upgrade, and the changed-slot count matches the pass result",
                    "pass " + changedB + ", armor slots changed " + armorChangedB + ": " + armorReport);

                // ---- (c) hand change: another body piece on the player, an even better one in the inventory: the body stays, locked.
                SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(low));
                roster.AddToCounts(low, -CountOf(roster, low));
                roster.AddToCounts(mid, 1);
                roster.AddToCounts(top, 1);
                SuiteLog.ResetSkips();
                long offsetC = CompanionFixture.LogLength();
                int changedC = RunPass(pass, true);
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
                PlayerArmorSettings.Enabled = true;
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
                PlayerArmorSettings.Enabled = true;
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
                PlayerArmorSettings.Enabled = true;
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

                int changedD = RunPass(pass, true);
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
                int changedE = RunPass(pass, true);
                ItemObject bodyE = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("e.inventory-lock-not-taken", changedE == 0 && bodyE == low && CountOf(roster, top) == 1,
                    "locked " + top.StringId + " stays in the inventory, body stays " + LowItemId,
                    changedE + " changed, body " + (bodyE != null ? bodyE.StringId : "(empty)") + ", " + top.StringId + " x" + CountOf(roster, top));
                tracker.SetInventoryLocks(locksBefore);
                int changedE2 = RunPass(pass, true);
                ItemObject bodyE2 = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                ctx.Check("e.control-taken-when-unlocked", changedE2 >= 1 && bodyE2 == top, top.StringId + " is worn once unlocked (the lock was the only reason)",
                    changedE2 + " changed, body " + (bodyE2 != null ? bodyE2.StringId : "(empty)"));

                // ---- (h) downgrade: the player wears the top body armor, only low and mid are in the inventory: nothing changes.
                ParkGear(roster);
                SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(top));
                behavior.PlayerArmor.Load(string.Empty);
                tracker.SetInventoryLocks(locksBefore);
                roster.AddToCounts(low, 1);
                roster.AddToCounts(mid, 1);
                EquipmentElement[] baseH = Snapshot(player.BattleEquipment);
                SuiteLog.ResetSkips();
                long offsetH = CompanionFixture.LogLength();
                int changedH = RunPass(pass, true);
                string diffH = Diff(baseH, player.BattleEquipment, -1);
                ctx.Check("h.downgrade-nothing-changes", changedH == 0 && diffH == null && CountOf(roster, low) == 1 && CountOf(roster, mid) == 1,
                    "wearing " + top.StringId + " with only " + LowItemId + " and " + MidItemId + " stored: 0 changed, equipment identical, both stay stored",
                    changedH + " changed, " + (diffH ?? "equipment identical") + ", " + LowItemId + " x" + CountOf(roster, low) + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logH = CompanionFixture.ReadLogSince(offsetH);
                bool nothingBetter = HasLine(logH, "skip equip " + name + " Body: " + PlayerArmorRules.NothingBetter)
                    || HasLine(logH, "skip equip " + name + ": " + PlayerArmorRules.NothingBetter);
                ctx.Check("h.downgrade-skip-line", nothingBetter, "log has a 'skip equip " + name + " ...: " + PlayerArmorRules.NothingBetter + "' line", DescribeLog(logH, nothingBetter));

                // ---- (i) gated manual paths (SuiteServices.EquipService): switch OFF: nothing; switch ON: armor only.
                AutoEquipService service = SuiteServices.EquipService;
                string manualPrefix = "equip " + name + ": swap Body [player, manual] (";

                PrepareManual(player, behavior, roster, low, mid, extraWeapon, extraMount);
                EquipmentElement[] baseI = Snapshot(player.BattleEquipment);
                EquipmentElement[] civilianI = Snapshot(player.CivilianEquipment);
                SuiteLog.ResetSkips();
                long offsetI1 = CompanionFixture.LogLength();
                PlayerArmorSettings.Enabled = false;
                int changedI1 = service.EquipNow(Hero.MainHero);
                string diffI1 = Diff(baseI, player.BattleEquipment, -1) ?? Diff(civilianI, player.CivilianEquipment, -1);
                ctx.Check("i.equipnow-off-nothing", changedI1 == 0 && diffI1 == null && CountOf(roster, mid) == 1,
                    "switch off: EquipNow(player) changes 0 slots, equipment identical, " + MidItemId + " still stored",
                    changedI1 + " changed, " + (diffI1 ?? "equipment identical") + ", " + MidItemId + " x" + CountOf(roster, mid));
                string logI1 = CompanionFixture.ReadLogSince(offsetI1);
                bool skipI1 = HasLine(logI1, "skip equip " + name + ": " + PlayerArmorRules.SwitchOff);
                ctx.Check("i.equipnow-off-skip-line", skipI1, "log has 'skip equip " + name + ": " + PlayerArmorRules.SwitchOff + "'", DescribeLog(logI1, skipI1));

                SuiteLog.ResetSkips();
                long offsetI2 = CompanionFixture.LogLength();
                PlayerArmorSettings.Enabled = false;
                int changedI2 = service.EquipAllNow();
                string diffI2 = Diff(baseI, player.BattleEquipment, -1) ?? Diff(civilianI, player.CivilianEquipment, -1);
                ctx.Check("i.equipall-off-player-untouched", diffI2 == null,
                    "switch off: EquipAllNow leaves the player's battle and civilian equipment identical (other heroes may change; they are restored afterwards)",
                    (diffI2 ?? "equipment identical") + " (total slots changed incl. other heroes: " + changedI2 + ")");
                string logI2 = CompanionFixture.ReadLogSince(offsetI2);
                bool skipI2 = HasLine(logI2, "skip equip " + name + ": " + PlayerArmorRules.SwitchOff);
                ctx.Check("i.equipall-off-skip-line", skipI2, "log has 'skip equip " + name + ": " + PlayerArmorRules.SwitchOff + "'", DescribeLog(logI2, skipI2));

                PrepareManual(player, behavior, roster, low, mid, extraWeapon, extraMount);
                baseI = Snapshot(player.BattleEquipment);
                SuiteLog.ResetSkips();
                long offsetI3 = CompanionFixture.LogLength();
                PlayerArmorSettings.Enabled = true;
                int changedI3 = service.EquipNow(Hero.MainHero);
                ItemObject bodyI3 = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                string armorI3;
                int armorChangedI3;
                bool upI3 = ArmorChanges(baseI, player.BattleEquipment, out armorI3, out armorChangedI3);
                string diffI3 = DiffSlots(baseI, player.BattleEquipment, FixedSlots) ?? Diff(civilianI, player.CivilianEquipment, -1);
                bool baitI3 = (extraWeapon == null || CountOf(roster, extraWeapon) == 1) && (extraMount == null || CountOf(roster, extraMount) == 1);
                ctx.Check("i.equipnow-on-armor-only", changedI3 >= 1 && bodyI3 == mid && upI3 && armorChangedI3 == changedI3 && diffI3 == null && baitI3,
                    "switch on: EquipNow(player) upgrades armor only (body " + MidItemId + "), weapons, horse and civilian set unchanged, bait weapon/mount stay stored",
                    changedI3 + " changed, body " + (bodyI3 != null ? bodyI3.StringId : "(empty)") + ", armor: " + armorI3 + ", " + (diffI3 ?? "weapons/horse identical") + ", bait kept " + baitI3);
                string logI3 = CompanionFixture.ReadLogSince(offsetI3);
                bool swapI3 = HasLine(logI3, manualPrefix);
                ctx.Check("i.equipnow-on-swap-line", swapI3, "log has '" + manualPrefix + "...'", DescribeLog(logI3, swapI3));

                PrepareManual(player, behavior, roster, low, mid, extraWeapon, extraMount);
                baseI = Snapshot(player.BattleEquipment);
                PlayerArmorSettings.Enabled = true;
                int changedI4 = service.EquipAllNow();
                string armorI4;
                int armorChangedI4;
                bool upI4 = ArmorChanges(baseI, player.BattleEquipment, out armorI4, out armorChangedI4);
                string diffI4 = DiffSlots(baseI, player.BattleEquipment, FixedSlots) ?? Diff(civilianI, player.CivilianEquipment, -1);
                ctx.Check("i.equipall-on-armor-only", upI4 && diffI4 == null,
                    "switch on: EquipAllNow changes the player's armor only (upgrades), weapons, horse and civilian set unchanged",
                    "armor: " + armorI4 + ", " + (diffI4 ?? "weapons/horse identical") + " (total slots changed incl. other heroes: " + changedI4 + ")");

                // ---- (j) the inventory trigger: RunAutomaticPass (public, reached directly) is armor only, its rollback restores the memory.
                PrepareManual(player, behavior, roster, low, mid, extraWeapon, extraMount);
                baseI = Snapshot(player.BattleEquipment);
                string stateJ0 = behavior.PlayerArmor.Serialize();
                SuiteLog.ResetSkips();
                long offsetJ = CompanionFixture.LogLength();
                PlayerArmorSettings.Enabled = true;
                int changedJ = service.RunAutomaticPass();
                ItemObject bodyJ = player.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Body).Item;
                string armorJ;
                int armorChangedJ;
                bool upJ = ArmorChanges(baseI, player.BattleEquipment, out armorJ, out armorChangedJ);
                string diffJ = DiffSlots(baseI, player.BattleEquipment, FixedSlots) ?? Diff(civilianI, player.CivilianEquipment, -1);
                ctx.Check("j.inventory-pass-armor-only", bodyJ == mid && upJ && diffJ == null,
                    "RunAutomaticPass with the switch on: the player's body becomes " + MidItemId + ", only armor upgrades, weapons/horse/civilian unchanged",
                    "pass total " + changedJ + ", body " + (bodyJ != null ? bodyJ.StringId : "(empty)") + ", armor: " + armorJ + ", " + (diffJ ?? "weapons/horse identical"));
                string logJ = CompanionFixture.ReadLogSince(offsetJ);
                string inventoryPrefix = "equip " + name + ": swap Body [player, inventory] (";
                bool swapJ = HasLine(logJ, inventoryPrefix);
                ctx.Check("j.inventory-swap-line", swapJ, "log has '" + inventoryPrefix + "...'", DescribeLog(logJ, swapJ));
                string stateJ1 = behavior.PlayerArmor.Serialize();
                service.RollBackPlayerArmorPass();
                string stateJ2 = behavior.PlayerArmor.Serialize();
                ctx.Check("j.rollback-restores-memory", stateJ1 != stateJ0 && stateJ2 == stateJ0,
                    "the pass changed the lock memory ('" + stateJ0 + "' -> other), the rollback put it back",
                    "before '" + stateJ0 + "', after pass '" + stateJ1 + "', after rollback '" + stateJ2 + "'");

                // A skipped pass in a later inventory session must leave nothing to roll back (no stale snapshot).
                PrepareManual(player, behavior, roster, low, mid, extraWeapon, extraMount);
                PlayerArmorSettings.Enabled = true;
                service.RunAutomaticPass();
                string stateK1 = behavior.PlayerArmor.Serialize();
                PlayerArmorSettings.Enabled = false;
                service.RunAutomaticPass();
                service.RollBackPlayerArmorPass();
                string stateK2 = behavior.PlayerArmor.Serialize();
                ctx.Check("j.skipped-pass-no-stale-rollback", stateK2 == stateK1 && stateK1 != stateJ0,
                    "after a skipped (switch off) inventory pass the rollback changes nothing: the memory of the earlier pass stays",
                    "after first pass '" + stateK1 + "', after skipped pass + rollback '" + stateK2 + "'");
            }
            finally
            {
                // Restore first, synchronously, in this order; each step on its own so one failure stops no other.
                try
                {
                    Apply(player.BattleEquipment, battleBefore);
                    Apply(player.CivilianEquipment, civilianBefore);
                    foreach (HeroGear other in othersBefore)
                    {
                        Apply(other.Hero.BattleEquipment, other.Battle);
                        Apply(other.Hero.CivilianEquipment, other.Civilian);
                    }
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("equipment: " + ex.Message);
                }

                try
                {
                    RestoreRoster(roster, rosterBefore);
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("inventory: " + ex.Message);
                }

                try
                {
                    tracker.SetInventoryLocks(locksBefore);
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("inventory locks: " + ex.Message);
                }

                try
                {
                    PlayerArmorSettings.Enabled = switchBefore;
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("switch: " + ex.Message);
                }

                try
                {
                    behavior.PlayerArmor.Load(armorStateBefore);
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("lock state: " + ex.Message);
                }

                try
                {
                    string closeError = CompanionFixture.CloseRosterWindows();
                    if (closeError != null)
                    {
                        restoreErrors.Add("window: " + closeError);
                    }
                }
                catch (Exception ex)
                {
                    restoreErrors.Add("window: " + ex.Message);
                }
            }

            // ---- (g) cleanup, asserted after the restore.
            ctx.Check("g.restore-no-errors", restoreErrors.Count == 0, "every restore step ran without an exception",
                restoreErrors.Count == 0 ? "ok" : string.Join("; ", restoreErrors));
            string othersDiff = null;
            foreach (HeroGear other in othersBefore)
            {
                othersDiff = othersDiff ?? Diff(other.Battle, other.Hero.BattleEquipment, -1) ?? Diff(other.Civilian, other.Hero.CivilianEquipment, -1);
            }

            ctx.Check("g.others-restored", othersDiff == null, "the other party heroes' equipment as before (" + othersBefore.Count + " hero(es))", othersDiff ?? "identical");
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

        private static int RunPass(MethodInfo pass, bool switchOn)
        {
            // Set again right before the call: the MCM bridge may have reset it between ticks.
            PlayerArmorSettings.Enabled = switchOn;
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

        private static readonly EquipmentIndex[] FixedSlots =
        {
            EquipmentIndex.Weapon0, EquipmentIndex.Weapon1, EquipmentIndex.Weapon2, EquipmentIndex.Weapon3,
            EquipmentIndex.Horse, EquipmentIndex.HorseHarness,
        };

        private static readonly ItemObject.ItemTypeEnum[] OtherArmorTypes =
        {
            ItemObject.ItemTypeEnum.HeadArmor, ItemObject.ItemTypeEnum.HandArmor, ItemObject.ItemTypeEnum.LegArmor, ItemObject.ItemTypeEnum.Cape,
        };

        private static readonly EquipmentIndex[] OtherArmorSlots =
        {
            EquipmentIndex.Head, EquipmentIndex.Gloves, EquipmentIndex.Leg, EquipmentIndex.Cape,
        };

        private static readonly EquipmentIndex[] ArmorSlots =
        {
            EquipmentIndex.Head, EquipmentIndex.Body, EquipmentIndex.Gloves, EquipmentIndex.Leg, EquipmentIndex.Cape,
        };

        private sealed class HeroGear
        {
            public Hero Hero;
            public EquipmentElement[] Battle;
            public EquipmentElement[] Civilian;
        }

        /// <summary>Battle and civilian equipment of every other hero in the main party (the manual equip-all and the inventory pass touch them).</summary>
        private static List<HeroGear> SnapshotOthers(Hero player)
        {
            var gear = new List<HeroGear>();
            foreach (TroopRosterElement element in MobileParty.MainParty.MemberRoster.GetTroopRoster())
            {
                Hero hero = element.Character != null && element.Character.IsHero ? element.Character.HeroObject : null;
                if (hero != null && hero != player && hero.BattleEquipment != null && hero.CivilianEquipment != null)
                {
                    gear.Add(new HeroGear { Hero = hero, Battle = Snapshot(hero.BattleEquipment), Civilian = Snapshot(hero.CivilianEquipment) });
                }
            }

            return gear;
        }

        /// <summary>The highest-effectiveness ungated item of the given types (deterministic tie-break), or null.</summary>
        private static ItemObject BestOf(params ItemObject.ItemTypeEnum[] types)
        {
            return MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                .Where(i => i.Difficulty == 0 && types.Contains(i.ItemType))
                .OrderByDescending(Effectiveness)
                .ThenBy(i => i.StringId, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private static void AddIfNotNull(ItemRoster roster, ItemObject item)
        {
            if (item != null)
            {
                roster.AddToCounts(item, 1);
            }
        }

        /// <summary>Park all gear rows (the full snapshot puts them back in the finally).</summary>
        private static void ParkGear(ItemRoster roster)
        {
            foreach (KeyValuePair<EquipmentElement, int> row in SnapshotRoster(roster))
            {
                if (row.Key.Item != null && ItemViewMapper.ToView(row.Key.Item).Category != ItemCategory.Other)
                {
                    roster.AddToCounts(row.Key, -row.Value);
                }
            }
        }

        /// <summary>Known start for a manual-path check: low body armor on the player, no memory, the inventory holds mid plus the bait weapon and mount.</summary>
        private static void PrepareManual(Hero player, CompanionSuiteBehavior behavior, ItemRoster roster, ItemObject low, ItemObject mid, ItemObject weapon, ItemObject mount)
        {
            ParkGear(roster);
            SetSlot(player.BattleEquipment, EquipmentIndex.Body, new EquipmentElement(low));
            behavior.PlayerArmor.Load(string.Empty);
            roster.AddToCounts(mid, 1);
            AddIfNotNull(roster, weapon);
            AddIfNotNull(roster, mount);
        }

        /// <summary>First of the given slots that differs from the snapshot; null when all are identical.</summary>
        private static string DiffSlots(EquipmentElement[] expected, Equipment actual, EquipmentIndex[] slots)
        {
            foreach (EquipmentIndex slot in slots)
            {
                EquipmentElement now = actual.GetEquipmentFromSlot(slot);
                EquipmentElement was = expected[(int)slot];
                if (now.Item != was.Item || now.ItemModifier != was.ItemModifier)
                {
                    return "slot " + slot + ": " + Describe(was) + " -> " + Describe(now);
                }
            }

            return null;
        }

        /// <summary>
        /// Reports which armor slots differ from the snapshot; true when every changed slot is a strict upgrade
        /// (a piece with higher effectiveness than the old one, an empty slot counts as lowest).
        /// </summary>
        private static bool ArmorChanges(EquipmentElement[] expected, Equipment actual, out string report, out int changedCount)
        {
            bool onlyUpgrades = true;
            var parts = new List<string>();
            changedCount = 0;
            foreach (EquipmentIndex slot in ArmorSlots)
            {
                EquipmentElement was = expected[(int)slot];
                EquipmentElement now = actual.GetEquipmentFromSlot(slot);
                if (now.Item == was.Item && now.ItemModifier == was.ItemModifier)
                {
                    continue;
                }

                changedCount++;
                bool upgrade = now.Item != null && (was.Item == null || Effectiveness(now.Item) > Effectiveness(was.Item));
                onlyUpgrades &= upgrade;
                parts.Add(SlotName(slot) + " " + Describe(was) + " -> " + Describe(now) + (upgrade ? " (upgrade)" : " (NOT an upgrade)"));
            }

            report = parts.Count == 0 ? "no armor slot changed" : string.Join("; ", parts);
            return onlyUpgrades;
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
                    return "slot " + SlotName((EquipmentIndex)slot) + ": " + Describe(expected[slot]) + " -> " + Describe(now);
                }
            }

            return null;
        }

        /// <summary>Slot name for check details: EquipmentIndex.Head shares its value with NumAllWeaponSlots, whose name ToString() picks.</summary>
        private static string SlotName(EquipmentIndex slot)
        {
            return slot == EquipmentIndex.Head ? "Head" : slot.ToString();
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
