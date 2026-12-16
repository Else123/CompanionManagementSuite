using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using CompanionSuite.UI.Gauntlet;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets;
using TaleWorlds.ObjectSystem;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// T-0672: the Skirmisher (on foot) and the MountedSkirmisher loadouts. Equip now runs for a hired companion with a
    /// known inventory that holds decoy bows and crossbows. Foot: infantry weapon, shield, 1-2 thrown stacks, no horse,
    /// never a bow or crossbow, formation Infantry. Mounted: horse, 1-2 thrown, one-handed weapon, never a bow or
    /// crossbow, formation Cavalry (vanilla derives the formation from the equipment). Then the roster window's role
    /// grid: 8 buttons, the MountedSkirmisher button takes a real click and fits the window. The companion and the
    /// added items are removed at the end.
    /// </summary>
    public sealed class SkirmisherEquipScenario : IScenario
    {
        // All ids verified in SandBoxCore/ModuleData (weapons.xml, shields.xml, horses_and_others.xml) and re-checked at runtime.
        // One-handed swords only, so the foot phase always takes a shield next to the main weapon (a two-handed sword would not).
        private static readonly string[] MeleeIds = { "empire_sword_2_t3", "empire_sword_1_t2" };
        private const string ShieldId = "leather_round_shield";
        private static readonly string[] ThrownIds = { "western_javelin_1_t2", "western_throwing_axe_1_t1" };
        private const string HorseId = "empire_horse";
        private const string HarnessId = "stripped_leather_harness";
        private static readonly string[] DecoyIds = { "hunting_bow", "default_arrows", "crossbow_a", "bolt_a" };

        public string Id => "companion.skirmisher-equip";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            var given = new List<ItemObject>();
            var all = MeleeIds.Concat(new[] { ShieldId, HorseId, HarnessId }).Concat(ThrownIds).Concat(DecoyIds).ToList();
            string missing = string.Join(", ", all.Where(id => MBObjectManager.Instance.GetObject<ItemObject>(id) == null));
            ctx.Check("setup.items", missing.Length == 0, "all " + all.Count + " item ids exist", missing.Length == 0 ? "ok" : "missing: " + missing);
            if (missing.Length > 0)
            {
                yield break;
            }

            ItemRoster roster = MobileParty.MainParty.ItemRoster;
            List<KeyValuePair<EquipmentElement, int>> parkedGear = null;
            Hero hero = null;
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            try
            {
                // Leftover gear from earlier scenarios is parked and put back in finally.
                parkedGear = CompanionFixture.ParkGear(roster);
                ctx.Log("setup: parked gear " + CompanionFixture.DescribeParked(parkedGear));
                hero = CompanionFixture.Hire(ctx, "SK");
                if (!CompanionFixture.CheckJoined(ctx, hero, "SK"))
                {
                    yield break;
                }

                CompanionFixture.ClearBattleEquipment(hero);
                foreach (string id in all)
                {
                    ItemObject item = MBObjectManager.Instance.GetObject<ItemObject>(id);
                    roster.AddToCounts(item, 1);
                    given.Add(item);
                }

                bool typesOk = Items(MeleeIds).All(i => IsMelee(i)) && Items(ThrownIds).All(i => i.Type == ItemObject.ItemTypeEnum.Thrown)
                    && Item(ShieldId).Type == ItemObject.ItemTypeEnum.Shield && Item(HorseId).Type == ItemObject.ItemTypeEnum.Horse
                    && Item(HarnessId).Type == ItemObject.ItemTypeEnum.HorseHarness;
                ctx.Check("setup.item-types", typesOk, "melee/thrown/shield/horse/harness ids have the expected ItemTypeEnum",
                    string.Join(", ", all.Select(id => id + "=" + Item(id).Type)));
                if (!typesOk)
                {
                    yield break;
                }

                yield return ScenarioStep.Ticks(1);

                foreach (ScenarioStep step in FootPhase(ctx, behavior, hero, roster))
                {
                    yield return step;
                }

                foreach (ScenarioStep step in MountedPhase(ctx, behavior, hero, roster))
                {
                    yield return step;
                }

                foreach (ScenarioStep step in UiPhase(ctx, behavior, hero))
                {
                    yield return step;
                }
            }
            finally
            {
                string closeError = CompanionFixture.CloseRosterWindows();
                if (closeError != null)
                {
                    ctx.Log("CloseRosterWindows failed: " + closeError);
                }

                if (hero != null && hero.Clan == Clan.PlayerClan)
                {
                    RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, hero);
                }

                // Whatever of the added items still lies in the inventory goes; what the hero wore left with it.
                foreach (ItemObject item in given)
                {
                    int left = CountOf(roster, item);
                    if (left > 0)
                    {
                        roster.AddToCounts(item, -left);
                    }
                }

                if (parkedGear != null)
                {
                    CompanionFixture.UnparkGear(roster, parkedGear);
                }
            }

            bool restored = parkedGear != null && CompanionFixture.ParkedRestored(roster, parkedGear);
            ctx.Check("cleanup.inventory", restored, "parked rows restored and own items removed (no other gear rows left)",
                parkedGear == null ? "nothing parked" : restored ? "ok" : "counts differ (" + CompanionFixture.CountGearRows(roster) + " gear rows, " + parkedGear.Count + " parked)");
            bool noWindow = !(ScreenManager.TopScreen is RosterGauntletScreen);
            ctx.Check("cleanup.no-window", noWindow, "no roster window left on top", noWindow ? "ok" : "still " + ScreenManager.TopScreen);
            if (hero != null)
            {
                bool gone = hero.Clan != Clan.PlayerClan && !behavior.ManagedHeroes().Contains(hero);
                ctx.Check("cleanup.companion-removed", gone, "the hired companion is no longer in the clan or managed", gone ? "ok" : "still there");
            }
        }

        private static IEnumerable<ScenarioStep> FootPhase(IScenarioContext ctx, CompanionSuiteBehavior behavior, Hero hero, ItemRoster roster)
        {
            ReturnGear(hero, roster);
            Pin(behavior, hero, CombatArchetype.Skirmisher);
            yield return ScenarioStep.Ticks(1);
            int changed = SuiteServices.EquipService.EquipNow(hero);
            ctx.Log("foot: EquipNow changed " + changed + ", gear " + Describe(hero));

            List<ItemObject> weapons = WeaponSlotItems(hero);
            ItemObject main = weapons.FirstOrDefault(IsMelee);
            ctx.Log("foot: main weapon " + (main == null ? "(none)" : main.StringId));
            ctx.Check("foot.main-weapon", main != null, "a non-thrown melee weapon in a weapon slot", Describe(hero));
            ctx.Check("foot.shield", weapons.Any(i => i.Type == ItemObject.ItemTypeEnum.Shield), "a shield in a weapon slot", Describe(hero));
            int thrown = weapons.Count(i => i.Type == ItemObject.ItemTypeEnum.Thrown);
            ctx.Check("foot.thrown-count", thrown == 1 || thrown == 2, "1 or 2 thrown stacks", thrown + " (" + Describe(hero) + ")");
            ItemObject horse = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Horse).Item;
            ctx.Check("foot.no-horse", horse == null, "horse slot empty", horse == null ? "empty" : horse.StringId);
            CheckNoRanged(ctx, "foot.no-bow-crossbow", hero);
            FormationClass formation = hero.CharacterObject.GetFormationClass();
            ctx.Check("foot.formation", formation == FormationClass.Infantry, "Infantry", formation.ToString());
        }

        private static IEnumerable<ScenarioStep> MountedPhase(IScenarioContext ctx, CompanionSuiteBehavior behavior, Hero hero, ItemRoster roster)
        {
            ReturnGear(hero, roster);
            Pin(behavior, hero, CombatArchetype.MountedSkirmisher);
            yield return ScenarioStep.Ticks(1);
            int changed = SuiteServices.EquipService.EquipNow(hero);
            ctx.Log("mounted: EquipNow changed " + changed + ", gear " + Describe(hero));

            List<ItemObject> weapons = WeaponSlotItems(hero);
            ItemObject horse = hero.BattleEquipment.GetEquipmentFromSlot(EquipmentIndex.Horse).Item;
            ctx.Check("mounted.horse", horse != null && horse.Type == ItemObject.ItemTypeEnum.Horse, "a horse in the horse slot",
                horse == null ? "empty" : horse.StringId);
            int thrown = weapons.Count(i => i.Type == ItemObject.ItemTypeEnum.Thrown);
            ctx.Check("mounted.thrown-count", thrown == 1 || thrown == 2, "1 or 2 thrown stacks", thrown + " (" + Describe(hero) + ")");
            ctx.Check("mounted.one-handed", weapons.Any(i => i.Type == ItemObject.ItemTypeEnum.OneHandedWeapon), "a one-handed weapon in a weapon slot", Describe(hero));
            CheckNoRanged(ctx, "mounted.no-bow-crossbow", hero);
            FormationClass formation = hero.CharacterObject.GetFormationClass();
            ctx.Check("mounted.formation", formation == FormationClass.Cavalry, "Cavalry", formation.ToString());
            bool shield = weapons.Any(i => i.Type == ItemObject.ItemTypeEnum.Shield);
            int used = weapons.Count;
            ctx.Check("mounted.shield-if-room", shield || used >= 4, "a shield, or all 4 weapon slots used",
                "shield " + shield + ", weapon slots used " + used);
        }

        private static IEnumerable<ScenarioStep> UiPhase(IScenarioContext ctx, CompanionSuiteBehavior behavior, Hero hero)
        {
            // Start from another pinned role, so that the click's effect can be told from the state left by the mounted phase.
            Pin(behavior, hero, CombatArchetype.Infantry);

            var o = new RosterWindowScenario.Opened();
            foreach (ScenarioStep step in RosterWindowScenario.OpenWindow(o))
            {
                yield return step;
            }

            if (o.Vm == null)
            {
                ctx.Check("ui.opened", false, "the roster window opens", "not opened: " + ScreenManager.TopScreen);
                yield break;
            }

            yield return ScenarioStep.Ticks(3);
            RosterItemVM item = o.Vm.Heroes.FirstOrDefault(t => t.Hero == hero);
            int index = item == null ? -1 : o.Vm.Heroes.IndexOf(item);
            Widget list = o.Root.FindChild("HeroList", true);
            ButtonWidget tile = list == null || index < 0 || index >= list.ChildCount ? null : list.GetChild(index) as ButtonWidget;
            ctx.Check("ui.tile", tile != null, "the companion has a tile button in HeroList", tile == null ? "missing (index " + index + ")" : "index " + index);
            if (tile == null)
            {
                yield break;
            }

            foreach (ScenarioStep step in RosterWindowScenario.ScrollIntoView(ctx, "ui", o, tile))
            {
                yield return step;
            }

            UiClickResult open = UiClick.Click(tile);
            ctx.Check("ui.tile-click", open.HitTarget && open.Clicked, "a real click on the tile hits it", open.Describe());
            yield return ScenarioStep.Ticks(8);
            bool shown = o.Vm.IsHeroDetailOpen && o.Vm.HeroDetail.Hero == hero && ScreenManager.TopScreen is RosterGauntletScreen;
            ctx.Check("ui.detail-shown", shown, "the detail view of the companion is open", "open " + o.Vm.IsHeroDetailOpen + ", top " + ScreenManager.TopScreen);
            if (!shown)
            {
                yield break;
            }

            HeroDetailVM vm = o.Vm.HeroDetail;
            Widget detail = o.Root.FindChild("HeroDetail", true);
            Widget grid = detail == null ? null : detail.FindChild("DetailRoleGrid", true);
            bool eight = grid != null && grid.ChildCount == 8 && vm.RoleOptions.Count == 8;
            ctx.Check("ui.role-grid-8", eight, "the role grid holds 8 buttons, one per role option (7 roles + Automatic)",
                grid == null ? "grid missing" : "buttons " + grid.ChildCount + ", options " + vm.RoleOptions.Count);
            if (!eight)
            {
                yield break;
            }

            // Geometry of every role button: inside the window, label on one line.
            Widget window = o.Root.FindChild("RosterContainer", true);
            var problems = new List<string>();
            for (int i = 0; i < grid.ChildCount; i++)
            {
                Widget b = grid.GetChild(i);
                if (window != null && (b.GlobalPosition.X < window.GlobalPosition.X - 0.5f || b.GlobalPosition.Y < window.GlobalPosition.Y - 0.5f
                    || b.GlobalPosition.X + b.Size.X > window.GlobalPosition.X + window.Size.X + 0.5f
                    || b.GlobalPosition.Y + b.Size.Y > window.GlobalPosition.Y + window.Size.Y + 0.5f))
                {
                    problems.Add("button " + i + " outside the window");
                }

                TextWidget label = b.GetAllChildrenOfTypeRecursive<TextWidget>().FirstOrDefault();
                string fit = label == null ? "label missing" : DetailDeScenario.TextFitProblem(label);
                if (fit != null)
                {
                    problems.Add("button " + i + " label: " + fit);
                }
            }

            ctx.Check("ui.role-buttons-geometry", window != null && problems.Count == 0,
                "all 8 role buttons lie fully inside the roster window and their labels are one line",
                window == null ? "RosterContainer missing" : problems.Count == 0 ? "ok" : string.Join("; ", problems));

            int at = -1;
            for (int i = 0; i < vm.RoleOptions.Count; i++)
            {
                if (vm.RoleOptions[i].Archetype == CombatArchetype.MountedSkirmisher)
                {
                    at = i;
                }
            }

            ctx.Check("ui.mounted-option", at >= 0, "RoleOptions has a MountedSkirmisher option", "index " + at);
            if (at < 0)
            {
                yield break;
            }

            foreach (ScenarioStep step in ctx.Screenshot("skirmisher-role-grid"))
            {
                yield return step;
            }

            ButtonWidget button = grid.GetChild(at) as ButtonWidget;
            bool usable = button != null && button.IsRecursivelyVisible() && button.IsEnabled && button.Size.X > 0f && button.Size.Y > 0f;
            ctx.Check("ui.mounted-button.usable", usable, "the button exists, is visible, enabled and sized",
                button == null ? "missing" : "visible " + button.IsRecursivelyVisible() + ", enabled " + button.IsEnabled + ", size " + button.Size.X + "x" + button.Size.Y);
            if (!usable)
            {
                yield break;
            }

            UiClickResult click = UiClick.Click(button);
            yield return ScenarioStep.Ticks(3);
            ctx.Check("ui.mounted-button.hit", click.PointInsideTarget && click.HitTarget && click.Clicked,
                "a real click hits the MountedSkirmisher button itself", click.Describe() + " (button " + UiClick.Describe(button) + ")");
            CompanionProfile profile = behavior.GetProfile(hero);
            ctx.Check("ui.mounted-button.profile", profile.Archetype == CombatArchetype.MountedSkirmisher && profile.ArchetypeSource == ValueSource.ManualOverride,
                "the profile is MountedSkirmisher / ManualOverride", profile.Archetype + "/" + profile.ArchetypeSource);
            ctx.Check("ui.mounted-button.selected", button.IsSelected && vm.RoleOptions[at].IsSelected,
                "the button and its option show IsSelected", "button " + button.IsSelected + ", option " + vm.RoleOptions[at].IsSelected);

            vm.ExecuteBack();
            yield return ScenarioStep.Ticks(3);
            o.Vm.ExecuteClose();
            bool closed = false;
            foreach (ScenarioStep step in RosterWindowScenario.WaitClosed(r => closed = r))
            {
                yield return step;
            }

            ctx.Check("ui.closed", closed, "Close pops the roster screen", closed ? "popped" : "still " + ScreenManager.TopScreen);
        }

        private static void Pin(CompanionSuiteBehavior behavior, Hero hero, CombatArchetype archetype)
        {
            CompanionProfile profile = behavior.GetProfile(hero);
            profile.SetManualArchetype(archetype);
            behavior.SetProfile(hero, profile);
        }

        private static void CheckNoRanged(IScenarioContext ctx, string id, Hero hero)
        {
            var hits = new List<string>();
            for (int slot = 0; slot < (int)EquipmentIndex.NumEquipmentSetSlots; slot++)
            {
                ItemObject item = hero.BattleEquipment.GetEquipmentFromSlot((EquipmentIndex)slot).Item;
                if (item != null && (item.Type == ItemObject.ItemTypeEnum.Bow || item.Type == ItemObject.ItemTypeEnum.Crossbow
                    || item.Type == ItemObject.ItemTypeEnum.Arrows || item.Type == ItemObject.ItemTypeEnum.Bolts))
                {
                    hits.Add(item.StringId);
                }
            }

            ctx.Check(id, hits.Count == 0, "no bow, crossbow, arrows or bolts in any slot", hits.Count == 0 ? "none" : string.Join(", ", hits));
        }

        private static List<ItemObject> WeaponSlotItems(Hero hero)
        {
            var items = new List<ItemObject>();
            for (int slot = (int)EquipmentIndex.WeaponItemBeginSlot; slot <= (int)EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                ItemObject item = hero.BattleEquipment.GetEquipmentFromSlot((EquipmentIndex)slot).Item;
                if (item != null)
                {
                    items.Add(item);
                }
            }

            return items;
        }

        private static string Describe(Hero hero)
        {
            var parts = new List<string>();
            for (int slot = 0; slot < (int)EquipmentIndex.NumEquipmentSetSlots; slot++)
            {
                ItemObject item = hero.BattleEquipment.GetEquipmentFromSlot((EquipmentIndex)slot).Item;
                if (item != null)
                {
                    parts.Add((EquipmentIndex)slot + "=" + item.StringId);
                }
            }

            return parts.Count == 0 ? "(empty)" : string.Join(", ", parts);
        }

        /// <summary>Puts the weapons, horse and harness the hero wears back into the inventory and empties those slots.</summary>
        private static void ReturnGear(Hero hero, ItemRoster roster)
        {
            EquipmentIndex[] slots = { EquipmentIndex.Weapon0, EquipmentIndex.Weapon1, EquipmentIndex.Weapon2, EquipmentIndex.Weapon3,
                EquipmentIndex.Horse, EquipmentIndex.HorseHarness };
            foreach (EquipmentIndex slot in slots)
            {
                EquipmentElement element = hero.BattleEquipment.GetEquipmentFromSlot(slot);
                if (element.Item != null)
                {
                    roster.AddToCounts(element.Item, 1);
                    hero.BattleEquipment.AddEquipmentToSlotWithoutAgent(slot, new EquipmentElement());
                }
            }
        }

        private static bool IsMelee(ItemObject item)
        {
            return item.Type == ItemObject.ItemTypeEnum.OneHandedWeapon || item.Type == ItemObject.ItemTypeEnum.TwoHandedWeapon
                || item.Type == ItemObject.ItemTypeEnum.Polearm;
        }

        private static ItemObject Item(string id)
        {
            return MBObjectManager.Instance.GetObject<ItemObject>(id);
        }

        private static IEnumerable<ItemObject> Items(IEnumerable<string> ids)
        {
            return ids.Select(Item);
        }

        private static int CountOf(ItemRoster roster, ItemObject item)
        {
            int total = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                ItemRosterElement row = roster.GetElementCopyAtIndex(i);
                if (row.EquipmentElement.Item == item)
                {
                    total += row.Amount;
                }
            }

            return total;
        }
    }
}
