using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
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
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// The Alt+A roster window (RosterGauntletScreen), a grid of portrait tiles (the player first, then the
    /// companions). It once rendered without a background (non-existent sprite), listed the player as a row with a
    /// raw "Undefined" and had no buttons. Proven through the live screen: VM state, widget lookup (container,
    /// canvas/frame sprites resolved, close button, one tile widget per hero with a real vanilla portrait), a
    /// screenshot per state (1, 6 and 16 hired companions) and the click paths (player tile -> detail, companion
    /// tile -> hero inquiry); plus the hotkey toggle of Open(). The empty state needs a clan without companions and
    /// is skipped (logged, not failed) when the campaign has some; nothing is saved. Every hired hero, its party and
    /// any screen are removed again in the finally.
    /// </summary>
    public sealed class RosterWindowScenario : IScenario
    {
        private const int ScreenWaitTicks = 60;
        private const int CloseWaitTicks = 20;
        private const double MapReadySeconds = 120;
        private const int TilesPerRow = 6;

        public string Id => "companion.roster-window";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            ClanPartyService parties = SuiteServices.ClanPartyService;
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            bool wired = parties != null && behavior != null;
            ctx.Check("setup.services-roster", wired, "ClanPartyService and the behavior available",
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
            var hired = new List<Hero>();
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
                        bool onlyPlayer = empty.Vm.Heroes.Count == 1 && empty.Vm.Heroes[0].IsPlayer && empty.Vm.Heroes[0].Hero == Hero.MainHero;
                        ctx.Check("empty.player-tile-only", onlyPlayer, "exactly one tile, the player's",
                            "tiles " + empty.Vm.Heroes.Count + ", player first " + (empty.Vm.Heroes.Count > 0 && empty.Vm.Heroes[0].IsPlayer));
                        Widget emptyText = empty.Root.GetAllChildrenOfTypeRecursive<TextWidget>(t => t.Text == empty.Vm.EmptyText).FirstOrDefault();
                        Widget emptyGrid = empty.Root.FindChild("HeroList", true);
                        ctx.Check("empty.text-below-player-tile", emptyText != null && emptyText.IsRecursivelyVisible() && emptyGrid != null
                            && emptyText.GlobalPosition.Y >= emptyGrid.GlobalPosition.Y + emptyGrid.Size.Y - 0.5f,
                            "the empty text widget is visible below the player tile",
                            emptyText == null ? "not found" : "text top " + emptyText.GlobalPosition.Y + ", grid top " + (emptyGrid == null ? -1f : emptyGrid.GlobalPosition.Y));
                        CheckFrame(ctx, "empty", empty.Root);
                        ctx.Check("empty.close-button", FindVisible(empty.Root, "RosterCloseButton") != null,
                            "widget RosterCloseButton exists and is visible", "looked up");
                        CheckPlayerTile(ctx, "empty", empty);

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

                // ---- grid-1 / grid-6 / grid-16: hired companions (the first leads an own party), the window must show
                // one tile per hero with a real portrait, wrap, and not overlap the footer.
                leader = CompanionFixture.Hire(ctx, "R");
                hired.Add(leader);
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

                int[] stateCompanions = { 1, 6, 16 };
                foreach (int target in stateCompanions)
                {
                    bool joinedAll = true;
                    while (hired.Count < target)
                    {
                        Hero extra = CompanionFixture.Hire(ctx, "R" + (hired.Count + 1));
                        hired.Add(extra);
                        joinedAll &= CompanionFixture.CheckJoined(ctx, extra, "R" + hired.Count);
                    }

                    if (!joinedAll)
                    {
                        yield break;
                    }

                    yield return ScenarioStep.Ticks(1);
                    foreach (ScenarioStep step in CheckGridState(ctx, "grid-" + target, others + target))
                    {
                        yield return step;
                    }
                }

                // ---- click.*: a real mouse click instead of a VM call. The engine's own hit test (the one a mouse press
                // runs) must land on the row button, not on a child that swallows the press; the click then goes to
                // whatever that hit test returned. A child panel without DoNotAcceptEvents made the rows dead in-game.
                Opened clicks = new Opened();
                foreach (ScenarioStep step in OpenWindow(clicks))
                {
                    yield return step;
                }

                ctx.Check("click.opened", clicks.Vm != null, "TopScreen is RosterGauntletScreen with a VM", clicks.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
                RosterItemVM clickRow = clicks.Vm == null ? null : clicks.Vm.Heroes.FirstOrDefault(r => r.Hero == leader);
                ButtonWidget heroRow = clickRow == null ? null : FindHeroRow(clicks.Root, clickRow.NameText);
                ButtonWidget playerRowButton = clicks.Root == null ? null : clicks.Root.FindChild("PlayerRow", true) as ButtonWidget;
                ctx.Check("click.rows-found", heroRow != null && playerRowButton != null, "the hero's row button and PlayerRow are found",
                    "hero row " + (heroRow != null) + ", player row " + (playerRowButton != null));
                if (heroRow != null && playerRowButton != null)
                {
                    ButtonWidget musterInRow = heroRow.GetAllChildrenOfTypeRecursive<ButtonWidget>(b => b != heroRow).FirstOrDefault();

                    // Real clicks through the engine's hit test (TestRig UiClick): a point on the row's text (left of the
                    // Muster button), the row's far left edge, the player row and the Muster button.
                    // The far left edge lies in the panel's left margin, so it reaches the row button even without the
                    // fix: a control for the hit test, and the workaround the deployed build had.
                    long logStart = SuiteLogLength();
                    System.Numerics.Vector2 leftEdge = heroRow.GlobalPosition + new System.Numerics.Vector2(8f, heroRow.Size.Y / 2f);
                    System.Numerics.Vector2 onText = UiClick.PointIn(heroRow, 0.3f);
                    System.Numerics.Vector2 onPlayer = UiClick.PointIn(playerRowButton, 0.3f);
                    bool inside = heroRow.IsPointInsideMeasuredArea(onText) && heroRow.IsPointInsideMeasuredArea(leftEdge)
                        && playerRowButton.IsPointInsideMeasuredArea(onPlayer);
                    ctx.Check("click.points-inside", inside, "the probe points lie inside the measured area of their rows (same coordinate space as the hit test)",
                        "row at " + heroRow.GlobalPosition + " size " + heroRow.Size + ", point " + onText);

                    Widget hitText = UiClick.HitAt(clicks.Root, onText);
                    ctx.Check("click.row-hit", hitText == heroRow, "a press on the row's text lands on the row button",
                        "hit " + UiClick.Describe(hitText));
                    Widget hitEdge = UiClick.HitAt(clicks.Root, leftEdge);
                    ctx.Check("click.row-left-edge-hit", hitEdge == heroRow, "a press on the row's far left edge lands on the row button",
                        "hit " + UiClick.Describe(hitEdge));
                    if (musterInRow == null || !musterInRow.IsVisible)
                    {
                        ctx.Check("click.muster-hit", false, "the Muster button inside the row stays clickable on its own",
                            musterInRow == null ? "Muster button not found" : "Muster button hidden");
                    }
                    else
                    {
                        Widget hitMuster = UiClick.HitAt(clicks.Root, UiClick.PointIn(musterInRow));
                        ctx.Check("click.muster-hit", hitMuster == musterInRow, "the Muster button inside the row stays clickable on its own",
                            "hit " + UiClick.Describe(hitMuster));
                    }

                    // Player row: the click must land on PlayerRow and open the detail block inside the window.
                    UiClickResult playerClick = UiClick.Click(playerRowButton, 0.3f);
                    ctx.Check("click.player-row-hit", playerClick.HitTarget && playerClick.Clicked, "a press on the 'Your character' row lands on PlayerRow",
                        playerClick.Describe());
                    yield return ScenarioStep.Ticks(3);
                    ctx.Check("click.player-row-opens-detail", clicks.Vm.IsPlayerDetailOpen && ScreenManager.TopScreen is RosterGauntletScreen,
                        "clicking the 'Your character' row opens the player detail", "detail open " + clicks.Vm.IsPlayerDetailOpen);
                    clicks.Vm.ExecuteBackToList();
                    yield return ScenarioStep.Ticks(3);

                    ctx.Check("click.no-inquiry-before-row", !InformationManager.IsAnyInquiryActive(), "no inquiry is active before the row click",
                        "inquiry " + InformationManager.IsAnyInquiryActive());

                    // Hero row: the click closes the window and opens the role editor (where Auto is set). The harness
                    // closes inquiries on its own tick, so the inquiry is read right after the click.
                    UiClickResult rowClick = UiClick.Click(heroRow, 0.3f);
                    bool editor = InformationManager.IsAnyInquiryActive();
                    bool rosterGone = !(ScreenManager.TopScreen is RosterGauntletScreen);
                    ctx.Check("click.row-opens-role-editor", rowClick.HitTarget && editor && rosterGone, "clicking the hero row closes the window and opens the role editor",
                        rowClick.Describe() + ", inquiry " + editor + ", top " + ScreenManager.TopScreen);

                    // Proof log: the click and its result are in the mod log, so a dead click shows up in the player's log.
                    string log = ReadSuiteLog(logStart);
                    bool logged = log.Contains("UI click: roster row " + leader.Name + " -> role editor")
                        && log.Contains("UI window: role editor " + leader.Name + " opened")
                        && log.Contains("UI click: roster row 'Your character' -> player detail");
                    ctx.Check("click.logged", logged, "the mod log records the row clicks and the role editor opening",
                        log.Length == 0 ? "log empty or unreadable: " + SuiteLog.LogPath : "row click " + log.Contains("UI click: roster row " + leader.Name)
                        + ", editor " + log.Contains("UI window: role editor " + leader.Name + " opened")
                        + ", player row " + log.Contains("UI click: roster row 'Your character'"));
                    for (int guard = 0; guard < 4 && InformationManager.IsAnyInquiryActive(); guard++)
                    {
                        InformationManager.HideInquiry();
                    }
                }

                if (ScreenManager.TopScreen is RosterGauntletScreen && clicks.Vm != null)
                {
                    clicks.Vm.ExecuteClose();
                    foreach (ScenarioStep step in WaitClosed(r => { }))
                    {
                        yield return step;
                    }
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
                    ctx.Check("player.starts-in-list", !player.Vm.IsPlayerDetailOpen && player.Vm.ShowRows, "a fresh window starts in list mode",
                        "detail open " + player.Vm.IsPlayerDetailOpen);

                    player.Vm.Heroes[0].ExecuteSelect();
                    yield return ScenarioStep.Ticks(3);
                    Widget detail = FindVisible(player.Root, "PlayerDetail");
                    Widget list = player.Root.FindChild("HeroScroll", true);
                    bool detailShown = player.Vm.IsPlayerDetailOpen && detail != null && Width(detail) > 0f && Height(detail) > 0f
                        && (list == null || !list.IsRecursivelyVisible()) && ScreenManager.TopScreen is RosterGauntletScreen
                        && !InformationManager.IsAnyInquiryActive();
                    ctx.Check("player.detail-shown", detailShown, "roster still on top, IsPlayerDetailOpen, PlayerDetail visible, list hidden, no inquiry",
                        "detail open " + player.Vm.IsPlayerDetailOpen + ", detail " + (detail == null ? "missing/hidden" : "visible")
                        + ", list visible " + (list != null && list.IsRecursivelyVisible()) + ", top " + ScreenManager.TopScreen);

                    // The tile grid is replaced by the detail block, so title and status are not shown twice.
                    Widget grid = player.Root.FindChild("HeroList", true);
                    bool gridHidden = grid == null || !grid.IsRecursivelyVisible();
                    ctx.Check("player.tiles-hidden-in-detail", gridHidden && detail != null && detail.IsRecursivelyVisible() && !player.Vm.ShowRows,
                        "in detail mode the tile grid is not visible and PlayerDetail is",
                        "grid visible " + (grid != null && grid.IsRecursivelyVisible()) + ", detail " + (detail != null && detail.IsRecursivelyVisible()));

                    // The "select a companion" subtitle does not apply to the player detail.
                    Widget subtitle = player.Root.FindChild("RosterSubtitle", true);
                    ctx.Check("player.subtitle-hidden-in-detail", subtitle != null && !subtitle.IsRecursivelyVisible() && !player.Vm.ShowSubtitle,
                        "in detail mode the subtitle widget exists and is not recursively visible",
                        subtitle == null ? "subtitle widget not found" : "recursively visible " + subtitle.IsRecursivelyVisible());

                    foreach (ScenarioStep step in ctx.Screenshot("roster-player"))
                    {
                        yield return step;
                    }

                    player.Vm.ExecuteBackToList();
                    yield return ScenarioStep.Ticks(3);
                    Widget listAgain = player.Root.FindChild("HeroScroll", true);
                    bool backToList = !player.Vm.IsPlayerDetailOpen && player.Vm.ShowRows && FindVisible(player.Root, "PlayerDetail") == null
                        && listAgain != null && listAgain.IsRecursivelyVisible();
                    ctx.Check("player.back-to-list", backToList, "Back hides the detail block and shows the list again",
                        "detail open " + player.Vm.IsPlayerDetailOpen + ", list visible " + (listAgain != null && listAgain.IsRecursivelyVisible()));

                    Widget subtitleAgain = player.Root.FindChild("RosterSubtitle", true);
                    ctx.Check("player.subtitle-back-in-list", subtitleAgain != null && subtitleAgain.IsRecursivelyVisible() && player.Vm.ShowSubtitle,
                        "after Back the subtitle is visible again",
                        subtitleAgain == null ? "subtitle widget not found" : "recursively visible " + subtitleAgain.IsRecursivelyVisible());

                    player.Vm.Heroes[0].ExecuteSelect();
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

                // ---- click.*: a companion tile closes the roster and opens that hero's management inquiry (HeroScreen).
                Opened click = new Opened();
                foreach (ScenarioStep step in OpenWindow(click))
                {
                    yield return step;
                }

                ctx.Check("click.opened", click.Vm != null, "TopScreen is RosterGauntletScreen with a VM", click.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
                if (click.Vm != null)
                {
                    RosterItemVM leaderTile = click.Vm.Heroes.FirstOrDefault(r => r.Hero == leader);
                    ctx.Check("click.tile-found", leaderTile != null, "the companion's tile exists", leaderTile == null ? "missing" : "ok");
                    if (leaderTile != null)
                    {
                        // Closing the roster and showing the inquiry are synchronous; read both before the next frame,
                        // because the harness closes any open inquiry on its own tick.
                        leaderTile.ExecuteSelect();
                        bool inquiry = InformationManager.IsAnyInquiryActive();
                        bool rosterGone = !(ScreenManager.TopScreen is RosterGauntletScreen);
                        ctx.Check("click.opens-hero-screen", inquiry && rosterGone, "the roster closes and the hero inquiry is active",
                            "inquiry " + inquiry + ", top " + ScreenManager.TopScreen);

                        for (int guard = 0; guard < 4 && InformationManager.IsAnyInquiryActive(); guard++)
                        {
                            InformationManager.HideInquiry();
                            yield return ScenarioStep.Ticks(1);
                        }

                        bool clear = !InformationManager.IsAnyInquiryActive() && !(ScreenManager.TopScreen is RosterGauntletScreen);
                        ctx.Check("click.closed-clean", clear, "no inquiry and no roster window left", "inquiry " + InformationManager.IsAnyInquiryActive() + ", top " + ScreenManager.TopScreen);
                    }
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

                foreach (Hero h in hired)
                {
                    MobileParty party = h.PartyBelongedTo;
                    if (party != null && party != MobileParty.MainParty)
                    {
                        DestroyPartyAction.Apply(null, party);
                    }

                    if (h.Clan == Clan.PlayerClan)
                    {
                        RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, h);
                    }
                }
            }

            // ---- cleanup, asserted after the finally block's work.
            bool noWindow = !(ScreenManager.TopScreen is RosterGauntletScreen) && !(ScreenManager.TopScreen is MusterGauntletScreen);
            ctx.Check("cleanup.no-window", noWindow, "no roster or Muster window left on top", noWindow ? "ok" : "still " + ScreenManager.TopScreen);
            if (hired.Count > 0)
            {
                int stillThere = hired.Count(h => h.Clan == Clan.PlayerClan || behavior.ManagedHeroes().Contains(h));
                ctx.Check("cleanup.companions-removed", stillThere == 0, "all " + hired.Count + " hired companions no longer in the clan or managed",
                    stillThere + " still in the clan or managed");
                bool partyGone = hired.All(h => h.PartyBelongedTo == null || h.PartyBelongedTo == MobileParty.MainParty || !h.PartyBelongedTo.IsActive);
                ctx.Check("cleanup.party-gone", partyGone, "no hired hero leads an active own party", partyGone ? "ok" : "party still active");
            }
        }

        private sealed class Opened
        {
            public RosterVM Vm;
            public Widget Root;
        }

        /// <summary>The player's tile: first in the VM, carries the player's name, and its widget exists, is visible and sized.</summary>
        private static void CheckPlayerTile(IScenarioContext ctx, string tag, Opened opened)
        {
            Widget grid = opened.Root.FindChild("HeroList", true);
            Widget firstTile = grid == null ? null : grid.Children.FirstOrDefault();
            bool shown = firstTile != null && firstTile.IsRecursivelyVisible() && Width(firstTile) > 0f && Height(firstTile) > 0f;
            ctx.Check(tag + ".player-tile", shown, "the first tile widget exists, is visible and has a size",
                firstTile == null ? "missing" : "visible " + firstTile.IsRecursivelyVisible() + ", size " + Width(firstTile) + "x" + Height(firstTile));
            string expected = Hero.MainHero.Name?.ToString();
            RosterItemVM first = opened.Vm.Heroes.FirstOrDefault();
            ctx.Check(tag + ".player-name", first != null && first.IsPlayer && first.NameText == expected,
                "the first tile is the player's, named like Hero.MainHero", "'" + (first == null ? null : first.NameText) + "' vs '" + expected + "'");
        }

        /// <summary>
        /// One grid state with the window open: tile count, player first, a real portrait on every tile, wrapping,
        /// no overlap with the footer, scrollbar when the grid overflows; screenshot; close.
        /// </summary>
        private static IEnumerable<ScenarioStep> CheckGridState(IScenarioContext ctx, string tag, int companions)
        {
            Opened o = new Opened();
            foreach (ScenarioStep step in OpenWindow(o))
            {
                yield return step;
            }

            ctx.Check(tag + ".opened", o.Vm != null, "TopScreen is RosterGauntletScreen with a VM and the container widget",
                o.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
            if (o.Vm == null)
            {
                yield break;
            }

            // Portrait textures bind on the first frames after the movie loads.
            yield return ScenarioStep.Ticks(8);

            int expected = companions + 1;
            ctx.Check(tag + ".tile-count", o.Vm.Heroes.Count == expected, expected + " tiles (" + companions + " companions + the player)",
                "VM tiles " + o.Vm.Heroes.Count);
            ctx.Check(tag + ".player-first", o.Vm.Heroes.Count > 0 && o.Vm.Heroes[0].IsPlayer && o.Vm.Heroes[0].Hero == Hero.MainHero
                && o.Vm.Heroes.Count(r => r.IsPlayer) == 1, "exactly one player tile and it is first",
                "player tiles " + o.Vm.Heroes.Count(r => r.IsPlayer));
            bool texts = o.Vm.Heroes.All(r => !string.IsNullOrWhiteSpace(r.NameText) && !string.IsNullOrWhiteSpace(r.StatusText)
                && !r.StatusText.Contains("{=") && !r.StatusText.Contains("Undefined"));
            ctx.Check(tag + ".tile-texts", texts, "every tile has a name and a resolved status line", texts ? "ok" : "a tile has an empty or unresolved text");
            CheckPlayerTile(ctx, tag, o);

            Widget grid = o.Root.FindChild("HeroList", true);
            List<Widget> tiles = grid == null ? new List<Widget>() : grid.Children.ToList();
            ctx.Check(tag + ".tile-widgets", tiles.Count == expected && tiles.All(t => t.IsRecursivelyVisible() && Width(t) > 0f && Height(t) > 0f),
                expected + " visible tile widgets in HeroList", "widgets " + tiles.Count);

            // Real vanilla portrait: an ImageIdentifierWidget with a non-empty ImageId on every tile.
            int portraits = tiles.Count(t => t.GetAllChildrenRecursive(x => x is ImageIdentifierWidget).OfType<ImageIdentifierWidget>()
                .Any(w => !string.IsNullOrEmpty(w.ImageId)));
            ctx.Check(tag + ".portraits", portraits == expected && expected > 0, "every tile has an ImageIdentifierWidget with a non-empty ImageId",
                portraits + " of " + expected);

            // Wrapping: TilesPerRow columns, so 7+ tiles need more than one row.
            int rows = tiles.Select(t => (int)System.Math.Round(t.GlobalPosition.Y)).Distinct().Count();
            int expectedRows = (expected + TilesPerRow - 1) / TilesPerRow;
            ctx.Check(tag + ".wraps", rows == expectedRows && (expected <= TilesPerRow || rows > 1), "tiles wrap into " + expectedRows + " row(s) of " + TilesPerRow,
                "distinct row Y values " + rows);

            // Fit or scroll: the visible area ends above the footer; an overflowing grid shows its scrollbar, a fitting one lies inside it.
            Widget clip = o.Root.FindChild("ClipRect", true);
            Widget footer = o.Root.FindChild("RosterCloseFooter", true);
            Widget scrollbar = o.Root.FindChild("Scrollbar", true);
            if (grid != null && clip != null && footer != null)
            {
                float clipBottom = clip.GlobalPosition.Y + clip.Size.Y;
                bool aboveFooter = clipBottom <= footer.GlobalPosition.Y + 0.5f;
                bool overflow = grid.Size.Y > clip.Size.Y + 0.5f;
                bool inside = tiles.All(t => t.GlobalPosition.X + t.Size.X <= clip.GlobalPosition.X + clip.Size.X + 0.5f);
                bool lastInside = tiles.Count == 0 || tiles.Max(t => t.GlobalPosition.Y + t.Size.Y) <= clipBottom + 0.5f;
                bool fitOrScroll = overflow ? scrollbar != null && scrollbar.IsRecursivelyVisible() : lastInside;
                ctx.Check(tag + ".fits-or-scrolls", aboveFooter && inside && fitOrScroll,
                    "scroll area ends above the footer, tiles inside its width, and the grid fits or shows a scrollbar",
                    "clip bottom " + clipBottom + ", footer top " + footer.GlobalPosition.Y + ", overflow " + overflow + ", tiles inside width " + inside
                    + ", last tile inside " + lastInside + ", scrollbar visible " + (scrollbar != null && scrollbar.IsRecursivelyVisible()));
            }
            else
            {
                ctx.Check(tag + ".fits-or-scrolls", false, "HeroList, ClipRect and RosterCloseFooter exist",
                    "grid " + (grid != null) + ", clip " + (clip != null) + ", footer " + (footer != null));
            }

            string musterText = new TextObject("{=CMS_Muster_ButtonOpen}Muster plan...").ToString();
            bool noMuster = !o.Root.GetAllChildrenOfTypeRecursive<TextWidget>(t => t.Text == musterText).Any();
            ctx.Check(tag + ".no-muster-button", noMuster, "no Muster plan button on the tiles", noMuster ? "ok" : "found");

            foreach (ScenarioStep step in ctx.Screenshot(tag))
            {
                yield return step;
            }

            o.Vm.ExecuteClose();
            bool closed = false;
            foreach (ScenarioStep step in WaitClosed(r => closed = r))
            {
                yield return step;
            }

            ctx.Check(tag + ".closed", closed, "VM close command pops the roster screen", closed ? "popped" : "still " + ScreenManager.TopScreen);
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

        /// <summary>The row button of the hero list whose name text matches.</summary>
        private static ButtonWidget FindHeroRow(Widget root, string nameText)
        {
            Widget list = root == null ? null : root.FindChild("HeroList", true);
            if (list == null)
            {
                return null;
            }

            for (int i = 0; i < list.ChildCount; i++)
            {
                ButtonWidget row = list.GetChild(i) as ButtonWidget;
                if (row != null && row.GetAllChildrenOfTypeRecursive<TextWidget>(t => t.Text == nameText).Any())
                {
                    return row;
                }
            }

            return null;
        }

        /// <summary>Current size of the mod log in bytes, the start offset for <see cref="ReadSuiteLog"/>.</summary>
        private static long SuiteLogLength()
        {
            try
            {
                return string.IsNullOrEmpty(SuiteLog.LogPath) || !File.Exists(SuiteLog.LogPath) ? 0 : new FileInfo(SuiteLog.LogPath).Length;
            }
            catch (IOException)
            {
                return 0;
            }
        }

        /// <summary>
        /// The mod log written after <paramref name="offset"/> (a byte position from <see cref="SuiteLogLength"/>); the suite
        /// keeps the file open for writing, so it is read with shared access.
        /// </summary>
        private static string ReadSuiteLog(long offset)
        {
            try
            {
                if (string.IsNullOrEmpty(SuiteLog.LogPath) || !File.Exists(SuiteLog.LogPath))
                {
                    return string.Empty;
                }

                using (var stream = new FileStream(SuiteLog.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (offset > 0 && offset <= stream.Length)
                    {
                        stream.Seek(offset, SeekOrigin.Begin);
                    }

                    using (var reader = new StreamReader(stream))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
            catch (IOException)
            {
                return string.Empty;
            }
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
