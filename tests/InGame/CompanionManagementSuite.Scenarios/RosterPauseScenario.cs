using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CompanionSuite.UI.Gauntlet;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// The Alt+A roster window must stop campaign time while it is open (hero detail views and the "Your character" view
    /// included), give the previous time mode back after closing (X button, Close button, a second Alt+A) and block map input.
    /// Player report: "Bug wenn man reitet und alt a druckt wird nicht pausiert". Cause: the window was a bare screen over
    /// an active MapState, which keeps ticking the campaign; the fix makes it a game state like the vanilla panels.
    ///
    /// The harness forces the time mode to Stop on every tick outside <c>ScenarioStep.Days</c>. To let time run while
    /// the scenario watches it, the scenario sets the wanted mode and then holds <c>TimeControlModeLock</c> (the setter of
    /// the mode is a no-op while locked, so the harness cannot override it). The lock is lifted for the single synchronous
    /// <c>Open()</c> call (the hotkey path refuses to open while a vanilla overlay holds the lock, which the gate checks
    /// prove separately) and in the finally block. The window itself never touches mode or lock.
    ///
    /// Uses only <c>RosterGauntletScreen.Open()</c> (the call the hotkey makes) and game state types by name, so the same file
    /// compiles against the code before the fix for the fail-before run. Esc cannot be simulated by the rig; that path is
    /// only logged as skipped. Nothing is saved; the hired companion and any window are removed in the finally.
    /// </summary>
    public sealed class RosterPauseScenario : IScenario
    {
        private const int WatchTicks = 40;
        private const double WatchSeconds = 1.5;
        private const double AdvanceSoftSeconds = 10;
        private const double MapReadySeconds = 120;
        private const float MinTownDistance = 25f;

        public string Id => "companion.roster-pause";

        private sealed class Probe
        {
            public double Hours;
            public CampaignVec2 Position;
        }

        private enum CloseHow
        {
            XButton,
            CloseButton,
            HotkeyToggle,
        }

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            Stopwatch mapWait = Stopwatch.StartNew();
            yield return ScenarioStep.Until(() => RosterWindowScenario.IsMapReady() || mapWait.Elapsed.TotalSeconds >= MapReadySeconds,
                MapReadySeconds + 5, "map screen ready, no loading window");
            yield return ScenarioStep.Ticks(1);
            bool mapReady = RosterWindowScenario.IsMapReady();
            ctx.Check("setup.map-ready", mapReady, "map screen on top and ready, no loading window",
                mapReady ? "ok" : "top " + ScreenManager.TopScreen);
            if (!mapReady)
            {
                yield break;
            }

            MobileParty party = MobileParty.MainParty;
            Hero companion = null;
            try
            {
                if (party.CurrentSettlement != null)
                {
                    foreach (ScenarioStep step in TownFixture.LeaveTown())
                    {
                        yield return step;
                    }
                }

                bool outside = party.CurrentSettlement == null && PlayerEncounterIsNone();
                ctx.Check("setup.outside-settlement", outside, "the main party is on the open map (no settlement, no encounter)",
                    outside ? "ok" : "settlement " + party.CurrentSettlement);
                if (!outside)
                {
                    yield break;
                }

                Settlement target = FindTarget(party);
                ctx.Check("setup.target", target != null, "a town at least " + MinTownDistance + " units away to ride to",
                    target == null ? "none found" : target.StringId);
                if (target == null)
                {
                    yield break;
                }

                companion = CompanionFixture.Hire(ctx, "P");
                bool joined = CompanionFixture.CheckJoined(ctx, companion, "P");
                if (!joined)
                {
                    yield break;
                }

                yield return ScenarioStep.Ticks(1);
                party.SetMoveGoToSettlement(target, party.NavigationCapability, false);
                ctx.Log("main party rides to " + target.StringId);

                // 1) The reported case: riding in StoppablePlay, hero detail and player views, closed with the X button.
                foreach (ScenarioStep step in RunPhase(ctx, "x-button", CampaignTimeControlMode.StoppablePlay, CloseHow.XButton, companion))
                {
                    yield return step;
                }

                // 2) Paused before opening: must still be paused (not running) afterwards. Closed with the Close button.
                foreach (ScenarioStep step in RunPhase(ctx, "close-button", CampaignTimeControlMode.Stop, CloseHow.CloseButton, null))
                {
                    yield return step;
                }

                // 3) Fast forward, closed by a second Alt+A (the toggle path of the hotkey).
                foreach (ScenarioStep step in RunPhase(ctx, "hotkey-toggle", CampaignTimeControlMode.StoppableFastForward, CloseHow.HotkeyToggle, null))
                {
                    yield return step;
                }

                // 4) Esc is read from the layer's hotkey input, which the rig cannot press.
                ctx.Log("esc.* skipped: the rig has no keyboard input helper; Esc runs the same Close() as the buttons");
                ctx.Check("esc.skipped", true, "Esc needs real keyboard input", "skipped, not failed");

                // 5) Alt+A must do nothing where the map is not the active campaign state, or where a vanilla overlay holds the time lock.
                foreach (ScenarioStep step in CheckGates(ctx))
                {
                    yield return step;
                }
            }
            finally
            {
                CleanupWindows();
                Campaign campaign = Campaign.Current;
                if (campaign != null)
                {
                    campaign.SetTimeControlModeLock(false);
                    campaign.TimeControlMode = CampaignTimeControlMode.Stop;
                }

                party.SetMoveModeHold();
                if (companion != null && companion.Clan == Clan.PlayerClan)
                {
                    RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, companion);
                }
            }

            bool lockFree = !Campaign.Current.TimeControlModeLock && Campaign.Current.TimeControlMode == CampaignTimeControlMode.Stop;
            ctx.Check("cleanup.time-state", lockFree, "time mode Stop and the time lock released again",
                "mode " + Campaign.Current.TimeControlMode + ", lock " + Campaign.Current.TimeControlModeLock);
            bool mapActive = Game.Current.GameStateManager.ActiveState is MapState && !(ScreenManager.TopScreen is RosterGauntletScreen);
            ctx.Check("cleanup.map-active", mapActive, "MapState active and no roster window left",
                "state " + Game.Current.GameStateManager.ActiveState + ", top " + ScreenManager.TopScreen);
        }

        /// <summary>
        /// One open/close round under the given time mode: baseline (time runs or stands as the mode says), open, time
        /// stands still and the mode is untouched (also with the hero detail and the player view open when a companion
        /// is given), close, mode restored and time runs again (or stays stopped).
        /// </summary>
        private static IEnumerable<ScenarioStep> RunPhase(IScenarioContext ctx, string tag, CampaignTimeControlMode mode, CloseHow how, Hero companion)
        {
            Campaign campaign = Campaign.Current;
            bool running = mode != CampaignTimeControlMode.Stop;
            SetModeAndHold(mode);

            // ---- baseline
            Probe before = Take();
            if (running)
            {
                yield return UntilAdvances(before.Hours, AdvanceSoftSeconds);
            }
            else
            {
                yield return Watch();
            }

            Probe afterBaseline = Take();
            bool baseline = running ? afterBaseline.Hours > before.Hours && !campaign.IsMainPartyWaiting : afterBaseline.Hours == before.Hours;
            ctx.Check(tag + ".baseline", baseline,
                running ? "mode " + mode + " with the party riding: campaign time advances" : "mode Stop: campaign time stands still",
                "hours " + before.Hours + " -> " + afterBaseline.Hours + ", waiting " + campaign.IsMainPartyWaiting
                + ", moved " + before.Position.Distance(afterBaseline.Position));
            if (!baseline)
            {
                yield break;
            }

            // ---- open (the lock is lifted only around the synchronous Open(), then held again before the harness ticks)
            long logStart = CompanionFixture.LogLength();
            RosterWindowScenario.Opened o = new RosterWindowScenario.Opened();
            campaign.SetTimeControlModeLock(false);
            bool relocked = false;
            foreach (ScenarioStep step in RosterWindowScenario.OpenWindow(o))
            {
                if (!relocked)
                {
                    campaign.SetTimeControlModeLock(true);
                    relocked = true;
                }

                yield return step;
            }

            if (!relocked)
            {
                campaign.SetTimeControlModeLock(true);
            }

            ctx.Check(tag + ".opened", o.Vm != null, "Open() puts the roster window on top", o.Vm == null ? "not opened: " + ScreenManager.TopScreen : "ok");
            if (o.Vm == null)
            {
                yield break;
            }

            string stateName = ActiveStateName();
            ctx.Check(tag + ".state", stateName == "RosterState" && !(Game.Current.GameStateManager.ActiveState is MapState),
                "the roster is its own game state, so MapState is not active (no tick, no map input)", "active state " + stateName);

            // ---- paused while open
            foreach (ScenarioStep step in CheckPaused(ctx, tag + ".paused", mode))
            {
                yield return step;
            }

            if (companion != null)
            {
                RosterItemVM tile = o.Vm.Heroes.FirstOrDefault(t => t.Hero == companion);
                if (tile == null)
                {
                    ctx.Check(tag + ".detail.tile", false, "the hired companion has a tile", "missing");
                }
                else
                {
                    tile.ExecuteSelect();
                    yield return ScenarioStep.Ticks(4);
                    ctx.Check(tag + ".detail.shown", o.Vm.IsHeroDetailOpen && o.Vm.HeroDetail.Hero == companion,
                        "the hero detail view is open inside the window", "open " + o.Vm.IsHeroDetailOpen);
                    foreach (ScenarioStep step in CheckPaused(ctx, tag + ".detail.paused", mode))
                    {
                        yield return step;
                    }

                    o.Vm.HeroDetail.ExecuteBack();
                    yield return ScenarioStep.Ticks(3);
                }

                RosterItemVM player = o.Vm.Heroes.FirstOrDefault(t => t.IsPlayer);
                if (player == null)
                {
                    ctx.Check(tag + ".player.tile", false, "the player has a tile", "missing");
                }
                else
                {
                    player.ExecuteSelect();
                    yield return ScenarioStep.Ticks(4);
                    ctx.Check(tag + ".player.shown", o.Vm.IsPlayerDetailOpen, "the 'Your character' view is open inside the window",
                        "open " + o.Vm.IsPlayerDetailOpen);
                    foreach (ScenarioStep step in CheckPaused(ctx, tag + ".player.paused", mode))
                    {
                        yield return step;
                    }

                    o.Vm.ExecuteBackToList();
                    yield return ScenarioStep.Ticks(3);
                }
            }

            // ---- close
            string how2 = how.ToString();
            if (how == CloseHow.HotkeyToggle)
            {
                RosterGauntletScreen.Open();
            }
            else
            {
                string id = how == CloseHow.XButton ? "RosterCloseButton" : "RosterCloseFooter";
                Widget button = RosterWindowScenario.FindVisible(o.Root, id);
                if (button == null)
                {
                    ctx.Check(tag + ".close-click", false, "the " + id + " widget is visible", "missing or hidden");
                    o.Vm.ExecuteClose();
                }
                else
                {
                    UiClickResult click = UiClick.Click(button);
                    ctx.Check(tag + ".close-click", click.PointInsideTarget && click.HitTarget && click.Clicked,
                        "a real click hits " + id + " itself", click.Describe());
                }
            }

            bool closed = false;
            foreach (ScenarioStep step in RosterWindowScenario.WaitClosed(r => closed = r))
            {
                yield return step;
            }

            ctx.Check(tag + ".closed", closed && Game.Current.GameStateManager.ActiveState is MapState,
                "closing (" + how2 + ") removes the window and MapState is active again",
                "closed " + closed + ", state " + ActiveStateName() + ", top " + ScreenManager.TopScreen);

            // ---- mode restored, time as before
            ctx.Check(tag + ".mode-restored", campaign.TimeControlMode == mode,
                "the time mode after closing equals the one before opening (" + mode + ")", "mode " + campaign.TimeControlMode);

            Probe closedAt = Take();
            if (running)
            {
                yield return UntilAdvances(closedAt.Hours, AdvanceSoftSeconds);
                Probe resumed = Take();
                ctx.Check(tag + ".resumes", resumed.Hours > closedAt.Hours, "campaign time runs again after closing",
                    "hours " + closedAt.Hours + " -> " + resumed.Hours);
            }
            else
            {
                yield return Watch();
                Probe still = Take();
                ctx.Check(tag + ".stays-stopped", still.Hours == closedAt.Hours && campaign.TimeControlMode == CampaignTimeControlMode.Stop,
                    "a game that was paused before opening is still paused after closing",
                    "hours " + closedAt.Hours + " -> " + still.Hours + ", mode " + campaign.TimeControlMode);
            }

            // ---- proof log lines
            string log = CompanionFixture.ReadLogSince(logStart) ?? string.Empty;
            string opened = "UI window: roster opened (time paused, was " + mode + ")";
            string closedLine = "UI window: roster closed (time mode " + mode + ", was " + mode + " at open)";
            ctx.Check(tag + ".logged", log.Contains(opened) && log.Contains(closedLine),
                "the log has '" + opened + "' and '" + closedLine + "'",
                log.Length == 0 ? "log empty or unreadable" : (log.Contains(opened) ? string.Empty : "open line missing; ")
                + (log.Contains(closedLine) ? string.Empty : "close line missing"));
        }

        /// <summary>With the window open: over a watch window campaign time and the party position do not change and the mode is untouched.</summary>
        private static IEnumerable<ScenarioStep> CheckPaused(IScenarioContext ctx, string id, CampaignTimeControlMode mode)
        {
            Probe a = Take();
            yield return Watch();
            Probe b = Take();
            CampaignTimeControlMode now = Campaign.Current.TimeControlMode;
            ctx.Check(id, b.Hours == a.Hours && a.Position.Distance(b.Position) == 0f && now == mode,
                "campaign time and party position stand still over " + WatchTicks + " ticks / " + WatchSeconds + " s, the mode stays " + mode,
                "hours " + a.Hours + " -> " + b.Hours + ", moved " + a.Position.Distance(b.Position) + ", mode " + now);
        }

        /// <summary>Alt+A must not open while the map is not the active state (vanilla character screen) or while an overlay holds the time lock.</summary>
        private static IEnumerable<ScenarioStep> CheckGates(IScenarioContext ctx)
        {
            Campaign campaign = Campaign.Current;
            GameStateManager states = Game.Current.GameStateManager;

            // A vanilla overlay (army management, heir popup, cheats, incident) holds the lock while it is up.
            campaign.SetTimeControlModeLock(true);
            RosterGauntletScreen.Open();
            yield return ScenarioStep.Ticks(3);
            bool lockedOpened = ScreenManager.TopScreen is RosterGauntletScreen;
            ctx.Check("gate.time-lock-blocks", !lockedOpened && states.ActiveState is MapState,
                "with the time lock held by an overlay, Open() does nothing", "top " + ScreenManager.TopScreen + ", state " + ActiveStateName());
            if (lockedOpened)
            {
                RosterGauntletScreen.Open();
                yield return ScenarioStep.Ticks(3);
            }

            campaign.SetTimeControlModeLock(false);

            // A vanilla panel state on top of the map: not the campaign map, so the hotkey stays silent.
            states.PushState(states.CreateState<CharacterDeveloperState>());
            yield return ScenarioStep.Ticks(3);
            RosterGauntletScreen.Open();
            yield return ScenarioStep.Ticks(3);
            bool onPanel = states.ActiveState is CharacterDeveloperState && !(ScreenManager.TopScreen is RosterGauntletScreen);
            ctx.Check("gate.other-state-blocks", onPanel, "with the character screen state active, Open() does nothing",
                "state " + ActiveStateName() + ", top " + ScreenManager.TopScreen);
            CleanupWindows();
            yield return ScenarioStep.Ticks(3);
            ctx.Check("gate.map-back", states.ActiveState is MapState, "MapState active again after popping the character screen",
                "state " + ActiveStateName());

            // Missions are their own game state (never MapState), which the same check covers; a battle cannot be started here.
            ctx.Log("gate.mission skipped: a mission cannot be started from the rig; the gate is 'MapState is the active state'");
            ctx.Check("gate.mission-skipped", true, "a mission needs a battle or scene", "skipped, not failed");
        }

        private static void SetModeAndHold(CampaignTimeControlMode mode)
        {
            Campaign campaign = Campaign.Current;
            campaign.SetTimeControlModeLock(false);
            campaign.TimeControlMode = mode;
            campaign.SetTimeControlModeLock(true);
        }

        private static Probe Take()
        {
            return new Probe { Hours = CampaignTime.Now.ToHours, Position = MobileParty.MainParty.Position };
        }

        /// <summary>Waits for at least <see cref="WatchTicks"/> ticks and <see cref="WatchSeconds"/> real seconds.</summary>
        private static ScenarioStep Watch()
        {
            Stopwatch clock = Stopwatch.StartNew();
            int ticks = 0;
            return ScenarioStep.Until(() => ++ticks >= WatchTicks && clock.Elapsed.TotalSeconds >= WatchSeconds,
                WatchSeconds + 30, "watch window");
        }

        /// <summary>Waits until the campaign clock is past <paramref name="hours"/>, or the soft limit; the caller checks the outcome.</summary>
        private static ScenarioStep UntilAdvances(double hours, double softSeconds)
        {
            Stopwatch clock = Stopwatch.StartNew();
            return ScenarioStep.Until(() => CampaignTime.Now.ToHours > hours || clock.Elapsed.TotalSeconds >= softSeconds,
                softSeconds + 30, "campaign time advances");
        }

        private static string ActiveStateName()
        {
            TaleWorlds.Core.GameState state = Game.Current == null ? null : Game.Current.GameStateManager.ActiveState;
            return state == null ? "null" : state.GetType().Name;
        }

        private static bool PlayerEncounterIsNone()
        {
            return TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current == null;
        }

        /// <summary>The nearest town at least <see cref="MinTownDistance"/> units from the party, by gate distance.</summary>
        private static Settlement FindTarget(MobileParty party)
        {
            return Settlement.All
                .Where(s => s.IsTown && party.Position.Distance(s.GatePosition) >= MinTownDistance)
                .OrderBy(s => party.Position.Distance(s.GatePosition))
                .FirstOrDefault();
        }

        /// <summary>Pops whatever this scenario left on the state stack, newest first (bounded).</summary>
        private static void CleanupWindows()
        {
            for (int guard = 0; guard < 4 && Game.Current != null; guard++)
            {
                GameStateManager states = Game.Current.GameStateManager;
                string name = ActiveStateName();
                if (name == "RosterState" || states.ActiveState is CharacterDeveloperState)
                {
                    states.PopState(0);
                }
                else if (ScreenManager.TopScreen is RosterGauntletScreen)
                {
                    // Before the fix the window is a bare screen over the map.
                    ScreenManager.PopScreen();
                }
                else
                {
                    break;
                }
            }
        }
    }
}
