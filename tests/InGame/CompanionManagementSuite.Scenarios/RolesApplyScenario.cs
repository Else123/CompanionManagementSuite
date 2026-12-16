using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CompanionSuite.Core;
using CompanionSuite.Integration;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using CompanionSuite.UI;
using CompanionSuite.UI.Gauntlet;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.ScreenSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace CompanionManagementSuite.Scenarios
{
    /// <summary>
    /// CS-2: with the vanilla limit of two roles per hero, the role advisor's recommendation reaches
    /// the party. C is the best at three roles but may hold only two, so the quartermaster goes to B.
    ///
    /// Then the automatic pass (RunAutomaticPass) with the ledger and the player's XP rule, on a fresh campaign where
    /// the player has no skill and learns everything: auto-kept (roles stay with the player, preview and detail view say
    /// so), auto-noxp (a role goes to a companion once the player cannot learn it, perk tie-break), auto-release (an
    /// automation-owned holder is released while the player learns), auto-manual (a role the player set to nobody by hand
    /// is left alone), auto-legacy (an empty ledger is seeded from the live Auto holders), auto-cap (the cap reason in
    /// the detail view) and the proof-log lines (log.*) of those passes.
    /// </summary>
    public sealed class RolesApplyScenario : IScenario
    {
        private static readonly PartySupportRole[] Roles =
        {
            PartySupportRole.Scout, PartySupportRole.Quartermaster,
            PartySupportRole.Engineer, PartySupportRole.Surgeon,
        };

        private const double MapReadySeconds = 120;

        public string Id => "companion.roles-apply";

        /// <summary>Everything the automatic-pass phases share.</summary>
        private sealed class Env
        {
            public IScenarioContext Ctx;
            public CompanionSuiteBehavior Behavior;
            public Hero A;
            public Hero B;
            public Hero C;

            /// <summary>Who must win a tie in Engineering (150 each): the one with more Engineering perks. Null when the perk setup was impossible (tie checks are skipped).</summary>
            public Hero TieWinner;
        }

        private sealed class DetailRead
        {
            public bool Ok;
            public string Lines = string.Empty;
            public string Reason = string.Empty;
        }

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            if (!CompanionFixture.CommonSetup(ctx))
            {
                yield break;
            }

            int maxRoles = PartyRoleGateway.MaxRolesPerHero();
            ctx.Check("setup.role-limit", maxRoles == 2, "2", maxRoles.ToString());
            if (maxRoles != 2)
            {
                yield break;
            }

            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();

            // Snapshots for the cleanup: holders, ledger text and the role skills of everybody who is touched.
            var previousHolders = new Dictionary<PartySupportRole, Hero>();
            foreach (PartySupportRole role in Roles)
            {
                previousHolders[role] = PartyRoleGateway.GetHolder(role);
            }

            string previousLedger = behavior.PartyRoleLedgerText;
            var previousSkills = new Dictionary<Hero, int[]>();
            foreach (Hero candidate in RoleCandidates())
            {
                previousSkills[candidate] = RoleSkills().Select(skill => candidate.GetSkillValue(skill)).ToArray();
            }

            Hero a = CompanionFixture.Hire(ctx, "A");
            Hero b = CompanionFixture.Hire(ctx, "B");
            Hero c = CompanionFixture.Hire(ctx, "C");
            var hired = new List<Hero> { a, b, c };
            try
            {
                // Non-short-circuit '&' on purpose: every hero gets its own setup.joined check reported.
                if (!(CompanionFixture.CheckJoined(ctx, a, "A")
                    & CompanionFixture.CheckJoined(ctx, b, "B")
                    & CompanionFixture.CheckJoined(ctx, c, "C")))
                {
                    yield break;
                }

                // Every role candidate (the main hero included) starts from zero, so only A, B and C
                // can be recommended and the outcome does not depend on the world's random heroes.
                foreach (Hero candidate in RoleCandidates())
                {
                    foreach (SkillObject skill in RoleSkills())
                    {
                        CompanionFixture.SetSkill(candidate, skill, 0);
                    }
                }

                CompanionFixture.SetSkill(a, DefaultSkills.Scouting, 200);
                CompanionFixture.SetSkill(b, DefaultSkills.Steward, 120);
                CompanionFixture.SetSkill(c, DefaultSkills.Engineering, 150);
                CompanionFixture.SetSkill(c, DefaultSkills.Medicine, 140);
                CompanionFixture.SetSkill(c, DefaultSkills.Steward, 130);

                yield return ScenarioStep.Ticks(1);

                var expected = new Dictionary<PartySupportRole, Hero>
                {
                    { PartySupportRole.Scout, a },
                    { PartySupportRole.Quartermaster, b },
                    { PartySupportRole.Engineer, c },
                    { PartySupportRole.Surgeon, c },
                };
                var tags = new Dictionary<string, string>
                {
                    { a.StringId, "A" }, { b.StringId, "B" }, { c.StringId, "C" },
                };

                // The explicit command keeps its behaviour: no XP rule, the player is a plain candidate, nothing in the ledger.
                IReadOnlyList<RoleAssignment> recommended = SuiteServices.RoleService.Recommend();
                string expectedText = Describe(Roles.Select(role => role + " " + tags[expected[role].StringId]));
                string actualText = Describe(recommended.Select(r => r.Role + " " + TagOf(tags, r.HeroId)));
                ctx.Check("recommend", actualText == expectedText, expectedText, actualText);

                int expectedChanges = Roles.Count(role => PartyRoleGateway.GetHolder(role) != expected[role]);

                int changed = SuiteServices.RoleService.ApplyRecommendation();
                ctx.Check("apply.changed", changed == expectedChanges,
                    "roles whose holder differed before (" + expectedChanges + ")", changed.ToString());

                foreach (PartySupportRole role in Roles)
                {
                    Hero holder = PartyRoleGateway.GetHolder(role);
                    ctx.Check("holder." + role, holder == expected[role],
                        tags[expected[role].StringId], holder == null ? "nobody" : TagOf(tags, holder.StringId));
                }

                int second = SuiteServices.RoleService.ApplyRecommendation();
                ctx.Check("apply.idempotent", second == 0, "0", second.ToString());

                // ---- The automatic pass.
                var env = new Env { Ctx = ctx, Behavior = behavior, A = a, B = b, C = c };
                if (!PrepareAutomation(env))
                {
                    yield break;
                }

                // Every phase runs on its own: an exception or a failed setup in one never stops the later ones.
                foreach (ScenarioStep step in Guarded(ctx, "auto-kept", PhaseKept(env)))
                {
                    yield return step;
                }

                Guarded(ctx, "auto-noxp", () => PhaseNoXp(env));
                Guarded(ctx, "auto-release", () => PhaseRelease(env));
                Guarded(ctx, "auto-manual", () => PhaseManual(env));
                Guarded(ctx, "auto-legacy", () => PhaseLegacy(env));

                foreach (ScenarioStep step in Guarded(ctx, "auto-cap", PhaseCap(env)))
                {
                    yield return step;
                }
            }
            finally
            {
                // A window left open by a failed path would keep a screen on top; a failing pop must not skip the cleanup.
                string closeError = CompanionFixture.CloseRosterWindows();
                if (closeError != null)
                {
                    ctx.Log("CloseRosterWindows failed: " + closeError);
                }

                Cleanup(ctx, behavior, hired, previousHolders, previousLedger, previousSkills);
            }
        }

        // ------------------------------------------------------------------ setup

        /// <summary>A, B and C are Auto for party roles, hold no War Sails role, and the Engineering tie is made decidable by more perks.</summary>
        private static bool PrepareAutomation(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            foreach (Hero hero in new[] { env.A, env.B, env.C })
            {
                CompanionProfile profile = env.Behavior.GetProfile(hero);
                profile.PartyRoleAutomation = AutomationLevel.Auto;
                env.Behavior.SetProfile(hero, profile);
            }

            bool auto = new[] { env.A, env.B, env.C }.All(h => env.Behavior.GetProfile(h).PartyRoleAutomation == AutomationLevel.Auto);
            ctx.Check("auto.setup-facet", auto, "A, B and C are Auto for party roles", auto ? "ok" : "a profile is not Auto");

            int unmanaged = new[] { env.A, env.B, env.C }.Sum(PartyRoleGateway.UnmanagedRolesHeldBy);
            ctx.Check("auto.setup-no-unmanaged-roles", unmanaged == 0, "A, B and C hold no first mate / navigator role", unmanaged.ToString());

            // A and C tie in Engineering; the one with the larger id would lose the id tie-break, so he gets the perk.
            Hero other;
            if (string.CompareOrdinal(env.A.StringId, env.C.StringId) > 0)
            {
                env.TieWinner = env.A;
                other = env.C;
            }
            else
            {
                env.TieWinner = env.C;
                other = env.A;
            }

            // Fresh companions already own several Engineering perks, so the winner gets perks it does not own until
            // its count (counted like the mod: perk.Skill == Engineering and GetPerkValue) exceeds the other's.
            // A failure here only skips the tie checks (TieWinner stays null); it never aborts the other phases.
            int winnerPerks = 0;
            int otherPerks = 0;
            bool perkSetup = false;
            string perkInfo;
            try
            {
                otherPerks = PartyRoleGateway.PerkCounts(other)[PartySupportRole.Engineer];
                winnerPerks = PartyRoleGateway.PerkCounts(env.TieWinner)[PartySupportRole.Engineer];
                foreach (PerkObject perk in PerkObject.All.Where(p => p.Skill == DefaultSkills.Engineering))
                {
                    if (winnerPerks > otherPerks)
                    {
                        break;
                    }

                    if (!env.TieWinner.GetPerkValue(perk))
                    {
                        env.TieWinner.HeroDeveloper.AddPerk(perk);
                        winnerPerks = PartyRoleGateway.PerkCounts(env.TieWinner)[PartySupportRole.Engineer];
                    }
                }

                otherPerks = PartyRoleGateway.PerkCounts(other)[PartySupportRole.Engineer];
                perkSetup = winnerPerks > otherPerks;
                perkInfo = "winner perks " + winnerPerks + ", other perks " + otherPerks;
            }
            catch (Exception ex)
            {
                perkInfo = "exception " + ex.GetType().Name + ": " + ex.Message;
            }

            if (perkSetup)
            {
                ctx.Check("auto.setup-perk-tie", true, "the tie winner owns more Engineering perks than the other", perkInfo);
            }
            else
            {
                env.TieWinner = null;
                ctx.Log("SKIP tie-break checks (auto.setup-perk-tie): " + perkInfo);
                ctx.Check("auto.setup-perk-tie", false, "the tie winner owns more Engineering perks than the other (tie checks are skipped otherwise)", perkInfo);
            }

            return auto && unmanaged == 0;
        }

        /// <summary>
        /// Resets the state a phase starts from: no role holder, the ledger text, every role skill zero and then
        /// the standard layout (A Scouting 200 + Engineering 150, B Steward 120, C Engineering 150 / Medicine 140 /
        /// Steward 130; in the cap layout A has no Engineering). The player's skills are the four given values.
        /// </summary>
        private static void Prepare(Env env, string ledgerText, int playerScouting, int playerSteward, int playerEngineering,
            int playerMedicine, bool capLayout)
        {
            foreach (PartySupportRole role in Roles)
            {
                PartyRoleGateway.Release(role);
            }

            env.Behavior.PartyRoleLedgerText = ledgerText;
            foreach (Hero candidate in RoleCandidates().Concat(new[] { Hero.MainHero }).Distinct())
            {
                foreach (SkillObject skill in RoleSkills())
                {
                    CompanionFixture.SetSkill(candidate, skill, 0);
                }
            }

            CompanionFixture.SetSkill(env.A, DefaultSkills.Scouting, 200);
            if (!capLayout)
            {
                CompanionFixture.SetSkill(env.A, DefaultSkills.Engineering, 150);
            }

            CompanionFixture.SetSkill(env.B, DefaultSkills.Steward, 120);
            CompanionFixture.SetSkill(env.C, DefaultSkills.Engineering, 150);
            CompanionFixture.SetSkill(env.C, DefaultSkills.Medicine, 140);
            CompanionFixture.SetSkill(env.C, DefaultSkills.Steward, 130);

            CompanionFixture.SetSkill(Hero.MainHero, DefaultSkills.Scouting, playerScouting);
            CompanionFixture.SetSkill(Hero.MainHero, DefaultSkills.Steward, playerSteward);
            CompanionFixture.SetSkill(Hero.MainHero, DefaultSkills.Engineering, playerEngineering);
            CompanionFixture.SetSkill(Hero.MainHero, DefaultSkills.Medicine, playerMedicine);
        }

        /// <summary>
        /// The player's XP standing per role, read through the gateway (the same CalculateLearningRate call the
        /// automation uses) and logged with the rate; checked against what the phase needs.
        /// </summary>
        private static bool CheckPlayerXp(Env env, string id, bool scout, bool quartermaster, bool engineer, bool surgeon)
        {
            bool[] wanted = { scout, quartermaster, engineer, surgeon };
            bool all = true;
            var parts = new List<string>();
            for (int i = 0; i < Roles.Length; i++)
            {
                PlayerRoleInfo info = PartyRoleGateway.PlayerInfo(Roles[i], out double rate);
                parts.Add(Roles[i] + " skill " + info.Skill + " rate " + rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    + " canGainXp " + info.CanGainXp);
                all &= info.CanGainXp == wanted[i];
            }

            string text = string.Join("; ", parts.ToArray());
            env.Ctx.Log(id + ": " + text);
            env.Ctx.Check(id, all, "the player can gain XP per role: " + string.Join(", ", wanted.Select(w => w.ToString()).ToArray()), text);
            return all;
        }

        // ------------------------------------------------------------------ phases

        /// <summary>a) kept: the player learns all four, so no companion gets a role; preview and detail view say "kept for you".</summary>
        private static IEnumerable<ScenarioStep> PhaseKept(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            Prepare(env, string.Empty, 0, 0, 0, 0, false);
            if (!CheckPlayerXp(env, "auto-kept.player-learns", true, true, true, true))
            {
                yield break;
            }

            PartyRolePreview preview = SuiteServices.RoleService.PreviewPlan();
            string wantedActions = Describe(Roles.Select(role => role + " " + RolePlanAction.KeptForPlayer));
            string actions = preview == null
                ? "no preview"
                : Describe(Roles.Select(role => role + " " + preview.Plan.For(role).Action));
            ctx.Check("auto-kept.preview", actions == wantedActions, wantedActions, actions);

            int pass = SuiteServices.RoleService.RunAutomaticPass();
            ctx.Check("auto-kept.changed", pass == 0, "0 roles changed", pass.ToString());
            string holders = HolderText(env);
            bool none = Roles.All(role => IsNobodyOrPlayer(PartyRoleGateway.GetHolder(role)));
            ctx.Check("auto-kept.no-companion-role", none, "no companion holds Scout, Quartermaster, Engineer or Surgeon", holders);

            var read = new DetailRead();
            foreach (ScenarioStep step in ReadDetail(ctx, env.C, "auto-kept.detail", "roles-detail-kept", read))
            {
                yield return step;
            }

            if (!read.Ok)
            {
                yield break;
            }

            string[] lines = read.Lines.Split('\n');
            bool allKept = Roles.All(role => lines.Any(l => l.Contains(role.ToString()) && l.Contains("kept for you")));
            ctx.Check("auto-kept.detail-lines", lines.Length == 4 && allKept,
                "four lines, each naming its role with 'kept for you'", "'" + read.Lines.Replace("\n", " | ") + "'");
        }

        /// <summary>b) + g) no XP: the player maxes Engineering; only that role goes to the best companion (perk tie-break).</summary>
        private static void PhaseNoXp(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            Prepare(env, string.Empty, 0, 0, PlayerRoleXp.XpSkillCap, 0, false);
            if (!CheckPlayerXp(env, "auto-noxp.player-learns", true, true, false, true))
            {
                return;
            }

            long offset = CompanionFixture.LogLength();
            int pass = SuiteServices.RoleService.RunAutomaticPass();
            string log = CompanionFixture.ReadLogSince(offset);
            ctx.Check("auto-noxp.changed", pass == 1, "1 role changed (Engineer)", pass.ToString());

            Hero engineer = PartyRoleGateway.GetHolder(PartySupportRole.Engineer);
            if (env.TieWinner == null)
            {
                ctx.Log("SKIP auto-noxp tie checks (engineer holder, ledger, decision line): perk tie-break setup failed");
                ctx.Check("auto-noxp.engineer-any", engineer == env.A || engineer == env.C,
                    "A or C holds Engineer (tie-break not checked)", NameOf(engineer));
                SecondNoXpPass(env);
                return;
            }

            ctx.Check("auto-noxp.engineer", engineer == env.TieWinner,
                "the tie winner " + NameOf(env.TieWinner) + " (Engineering 150 each, he owns more Engineering perks)", NameOf(engineer));
            bool restNobody = new[] { PartySupportRole.Scout, PartySupportRole.Quartermaster, PartySupportRole.Surgeon }
                .All(role => PartyRoleGateway.GetHolder(role) == null);
            ctx.Check("auto-noxp.rest-kept", restNobody, "Scout, Quartermaster and Surgeon stay free for the player", HolderText(env));

            PartyRoleLedger ledger = PartyRoleLedger.Parse(env.Behavior.PartyRoleLedgerText);
            ctx.Check("auto-noxp.ledger", ledger.IsAutomationOwned(PartySupportRole.Engineer, env.TieWinner.StringId),
                "the ledger records " + NameOf(env.TieWinner) + " for Engineer", "'" + env.Behavior.PartyRoleLedgerText + "'");

            // g) one decision line for the one changed role (the other three decisions did not change since the kept phase).
            string[] engineerLines = DecisionLines(log, PartySupportRole.Engineer);
            bool assignLine = engineerLines.Length == 1 && engineerLines[0].Contains("assign " + NameOf(env.TieWinner));
            ctx.Check("log.noxp-engineer-line", assignLine, "one 'party-role Engineer:' line with 'assign " + NameOf(env.TieWinner) + "'",
                log == null ? "no mod log file" : engineerLines.Length + " line(s): " + string.Join(" || ", engineerLines));
            ctx.Check("log.noxp-no-other-line", log != null && CountDecisionLines(log) == 1,
                "no decision line for the three unchanged roles", log == null ? "no mod log file" : CountDecisionLines(log) + " decision line(s)");

            SecondNoXpPass(env);
        }

        private static void SecondNoXpPass(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            long secondOffset = CompanionFixture.LogLength();
            int again = SuiteServices.RoleService.RunAutomaticPass();
            string secondLog = CompanionFixture.ReadLogSince(secondOffset);
            ctx.Check("auto-noxp.idempotent", again == 0, "0 roles changed on the second pass", again.ToString());
            ctx.Check("log.noxp-no-repeat", secondLog != null && CountDecisionLines(secondLog) == 0,
                "no 'party-role <Role>:' line on an unchanged second pass", secondLog == null ? "no mod log file" : CountDecisionLines(secondLog) + " line(s)");
        }

        /// <summary>c) release: the automation owns a companion's Engineer role while the player can learn Engineering.</summary>
        private static void PhaseRelease(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            var ledger = new PartyRoleLedger();
            ledger.RecordAssigned(PartySupportRole.Engineer, env.C.StringId);
            Prepare(env, ledger.Serialize(), 0, 0, 0, 0, false);
            bool assigned = PartyRoleGateway.Assign(PartySupportRole.Engineer, env.C);
            ctx.Check("auto-release.setup", assigned && PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == env.C,
                "C holds Engineer, the ledger says the automation put him there", "assigned " + assigned);
            if (!CheckPlayerXp(env, "auto-release.player-learns", true, true, true, true))
            {
                return;
            }

            long offset = CompanionFixture.LogLength();
            int pass = SuiteServices.RoleService.RunAutomaticPass();
            string log = CompanionFixture.ReadLogSince(offset);
            ctx.Check("auto-release.changed", pass == 1, "1 role changed (released)", pass.ToString());
            ctx.Check("auto-release.holder", PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == null,
                "Engineer has no holder", NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Engineer)));
            PartyRoleLedger after = PartyRoleLedger.Parse(env.Behavior.PartyRoleLedgerText);
            ctx.Check("auto-release.ledger", after.RecordedHolder(PartySupportRole.Engineer) == null && !after.IsManual(PartySupportRole.Engineer),
                "the ledger has no record for Engineer (free, not manual)", "'" + env.Behavior.PartyRoleLedgerText + "'");

            string[] lines = DecisionLines(log, PartySupportRole.Engineer);
            ctx.Check("log.release-line", lines.Length == 1 && lines[0].Contains("kept for you; released"),
                "one 'party-role Engineer:' line containing 'kept for you; released'",
                log == null ? "no mod log file" : lines.Length + " line(s): " + string.Join(" || ", lines));
        }

        /// <summary>d) manual No Assignee: the player sets the role to nobody; the pass leaves it empty although a companion would qualify.</summary>
        private static void PhaseManual(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            Prepare(env, string.Empty, 0, 0, PlayerRoleXp.XpSkillCap, 0, false);
            if (!CheckPlayerXp(env, "auto-manual.player-learns", true, true, false, true))
            {
                return;
            }

            int first = SuiteServices.RoleService.RunAutomaticPass();
            Hero firstHolder = PartyRoleGateway.GetHolder(PartySupportRole.Engineer);
            ctx.Check("auto-manual.setup-assigned", first == 1 && (env.TieWinner == null ? firstHolder != null : firstHolder == env.TieWinner),
                "the automation put " + (env.TieWinner == null ? "a companion (tie-break not checked)" : NameOf(env.TieWinner)) + " into Engineer (setup)", first + " changed, holder " + NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Engineer)));

            // What the vanilla party-role dialog does for "No Assignee".
            MobileParty.MainParty.SetHeroPartyRole(null, PartyRoleGateway.ToVanilla(PartySupportRole.Engineer));
            ctx.Check("auto-manual.set-nobody", PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == null,
                "Engineer holder is nobody after SetHeroPartyRole(null, Engineer)", NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Engineer)));

            PartyRolePreview preview = SuiteServices.RoleService.PreviewPlan();
            RolePlanEntry entry = preview == null ? null : preview.Plan.For(PartySupportRole.Engineer);
            ctx.Check("auto-manual.preview", entry != null && entry.Action == RolePlanAction.LeftAlone && entry.Ranked.Count > 0 && !entry.PlayerCanGainXp,
                "Engineer is LeftAlone although a companion qualifies and the player cannot learn it",
                entry == null ? "no preview" : entry.Action + ", ranked " + entry.Ranked.Count + ", player can gain XP " + entry.PlayerCanGainXp);

            long offset = CompanionFixture.LogLength();
            int pass = SuiteServices.RoleService.RunAutomaticPass();
            string log = CompanionFixture.ReadLogSince(offset);
            ctx.Check("auto-manual.changed", pass == 0, "0 roles changed", pass.ToString());
            ctx.Check("auto-manual.stays-empty", PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == null,
                "Engineer stays without a holder", NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Engineer)));
            PartyRoleLedger ledger = PartyRoleLedger.Parse(env.Behavior.PartyRoleLedgerText);
            ctx.Check("auto-manual.ledger", ledger.IsManual(PartySupportRole.Engineer), "the ledger marks Engineer as manual",
                "'" + env.Behavior.PartyRoleLedgerText + "'");
            ctx.Check("log.manual-line", log != null && DecisionLines(log, PartySupportRole.Engineer).Any(l => l.Contains("changed by you")),
                "a 'party-role Engineer: changed by you' line", log == null ? "no mod log file" : string.Join(" || ", DecisionLines(log, PartySupportRole.Engineer)));

            long secondOffset = CompanionFixture.LogLength();
            int again = SuiteServices.RoleService.RunAutomaticPass();
            string secondLog = CompanionFixture.ReadLogSince(secondOffset);
            ctx.Check("auto-manual.stays-empty-again", again == 0 && PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == null,
                "a later pass still leaves Engineer alone", again + " changed, holder " + NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Engineer)));
            ctx.Check("log.manual-no-repeat", secondLog != null && CountDecisionLines(secondLog) == 0,
                "no 'party-role <Role>:' line on the unchanged later pass", secondLog == null ? "no mod log file" : CountDecisionLines(secondLog) + " line(s)");
        }

        /// <summary>e) legacy seed: no ledger text, an Auto companion holds Scout; one pass seeds the ledger and releases it (the player learns Scouting).</summary>
        private static void PhaseLegacy(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            // Scouting 5 (not 0): the decision line then differs from the kept line logged in the first phase.
            Prepare(env, string.Empty, 5, 0, 0, 0, false);
            bool assigned = PartyRoleGateway.Assign(PartySupportRole.Scout, env.A);
            ctx.Check("auto-legacy.setup", assigned && string.IsNullOrEmpty(env.Behavior.PartyRoleLedgerText),
                "A holds Scout and the ledger text is empty", "assigned " + assigned + ", ledger '" + env.Behavior.PartyRoleLedgerText + "'");
            if (!CheckPlayerXp(env, "auto-legacy.player-learns", true, true, true, true))
            {
                return;
            }

            long offset = CompanionFixture.LogLength();
            int pass = SuiteServices.RoleService.RunAutomaticPass();
            string log = CompanionFixture.ReadLogSince(offset);
            ctx.Check("auto-legacy.changed", pass == 1, "1 role changed (Scout released)", pass.ToString());
            ctx.Check("auto-legacy.holder", PartyRoleGateway.GetHolder(PartySupportRole.Scout) == null,
                "Scout has no holder", NameOf(PartyRoleGateway.GetHolder(PartySupportRole.Scout)));
            PartyRoleLedger ledger = PartyRoleLedger.Parse(env.Behavior.PartyRoleLedgerText);
            ctx.Check("auto-legacy.ledger", !string.IsNullOrEmpty(env.Behavior.PartyRoleLedgerText)
                && ledger.RecordedHolder(PartySupportRole.Scout) == null && !ledger.IsManual(PartySupportRole.Scout),
                "the pass wrote a ledger (v1:) with Scout free", "'" + env.Behavior.PartyRoleLedgerText + "'");
            string[] lines = DecisionLines(log, PartySupportRole.Scout);
            ctx.Check("log.legacy-line", lines.Length == 1 && lines[0].Contains("kept for you; released"),
                "one 'party-role Scout:' line containing 'kept for you; released'",
                log == null ? "no mod log file" : lines.Length + " line(s): " + string.Join(" || ", lines));
        }

        /// <summary>
        /// f) cap reason: the player cannot learn Engineering, Medicine and Steward; C is the best at all three but may
        /// hold two (Engineer and Surgeon), so the Quartermaster goes to B and C's detail view names the cap.
        /// </summary>
        private static IEnumerable<ScenarioStep> PhaseCap(Env env)
        {
            IScenarioContext ctx = env.Ctx;
            Prepare(env, string.Empty, 0, PlayerRoleXp.XpSkillCap, PlayerRoleXp.XpSkillCap, PlayerRoleXp.XpSkillCap, true);
            if (!CheckPlayerXp(env, "auto-cap.player-learns", true, false, false, false))
            {
                yield break;
            }

            int pass = SuiteServices.RoleService.RunAutomaticPass();
            bool holders = PartyRoleGateway.GetHolder(PartySupportRole.Engineer) == env.C
                && PartyRoleGateway.GetHolder(PartySupportRole.Surgeon) == env.C
                && PartyRoleGateway.GetHolder(PartySupportRole.Quartermaster) == env.B
                && PartyRoleGateway.GetHolder(PartySupportRole.Scout) == null;
            ctx.Check("auto-cap.holders", pass == 3 && holders, "C: Engineer + Surgeon, B: Quartermaster, Scout free (3 changed)",
                pass + " changed, " + HolderText(env));
            if (!holders)
            {
                yield break;
            }

            PartyRolePreview preview = SuiteServices.RoleService.PreviewPlan();
            var held = Roles.Where(role => PartyRoleGateway.GetHolder(role) == env.C).ToList();
            PartyJobInfo info = PartyJobStatus.Evaluate(preview == null ? null : preview.Plan, env.C.StringId, true, AutomationLevel.Auto, held);
            ctx.Check("auto-cap.status", info.State == PartyJobState.AtRoleCap && info.Role == PartySupportRole.Quartermaster
                && info.OtherHeroId == env.B.StringId && info.HeldRoles.Count == 2,
                "C: AtRoleCap for Quartermaster, B got it, C holds 2 roles",
                info.State + ", role " + info.Role + ", other " + (info.OtherHeroId == env.B.StringId ? "B" : info.OtherHeroId) + ", held " + info.HeldRoles.Count);

            var read = new DetailRead();
            foreach (ScenarioStep step in ReadDetail(ctx, env.C, "auto-cap.detail", null, read))
            {
                yield return step;
            }

            if (read.Ok)
            {
                ctx.Check("auto-cap.reason", read.Reason.Contains("already holds 2 roles") && read.Reason.Contains("Quartermaster"),
                    "C's reason line names the Quartermaster and 'already holds 2 roles'", "'" + read.Reason + "'");
            }
        }

        // ------------------------------------------------------------------ detail view

        /// <summary>Opens the roster window, opens the hero's detail view, reads the party texts, optionally takes the screenshot, closes.</summary>
        private static IEnumerable<ScenarioStep> ReadDetail(IScenarioContext ctx, Hero hero, string tag, string screenshot, DetailRead result)
        {
            Stopwatch mapWait = Stopwatch.StartNew();
            yield return ScenarioStep.Until(() => RosterWindowScenario.IsMapReady() || mapWait.Elapsed.TotalSeconds >= MapReadySeconds,
                (int)MapReadySeconds + 5, "map screen ready, no loading window");
            if (!RosterWindowScenario.IsMapReady())
            {
                ctx.Check(tag + ".map-ready", false, "map screen on top and ready", "top " + ScreenManager.TopScreen);
                yield break;
            }

            var o = new RosterWindowScenario.Opened();
            foreach (ScenarioStep step in RosterWindowScenario.OpenWindow(o))
            {
                yield return step;
            }

            if (o.Vm == null)
            {
                ctx.Check(tag + ".opened", false, "the roster window opens", "not opened: " + ScreenManager.TopScreen);
                yield break;
            }

            yield return ScenarioStep.Ticks(8);
            RosterItemVM tile = o.Vm.Heroes.FirstOrDefault(t => t.Hero == hero);
            if (tile != null)
            {
                tile.ExecuteSelect();
                yield return ScenarioStep.Ticks(8);
            }

            result.Ok = tile != null && o.Vm.IsHeroDetailOpen && o.Vm.HeroDetail.Hero == hero;
            ctx.Check(tag + ".shown", result.Ok, "the hero has a tile and his detail view opens",
                tile == null ? "no tile" : "detail open " + o.Vm.IsHeroDetailOpen);
            if (result.Ok)
            {
                result.Lines = o.Vm.HeroDetail.PartyRoleLinesText ?? string.Empty;
                result.Reason = o.Vm.HeroDetail.PartyReasonText ?? string.Empty;
                if (screenshot != null)
                {
                    foreach (ScenarioStep step in ctx.Screenshot(screenshot))
                    {
                        yield return step;
                    }
                }

                o.Vm.HeroDetail.ExecuteBack();
                yield return ScenarioStep.Ticks(4);
            }

            o.Vm.ExecuteClose();
            bool closed = false;
            foreach (ScenarioStep step in RosterWindowScenario.WaitClosed(r => closed = r))
            {
                yield return step;
            }

            ctx.Check(tag + ".closed", closed, "Close pops the roster screen", closed ? "popped" : "still " + ScreenManager.TopScreen);
        }

        // ------------------------------------------------------------------ cleanup

        /// <summary>Roles, ledger text, skills and the hired heroes back to what the scenario found.</summary>
        private static void Cleanup(IScenarioContext ctx, CompanionSuiteBehavior behavior, List<Hero> hired,
            Dictionary<PartySupportRole, Hero> previousHolders, string previousLedger, Dictionary<Hero, int[]> previousSkills)
        {
            foreach (PartySupportRole role in Roles)
            {
                PartyRoleGateway.Release(role);
            }

            foreach (KeyValuePair<PartySupportRole, Hero> previous in previousHolders)
            {
                if (previous.Value != null && !previous.Value.IsDead && previous.Value.PartyBelongedTo == MobileParty.MainParty)
                {
                    PartyRoleGateway.Assign(previous.Key, previous.Value);
                }
            }

            behavior.PartyRoleLedgerText = previousLedger;

            SkillObject[] skills = RoleSkills().ToArray();
            foreach (KeyValuePair<Hero, int[]> snapshot in previousSkills)
            {
                for (int i = 0; i < skills.Length; i++)
                {
                    CompanionFixture.SetSkill(snapshot.Key, skills[i], snapshot.Value[i]);
                }
            }

            foreach (Hero h in hired)
            {
                if (h.Clan == Clan.PlayerClan)
                {
                    RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, h);
                }
            }

            bool rolesBack = Roles.All(role => PartyRoleGateway.GetHolder(role) == previousHolders[role]
                || (previousHolders[role] != null && (previousHolders[role].IsDead || previousHolders[role].PartyBelongedTo != MobileParty.MainParty)));
            ctx.Check("cleanup.roles-restored", rolesBack, "every role holder as before the scenario", HolderTextOf());
            ctx.Check("cleanup.ledger-restored", behavior.PartyRoleLedgerText == previousLedger,
                "the ledger text as before the scenario", "'" + behavior.PartyRoleLedgerText + "'");
            bool skillsBack = previousSkills.All(s => s.Key.IsDead || skills.Select((skill, i) => s.Key.GetSkillValue(skill) == s.Value[i]).All(ok => ok));
            ctx.Check("cleanup.skills-restored", skillsBack, "role skills of the pre-existing heroes and the player as before",
                skillsBack ? "ok" : "a skill differs");
            int stillThere = hired.Count(h => h.Clan == Clan.PlayerClan || behavior.ManagedHeroes().Contains(h));
            ctx.Check("cleanup.companions-removed", stillThere == 0, "A, B and C no longer in the clan or managed", stillThere + " still in the clan or managed");
            bool noWindow = !(ScreenManager.TopScreen is RosterGauntletScreen);
            ctx.Check("cleanup.no-window", noWindow, "no roster window left on top", noWindow ? "ok" : "still " + ScreenManager.TopScreen);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Runs one phase; an exception becomes a failed check and the next phase still runs.</summary>
        private static void Guarded(IScenarioContext ctx, string phase, Action body)
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                ctx.Check(phase + ".exception", false, "the phase runs without an exception", ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>Iterator variant: MoveNext sits in the try, the yield outside it (C# forbids yield in try/catch).</summary>
        private static IEnumerable<ScenarioStep> Guarded(IScenarioContext ctx, string phase, IEnumerable<ScenarioStep> steps)
        {
            using (IEnumerator<ScenarioStep> e = steps.GetEnumerator())
            {
                while (true)
                {
                    bool moved;
                    try
                    {
                        moved = e.MoveNext();
                    }
                    catch (Exception ex)
                    {
                        ctx.Check(phase + ".exception", false, "the phase runs without an exception", ex.GetType().Name + ": " + ex.Message);
                        yield break;
                    }

                    if (!moved)
                    {
                        yield break;
                    }

                    yield return e.Current;
                }
            }
        }

        private static string NameOf(Hero hero)
        {
            return hero == null ? "nobody" : hero.Name.ToString();
        }

        private static bool IsNobodyOrPlayer(Hero hero)
        {
            return hero == null || hero == Hero.MainHero;
        }

        private static string HolderText(Env env)
        {
            return HolderTextOf();
        }

        private static string HolderTextOf()
        {
            return string.Join(", ", Roles.Select(role => role + " " + NameOf(PartyRoleGateway.GetHolder(role))).ToArray());
        }

        /// <summary>Lines of the log text that are the decision line of the role ("party-role Engineer: ...").</summary>
        private static string[] DecisionLines(string log, PartySupportRole role)
        {
            return log == null
                ? new string[0]
                : log.Split('\n').Where(l => l.Contains("party-role " + role + ": ")).ToArray();
        }

        private static int CountDecisionLines(string log)
        {
            return Roles.Sum(role => DecisionLines(log, role).Length);
        }

        /// <summary>The heroes the role advisor considers: managed heroes in the party plus the main hero.</summary>
        private static IEnumerable<Hero> RoleCandidates()
        {
            CompanionSuiteBehavior behavior = Campaign.Current.GetCampaignBehavior<CompanionSuiteBehavior>();
            var candidates = behavior.ManagedHeroes().Where(HeroEligibility.IsInMainParty).ToList();
            if (HeroEligibility.IsInMainParty(Hero.MainHero) && !candidates.Contains(Hero.MainHero))
            {
                candidates.Add(Hero.MainHero);
            }

            return candidates;
        }

        private static IEnumerable<SkillObject> RoleSkills()
        {
            yield return DefaultSkills.Scouting;
            yield return DefaultSkills.Steward;
            yield return DefaultSkills.Engineering;
            yield return DefaultSkills.Medicine;
        }

        private static string TagOf(Dictionary<string, string> tags, string heroId)
        {
            return tags.TryGetValue(heroId, out string tag) ? tag : "other";
        }

        private static string Describe(IEnumerable<string> assignments)
        {
            return string.Join(", ", assignments.OrderBy(text => text));
        }
    }
}
