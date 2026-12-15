using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using CompanionSuite.UI.Gauntlet;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// The Alt+A roster window (RosterGauntletScreen), which no scenario opened before: it once rendered without a
    /// background (non-existent sprite), listed the player as a row with a raw "Undefined" and had no buttons.
    /// Proven through the live screen: VM state, widget lookup (container, canvas/frame sprites resolved, close
    /// button, Muster button of a row) and a screenshot per state; plus the hotkey toggle of Open(). The empty
    /// state needs a clan without companions and is skipped (logged, not failed) when the campaign has some;
    /// nothing is saved. The hired hero, its party and any screen are removed again in the finally.
    /// </summary>
    public sealed class RosterWindowScenario : IScenario
    {
        private const int ScreenWaitTicks = 60;
        private const int CloseWaitTicks = 20;
        private const double MapReadySeconds = 120;

        public string Id => "companion.roster-window";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            ClanPartyService parties = SuiteServices.ClanPartyService;
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            bool wired = parties != null && behavior != null && SuiteServices.MusterService != null;
            ctx.Check("setup.services-roster", wired, "ClanPartyService, MusterService and the behavior available",
                wired ? "ok" : "at least one is null");
            if (!wired)
            {
                yield break;
            }

            // The suite may start this scenario while the campaign is still loading; a window pushed over a map that
            // is not ready keeps the loading screen up and no screenshot can be taken.
            Stopwatch mapWait = Stopwatch.StartNew();
            yield return ScenarioStep.Until(() => IsMapReady() || mapWait.Elapsed.TotalSeconds >= MapReadySeconds,
                MapReadySeconds + 5, "map screen ready, no loading window");
            yield return ScenarioStep.Ticks(1);
            bool mapReady = IsMapReady();
            ctx.Check("setup.map-ready", mapReady, "map screen on top and ready, no loading window",
                mapReady ? "ok" : "top " + ScreenManager.TopScreen + ", loading " + LoadingWindow.IsLoadingWindowActive);
            if (!mapReady)
            {
                yield break;
            }

            Hero leader = null;
            try
            {
                // ---- empty.*: only meaningful when the clan has no companion at all.
                int others = behavior.ManagedHeroes().Count(h => h != Hero.MainHero);
                if (others > 0)
                {
                    ctx.Log("empty.* skipped: " + others + " managed companion(s) already in the campaign and they are not removed safely");
                    ctx.Check("empty.skipped", true, "empty state needs a clan without companions",
                        "skipped, " + others + " companion(s) present");
                }
                else
                {
                    Opened empty = new Opened();
                    foreach (ScenarioStep step in OpenWindow(empty))
                    {
                        yield return step;
                    }

                    ctx.Check("empty.opened", empty.Vm != null, "TopScreen is RosterGauntletScreen with a VM and the container widget",
                        empty.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
                    if (empty.Vm != null)
                    {
                        ctx.Check("empty.has-no-rows", empty.Vm.HasNoRows && !empty.Vm.HasRows, "HasNoRows true, HasRows false",
                            "HasNoRows " + empty.Vm.HasNoRows);
                        ctx.Check("empty.text", !string.IsNullOrWhiteSpace(empty.Vm.EmptyText) && !empty.Vm.EmptyText.Contains("{="),
                            "EmptyText non-empty and resolved", "'" + empty.Vm.EmptyText + "'");
                        bool playerListed = empty.Vm.Heroes.Any(r => r.Hero == Hero.MainHero);
                        ctx.Check("empty.no-player-row", !playerListed && empty.Vm.Heroes.Count == 0, "Heroes empty, player not listed",
                            "rows " + empty.Vm.Heroes.Count + ", player listed " + playerListed);
                        CheckFrame(ctx, "empty", empty.Root);
                        ctx.Check("empty.close-button", FindVisible(empty.Root, "RosterCloseButton") != null,
                            "widget RosterCloseButton exists and is visible", "looked up");
                        CheckPlayerRow(ctx, "empty", empty);

                        foreach (ScenarioStep step in ctx.Screenshot("roster-empty"))
                        {
                            yield return step;
                        }

                        empty.Vm.ExecuteClose();
                        bool closed = false;
                        foreach (ScenarioStep step in WaitClosed(r => closed = r))
                        {
                            yield return step;
                        }

                        ctx.Check("empty.closed", closed, "VM close command pops the roster screen", closed ? "popped" : "still " + ScreenManager.TopScreen);
                    }
                }

                // ---- rows.*: one companion who leads an own party.
                leader = CompanionFixture.Hire(ctx, "R");
                if (!CompanionFixture.CheckJoined(ctx, leader, "R"))
                {
                    yield break;
                }

                bool created = parties.CreatePartyFor(leader);
                ctx.Check("setup.party-created", created, "CreatePartyFor returns true", created ? "ok" : "false");
                if (!created)
                {
                    yield break;
                }

                yield return ScenarioStep.Ticks(1);

                Opened rows = new Opened();
                foreach (ScenarioStep step in OpenWindow(rows))
                {
                    yield return step;
                }

                ctx.Check("rows.opened", rows.Vm != null, "TopScreen is RosterGauntletScreen with a VM and the container widget",
                    rows.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
                if (rows.Vm != null)
                {
                    RosterItemVM row = rows.Vm.Heroes.FirstOrDefault(r => r.Hero == leader);
                    bool oneRow = rows.Vm.HasRows && !rows.Vm.HasNoRows && rows.Vm.Heroes.Count(r => r.Hero != Hero.MainHero) >= 1
                        && row != null && rows.Vm.Heroes.All(r => r.Hero != Hero.MainHero);
                    ctx.Check("rows.hero-listed", oneRow, "the hired hero is listed, the player is not",
                        "rows " + rows.Vm.Heroes.Count + ", hero listed " + (row != null));
                    if (row != null)
                    {
                        bool role = !string.IsNullOrWhiteSpace(row.RoleText) && !row.RoleText.Contains("Undefined") && !row.RoleText.Contains("{=");
                        ctx.Check("rows.role-text", role, "RoleText is a localized label, not 'Undefined'", "'" + row.RoleText + "'");
                        ctx.Check("rows.can-muster", row.CanMuster, "CanMuster true for a party leader", row.CanMuster.ToString());

                        Widget musterButton = rows.Root.GetAllChildrenOfTypeRecursive<ButtonWidget>(
                            b => b.Children.OfType<TextWidget>().Any(t => t.Text == row.MusterText)).FirstOrDefault();
                        bool shown = musterButton != null && musterButton.IsVisible && Width(musterButton) > 0f && Height(musterButton) > 0f;
                        ctx.Check("rows.muster-button", shown, "a visible Muster button widget with text '" + row.MusterText + "'",
                            musterButton == null ? "not found" : "visible " + musterButton.IsVisible + ", size " + Width(musterButton) + "x" + Height(musterButton));
                    }

                    CheckFrame(ctx, "rows", rows.Root);
                    ctx.Check("rows.close-button", FindVisible(rows.Root, "RosterCloseButton") != null,
                        "widget RosterCloseButton exists and is visible", "looked up");
                    CheckPlayerRow(ctx, "rows", rows);

                    foreach (ScenarioStep step in ctx.Screenshot("roster-rows"))
                    {
                        yield return step;
                    }

                    rows.Vm.ExecuteClose();
                    bool closed = false;
                    foreach (ScenarioStep step in WaitClosed(r => closed = r))
                    {
                        yield return step;
                    }

                    ctx.Check("rows.closed", closed, "VM close command pops the roster screen", closed ? "popped" : "still " + ScreenManager.TopScreen);
                }

                // ---- player.*: the "Your character" row shows a detail block inside the roster; Back returns to the list;
                // "Open character screen" closes the roster and pushes the vanilla CharacterDeveloperState.
                ctx.Check("player.no-inquiry-before", !InformationManager.IsAnyInquiryActive(), "no inquiry active before the player checks",
                    "inquiry " + InformationManager.IsAnyInquiryActive());
                Opened player = new Opened();
                foreach (ScenarioStep step in OpenWindow(player))
                {
                    yield return step;
                }

                ctx.Check("player.opened", player.Vm != null, "TopScreen is RosterGauntletScreen with a VM", player.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
                if (player.Vm != null)
                {
                    ctx.Check("player.starts-in-list", !player.Vm.IsPlayerDetailOpen && player.Vm.ShowPlayerRow, "a fresh window starts in list mode",
                        "detail open " + player.Vm.IsPlayerDetailOpen);

                    player.Vm.ExecuteSelectPlayer();
                    yield return ScenarioStep.Ticks(3);
                    Widget detail = FindVisible(player.Root, "PlayerDetail");
                    Widget list = player.Root.FindChild("HeroScroll", true);
                    bool detailShown = player.Vm.IsPlayerDetailOpen && detail != null && Width(detail) > 0f && Height(detail) > 0f
                        && (list == null || !list.IsRecursivelyVisible()) && ScreenManager.TopScreen is RosterGauntletScreen
                        && !InformationManager.IsAnyInquiryActive();
                    ctx.Check("player.detail-shown", detailShown, "roster still on top, IsPlayerDetailOpen, PlayerDetail visible, list hidden, no inquiry",
                        "detail open " + player.Vm.IsPlayerDetailOpen + ", detail " + (detail == null ? "missing/hidden" : "visible")
                        + ", list visible " + (list != null && list.IsRecursivelyVisible()) + ", top " + ScreenManager.TopScreen);

                    // The row is replaced by the detail block, so title and status are not shown twice.
                    Widget playerRow = player.Root.FindChild("PlayerRow", true);
                    bool rowHidden = playerRow == null || !playerRow.IsRecursivelyVisible();
                    ctx.Check("player.row-hidden-in-detail", rowHidden && detail != null && detail.IsRecursivelyVisible() && !player.Vm.ShowPlayerRow,
                        "in detail mode PlayerRow is not visible and PlayerDetail is",
                        "row visible " + (playerRow != null && playerRow.IsRecursivelyVisible()) + ", detail " + (detail != null && detail.IsRecursivelyVisible()));

                    foreach (ScenarioStep step in ctx.Screenshot("roster-player"))
                    {
                        yield return step;
                    }

                    player.Vm.ExecuteBackToList();
                    yield return ScenarioStep.Ticks(3);
                    Widget listAgain = player.Root.FindChild("HeroScroll", true);
                    bool backToList = !player.Vm.IsPlayerDetailOpen && player.Vm.ShowPlayerRow && FindVisible(player.Root, "PlayerDetail") == null
                        && listAgain != null && listAgain.IsRecursivelyVisible();
                    ctx.Check("player.back-to-list", backToList, "Back hides the detail block and shows the list again",
                        "detail open " + player.Vm.IsPlayerDetailOpen + ", list visible " + (listAgain != null && listAgain.IsRecursivelyVisible()));

                    player.Vm.ExecuteSelectPlayer();
                    yield return ScenarioStep.Ticks(2);
                    player.Vm.ExecuteOpenCharacterScreen();
                    bool developer = false;
                    for (int tick = 0; tick < ScreenWaitTicks && !developer; tick++)
                    {
                        yield return ScenarioStep.Ticks(1);
                        developer = Game.Current.GameStateManager.ActiveState is CharacterDeveloperState;
                    }

                    bool rosterGone = !(ScreenManager.TopScreen is RosterGauntletScreen);
                    ctx.Check("player.opens-character-screen", developer && rosterGone,
                        "Open character screen closes the roster and the active game state is CharacterDeveloperState",
                        "state " + Game.Current.GameStateManager.ActiveState + ", top screen " + ScreenManager.TopScreen);

                    if (developer)
                    {
                        Game.Current.GameStateManager.PopState(0);
                    }

                    bool mapBack = false;
                    for (int tick = 0; tick < ScreenWaitTicks && !mapBack; tick++)
                    {
                        yield return ScenarioStep.Ticks(1);
                        mapBack = Game.Current.GameStateManager.ActiveState is MapState;
                    }

                    ctx.Check("player.map-back", mapBack, "MapState active again after popping the character screen",
                        "state " + Game.Current.GameStateManager.ActiveState);
                }

                // ---- toggle.*: the hotkey opens, the second press closes, the third opens a fresh window.
                RosterGauntletScreen.Open();
                yield return ScenarioStep.Ticks(2);
                RosterGauntletScreen first = ScreenManager.TopScreen as RosterGauntletScreen;
                ctx.Check("toggle.first-open", first != null, "first Open() puts the roster on top", ScreenManager.TopScreen?.ToString() ?? "null");

                RosterGauntletScreen.Open();
                yield return ScenarioStep.Ticks(2);
                bool toggledOff = !(ScreenManager.TopScreen is RosterGauntletScreen);
                ctx.Check("toggle.second-closes", toggledOff, "second Open() closes the roster (toggle)",
                    toggledOff ? "closed" : "still open");

                RosterGauntletScreen.Open();
                yield return ScenarioStep.Ticks(2);
                RosterGauntletScreen third = ScreenManager.TopScreen as RosterGauntletScreen;
                ctx.Check("toggle.third-reopens", third != null && !ReferenceEquals(third, first),
                    "third Open() opens a fresh roster (no stale screen)",
                    third == null ? "not open" : (ReferenceEquals(third, first) ? "same stale instance" : "new instance"));
            }
            finally
            {
                // An inquiry left over would block the next scenario's input.
                for (int guard = 0; guard < 4 && InformationManager.IsAnyInquiryActive(); guard++)
                {
                    InformationManager.HideInquiry();
                }

                // A character screen left over from the player.* checks would hide the map.
                for (int guard = 0; guard < 4 && Game.Current != null && Game.Current.GameStateManager.ActiveState is CharacterDeveloperState; guard++)
                {
                    Game.Current.GameStateManager.PopState(0);
                }

                // A window left open by a failed path would keep a screen on top and its focus layer on the input.
                for (int guard = 0; guard < 4 && Game.Current != null && Game.Current.GameStateManager.ActiveState is MusterState; guard++)
                {
                    Game.Current.GameStateManager.PopState(0);
                }

                for (int guard = 0; guard < 4 && ScreenManager.TopScreen is RosterGauntletScreen; guard++)
                {
                    ScreenManager.PopScreen();
                }

                if (leader != null)
                {
                    MobileParty party = leader.PartyBelongedTo;
                    if (party != null && party != MobileParty.MainParty)
                    {
                        DestroyPartyAction.Apply(null, party);
                    }

                    if (leader.Clan == Clan.PlayerClan)
                    {
                        RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, leader);
                    }
                }
            }

            // ---- cleanup, asserted after the finally block's work.
            bool noWindow = !(ScreenManager.TopScreen is RosterGauntletScreen) && !(ScreenManager.TopScreen is MusterGauntletScreen);
            ctx.Check("cleanup.no-window", noWindow, "no roster or Muster window left on top", noWindow ? "ok" : "still " + ScreenManager.TopScreen);
            if (leader != null)
            {
                bool gone = leader.Clan != Clan.PlayerClan && !behavior.ManagedHeroes().Contains(leader);
                ctx.Check("cleanup.companion-removed", gone, "hired companion no longer in the clan or managed",
                    "clan " + (leader.Clan?.StringId ?? "none") + ", managed " + behavior.ManagedHeroes().Contains(leader));
                bool partyGone = leader.PartyBelongedTo == null || leader.PartyBelongedTo == MobileParty.MainParty || !leader.PartyBelongedTo.IsActive;
                ctx.Check("cleanup.party-gone", partyGone, "leader no longer leads an active own party", partyGone ? "ok" : "party still active");
            }
        }

        private sealed class Opened
        {
            public RosterVM Vm;
            public Widget Root;
        }

        /// <summary>The "Your character" row: widget PlayerRow exists and is visible, and the VM carries the player's name.</summary>
        private static void CheckPlayerRow(IScenarioContext ctx, string tag, Opened opened)
        {
            Widget playerRow = FindVisible(opened.Root, "PlayerRow");
            ctx.Check(tag + ".player-row", playerRow != null && Width(playerRow) > 0f && Height(playerRow) > 0f,
                "widget PlayerRow exists, is visible and has a size",
                playerRow == null ? "missing or hidden" : "size " + Width(playerRow) + "x" + Height(playerRow));
            string expected = Hero.MainHero.Name?.ToString();
            ctx.Check(tag + ".player-name", opened.Vm.HasPlayer && opened.Vm.PlayerNameText == expected,
                "VM player name equals Hero.MainHero.Name", "'" + opened.Vm.PlayerNameText + "' vs '" + expected + "'");

            // Rows state only: the list sits below the row (its offset is a fixed constant, the row height is native).
            Widget list = opened.Root.FindChild("HeroScroll", true);
            if (playerRow != null && list != null && list.IsRecursivelyVisible())
            {
                ctx.Check(tag + ".list-below-row", list.GlobalPosition.Y >= playerRow.GlobalPosition.Y + playerRow.Size.Y - 0.5f,
                    "HeroScroll starts at or below the bottom of PlayerRow (global coordinates)",
                    "list top " + list.GlobalPosition.Y + ", row bottom " + (playerRow.GlobalPosition.Y + playerRow.Size.Y));
            }
        }

        /// <summary>The container is there and sized, and the popup canvas and frame sprites resolved (the original defect).</summary>
        private static void CheckFrame(IScenarioContext ctx, string tag, Widget root)
        {
            Widget container = FindVisible(root, "RosterContainer");
            ctx.Check(tag + ".container", container != null && Width(container) > 0f && Height(container) > 0f,
                "widget RosterContainer exists, is visible and has a size",
                container == null ? "missing or hidden" : "size " + Width(container) + "x" + Height(container));
            if (container == null)
            {
                return;
            }

            // Read each widget's sprite once (own sprite, else its brush's default layer): the getter is not stable
            // enough to call twice in separate lambdas (the first rig run hit a NullReferenceException there).
            List<string> visibleSprites = new List<string>();
            foreach (Widget w in container.GetAllChildrenRecursive(x => x != null))
            {
                string name = SpriteNameOf(w);
                if (name != null && w.IsVisible)
                {
                    visibleSprites.Add(name);
                }
            }

            string names = string.Join(", ", visibleSprites.Distinct());
            bool canvas = visibleSprites.Any(n => n.IndexOf("canvas", StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("gradient", StringComparison.OrdinalIgnoreCase) < 0);
            bool frame = visibleSprites.Any(n => n.IndexOf("frame", StringComparison.OrdinalIgnoreCase) >= 0);
            ctx.Check(tag + ".canvas-sprite", canvas, "a visible widget with the native popup canvas sprite resolved (not null)", "sprites: " + names);
            ctx.Check(tag + ".frame-sprite", frame, "a visible widget with the native frame_9 sprite resolved (not null)", "sprites: " + names);
        }

        /// <summary>True when no loading window is up and the top screen is the map screen reporting IsReady.</summary>
        private static bool IsMapReady()
        {
            if (Campaign.Current == null || LoadingWindow.IsLoadingWindowActive)
            {
                return false;
            }

            ScreenBase top = ScreenManager.TopScreen;
            PropertyInfo isReady = top == null || top.GetType().Name.IndexOf("MapScreen", StringComparison.Ordinal) < 0
                ? null
                : top.GetType().GetProperty("IsReady", BindingFlags.Public | BindingFlags.Instance);
            return isReady != null && isReady.PropertyType == typeof(bool) && (bool)isReady.GetValue(top, null);
        }

        private static string SpriteNameOf(Widget w)
        {
            try
            {
                // BrushWidget hides Widget.Sprite with "new": an ImageWidget's Sprite attribute lives in the default
                // layer of its brush's default style, so it must be read through the BrushWidget type.
                BrushWidget brushWidget = w as BrushWidget;
                TaleWorlds.TwoDimension.Sprite sprite = brushWidget != null ? brushWidget.Sprite : (w == null ? null : w.Sprite);
                return sprite == null ? null : sprite.Name;
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        private static float Width(Widget w)
        {
            return w.Right - w.Left;
        }

        private static float Height(Widget w)
        {
            return w.Bottom - w.Top;
        }

        private static Widget FindVisible(Widget root, string id)
        {
            Widget widget = root == null ? null : root.FindChild(id, true);
            return widget != null && widget.IsVisible ? widget : null;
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

        private static IEnumerable<ScenarioStep> WaitClosed(Action<bool> report)
        {
            for (int tick = 0; tick < CloseWaitTicks; tick++)
            {
                yield return ScenarioStep.Ticks(1);
                if (!(ScreenManager.TopScreen is RosterGauntletScreen))
                {
                    report(true);
                    yield break;
                }
            }

            report(false);
        }
    }
}
