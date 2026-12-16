using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Applies party support role assignments. Reversible in full - a role can always be reassigned -
    /// so this facet is allowed to run automatically.
    /// </summary>
    public sealed class PartyRoleService
    {
        private readonly CompanionSuiteBehavior _behavior;
        private readonly PartyRoleAdvisor _advisor = new PartyRoleAdvisor();

        // Last decision line written per role this session (see LogDecision).
        private readonly SkipDedupe _decisions = new SkipDedupe();

        public PartyRoleService(CompanionSuiteBehavior behavior)
        {
            _behavior = behavior;
        }

        /// <summary>
        /// The explicit player command: the ideal role holders across all managed heroes. The player hero is
        /// included: unlike equipment and development, holding a party role costs the player nothing and vanilla
        /// itself defaults several roles to the main hero. No XP rule, nothing is recorded in the ledger.
        /// </summary>
        public IReadOnlyList<RoleAssignment> Recommend()
        {
            var candidates = new List<RoleCandidate>();
            var seen = new HashSet<string>();
            var unmanagedRoles = new Dictionary<string, int>();

            foreach (Hero hero in Heroes())
            {
                string id = hero.StringId;
                if (!seen.Add(id))
                {
                    continue;
                }

                candidates.Add(new RoleCandidate(id, new HeroStatsAdapter(hero)));
                unmanagedRoles[id] = PartyRoleGateway.UnmanagedRolesHeldBy(hero);
            }

            return _advisor.Assign(candidates, PartyRoleGateway.MaxRolesPerHero(), unmanagedRoles, null);
        }

        /// <summary>A hero the automatic pass may give roles to and take roles from.</summary>
        private bool IsAutoRoleHolder(Hero hero)
        {
            return hero != null
                && hero != Hero.MainHero
                && _behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto;
        }

        /// <summary>The inputs of one plan: Auto companions in the main party, their perks and role load, the player's standing.</summary>
        private sealed class PlanInput
        {
            public readonly Dictionary<string, Hero> ById = new Dictionary<string, Hero>();
            public readonly List<RoleCandidate> Candidates = new List<RoleCandidate>();
            public readonly Dictionary<string, int> Unmanaged = new Dictionary<string, int>();
            public readonly Dictionary<PartySupportRole, PlayerRoleInfo> Player = new Dictionary<PartySupportRole, PlayerRoleInfo>();
            public readonly Dictionary<PartySupportRole, double> Rates = new Dictionary<PartySupportRole, double>();
            public readonly HashSet<string> InMainParty = new HashSet<string>();
            public Dictionary<PartySupportRole, string> Live;
        }

        /// <summary>Null (with the reason) when the player's learning rate cannot be read: nothing may be decided then.</summary>
        private PlanInput GatherInput(out string problem)
        {
            problem = null;
            var input = new PlanInput { Live = PartyRoleGateway.LiveHolders() };
            foreach (Hero hero in Heroes())
            {
                string id = hero.StringId;
                input.InMainParty.Add(id);
                if (input.ById.ContainsKey(id) || !IsAutoRoleHolder(hero))
                {
                    continue;
                }

                input.ById[id] = hero;
                input.Candidates.Add(new RoleCandidate(id, new HeroStatsAdapter(hero), PartyRoleGateway.PerkCounts(hero)));
                input.Unmanaged[id] = PartyRoleGateway.UnmanagedRolesHeldBy(hero);
            }

            foreach (PartySupportRole role in PartyRoleGateway.ManagedRoles)
            {
                PlayerRoleInfo info = PartyRoleGateway.PlayerInfo(role, out double rate);
                if (info == null)
                {
                    problem = "cannot read your learning rate for " + PartyRoleAdvisor.SkillFor(role);
                    return null;
                }

                input.Player[role] = info;
                input.Rates[role] = rate;
            }

            return input;
        }

        private static PartyRolePlan Plan(PlanInput input, PartyRoleLedger ledger)
        {
            return PartyRolePlanner.Plan(input.Candidates, input.Live, ledger, PartyRoleGateway.MaxRolesPerHero(), input.Unmanaged, input.Player);
        }

        /// <summary>The ledger as stored, reconciled against the live holders; an empty store is seeded from the live holders.</summary>
        private PartyRoleLedger LoadLedger(PlanInput input, out bool seeded, bool warnIfUnreadable)
        {
            string text = _behavior.PartyRoleLedgerText;
            PartyRoleLedger ledger = PartyRoleLedger.Parse(text);
            seeded = string.IsNullOrEmpty(text);
            if (warnIfUnreadable && !seeded && ledger.Serialize() != text)
            {
                // Parse falls back to an empty ledger on malformed text; a valid "v1:" round-trips unchanged.
                SuiteLog.Warn("party-role ledger could not be read (\"" + (text.Length > 80 ? text.Substring(0, 80) : text) + "\"): starting with an empty ledger");
            }

            if (seeded)
            {
                ledger.SeedFromLegacy(input.Live, id => input.ById.ContainsKey(id));
            }

            return ledger;
        }

        /// <summary>A plan for display: computed on a copy of the ledger, nothing is stored, assigned or logged.</summary>
        public PartyRolePreview PreviewPlan()
        {
            if (Campaign.Current == null || !PartyRoleGateway.PlayerLeadsMainParty())
            {
                return null;
            }

            try
            {
                PlanInput input = GatherInput(out string problem);
                if (input == null)
                {
                    return null;
                }

                PartyRoleLedger ledger = LoadLedger(input, out bool seeded, false);
                if (!seeded)
                {
                    ledger.Reconcile(input.Live, id => input.InMainParty.Contains(id));
                }

                var names = new Dictionary<string, string>();
                foreach (KeyValuePair<string, Hero> pair in input.ById)
                {
                    names[pair.Key] = pair.Value.Name.ToString();
                }

                foreach (PartySupportRole role in PartyRoleGateway.ManagedRoles)
                {
                    Hero holder = PartyRoleGateway.GetHolder(role);
                    if (holder != null)
                    {
                        names[holder.StringId] = holder.Name.ToString();
                    }
                }

                return new PartyRolePreview(Plan(input, ledger), names, PartyRoleGateway.MaxRolesPerHero());
            }
            catch (Exception ex)
            {
                SuiteLog.Error("party role preview", ex);
                return null;
            }
        }

        /// <summary>The explicit command: apply the recommendation; returns how many roles actually changed hands.</summary>
        public int ApplyRecommendation()
        {
            if (Campaign.Current == null)
            {
                return 0;
            }

            using (PassScope scope = SuiteLog.Pass("Party role assignment", false))
            {
                try
                {
                    var byId = new Dictionary<string, Hero>();
                    foreach (Hero hero in Heroes())
                    {
                        byId[hero.StringId] = hero;
                    }

                    SuiteLog.Trace("candidates: " + byId.Count);
                    SuiteLog.Trace("max roles per hero: " + PartyRoleGateway.MaxRolesPerHero());
                    LogCurrentHolders();

                    int changed = 0;
                    foreach (RoleAssignment assignment in Recommend())
                    {
                        if (!byId.TryGetValue(assignment.HeroId, out Hero hero))
                        {
                            SuiteLog.Warn(assignment.Role + ": recommended hero " + assignment.HeroId + " not found");
                            SuiteLog.Count("party-role", ProofOutcome.Failed);
                            continue;
                        }

                        Hero before = PartyRoleGateway.GetHolder(assignment.Role);
                        if (PartyRoleGateway.Assign(assignment.Role, hero))
                        {
                            changed++;
                            SuiteLog.Decision("party-role", hero.Name.ToString(), assignment.Reason,
                                "assign " + assignment.Role,
                                before != null ? before.Name.ToString() : "(nobody)", hero.Name.ToString());
                            SuiteLog.Count("party-role", ProofOutcome.Changed);
                        }
                        else
                        {
                            SuiteLog.Skip("party-role", hero.Name + " " + assignment.Role,
                                "already held (" + assignment.Reason + ")");
                        }
                    }

                    scope.Complete(changed > 0, changed + " role(s) reassigned");
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error("party role assignment", ex);
                    SuiteLog.Count("party-role", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
            }
        }

        private void LogCurrentHolders()
        {
            foreach (PartySupportRole role in PartyRoleGateway.ManagedRoles)
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                SuiteLog.Trace("current " + role + ": " + (holder != null ? holder.Name.ToString() : "(nobody)"));
            }
        }

        /// <summary>
        /// The daily pass: plans over the Auto companions with the ledger and the player's XP rule, then releases
        /// automation-owned roles the player still learns from and assigns the rest. Roles set by hand are never touched.
        /// </summary>
        private int ApplyAutomatic()
        {
            using (PassScope scope = SuiteLog.Pass("Party role assignment", true))
            {
                // Persisted in the finally block: whatever was recorded must survive an exception later in the pass.
                PartyRoleLedger ledger = null;
                try
                {
                    if (!PartyRoleGateway.PlayerLeadsMainParty())
                    {
                        SuiteLog.Skip("party-role", "pass", "skipped: the player does not lead the main party");
                        scope.Complete(false, "skipped: player is not the party leader");
                        return 0;
                    }

                    PlanInput input = GatherInput(out string problem);
                    if (input == null)
                    {
                        SuiteLog.Warn("party-role pass aborted, roles unchanged: " + problem);
                        scope.Complete(true, "aborted: " + problem);
                        return 0;
                    }

                    Func<string, string> nameOf = id => NameOf(input, id);
                    ledger = LoadLedger(input, out bool seeded, true);
                    if (!seeded)
                    {
                        // Names for "was" come from the ledger before it forgets the record.
                        var was = new Dictionary<PartySupportRole, string>();
                        foreach (PartySupportRole role in PartyRoleGateway.ManagedRoles)
                        {
                            was[role] = ledger.RecordedHolder(role);
                        }

                        foreach (PartySupportRole role in ledger.Reconcile(input.Live, id => input.InMainParty.Contains(id)))
                        {
                            input.Live.TryGetValue(role, out string now);
                            SuiteLog.Line(PartyRoleLogLine.ChangedByYou(role, NameOf(input, was[role]), NameOf(input, now)));
                            SuiteLog.Keep();
                        }
                    }

                    PartyRolePlan plan = Plan(input, ledger);
                    int changed = 0;
                    int failed = 0;

                    foreach (RolePlanEntry entry in plan.Entries)
                    {
                        LogDecision(entry, input, nameOf);
                    }

                    // Free every role that changes hands first (released, or about to go to somebody else): a hero
                    // must never hold more than the cap, even for a moment, or vanilla silently drops one of his roles.
                    var blocked = new HashSet<PartySupportRole>();
                    foreach (RolePlanEntry entry in plan.Entries)
                    {
                        bool handOver = entry.Action == RolePlanAction.Assign && entry.LiveHolderId != null;
                        if (!entry.Release && !handOver)
                        {
                            continue;
                        }

                        if (PartyRoleGateway.Release(entry.Role))
                        {
                            ledger.RecordReleased(entry.Role);
                            if (!handOver)
                            {
                                changed++;
                                SuiteLog.Count("party-role", ProofOutcome.Changed);
                            }
                        }
                        else
                        {
                            failed++;
                            blocked.Add(entry.Role);
                            SuiteLog.Warn(entry.Role + ": could not release " + NameOf(input, entry.LiveHolderId));
                            SuiteLog.Count("party-role", ProofOutcome.Failed);
                        }
                    }

                    foreach (RolePlanEntry entry in plan.Entries)
                    {
                        if (entry.Action == RolePlanAction.Assign && !blocked.Contains(entry.Role))
                        {
                            if (input.ById.TryGetValue(entry.HeroId, out Hero hero) && PartyRoleGateway.Assign(entry.Role, hero))
                            {
                                ledger.RecordAssigned(entry.Role, entry.HeroId);
                                changed++;
                                SuiteLog.Count("party-role", ProofOutcome.Changed);
                            }
                            else
                            {
                                failed++;
                                SuiteLog.Warn(entry.Role + ": could not assign " + NameOf(input, entry.HeroId));
                                SuiteLog.Count("party-role", ProofOutcome.Failed);
                            }
                        }
                        else if (!entry.Release && entry.Action != RolePlanAction.Assign)
                        {
                            SuiteLog.Count("party-role", ProofOutcome.Skipped);
                        }
                    }

                    scope.Complete(changed > 0 || failed > 0, changed + " role(s) changed" + (failed > 0 ? ", " + failed + " failed" : string.Empty));
                    return changed;
                }
                catch (Exception ex)
                {
                    SuiteLog.Error("party role assignment", ex);
                    SuiteLog.Count("party-role", ProofOutcome.Failed);
                    scope.Fail("aborted after error");
                    return 0;
                }
                finally
                {
                    if (ledger != null)
                    {
                        _behavior.PartyRoleLedgerText = ledger.Serialize();
                    }
                }
            }
        }

        private static string NameOf(PlanInput input, string heroId)
        {
            if (heroId == null)
            {
                return "nobody";
            }

            if (input.ById.TryGetValue(heroId, out Hero hero))
            {
                return hero.Name.ToString();
            }

            foreach (PartySupportRole role in PartyRoleGateway.ManagedRoles)
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                if (holder != null && holder.StringId == heroId)
                {
                    return holder.Name.ToString();
                }
            }

            return Hero.MainHero != null && Hero.MainHero.StringId == heroId ? Hero.MainHero.Name.ToString() : heroId;
        }

        /// <summary>
        /// One proof line per role when the decision differs from the last one logged for that role, and always when
        /// this pass changes the role (a release or an assignment), even if the decision key repeats.
        /// </summary>
        private void LogDecision(RolePlanEntry entry, PlanInput input, Func<string, string> nameOf)
        {
            string skillId = PartyRoleAdvisor.SkillFor(entry.Role);
            input.Rates.TryGetValue(entry.Role, out double rate);
            string key = PartyRoleLogLine.DedupeKey(entry);
            bool changesRole = entry.Release || entry.Action == RolePlanAction.Assign;
            bool newDecision = _decisions.ShouldLog("party-role", entry.Role.ToString(), key);
            if (newDecision || changesRole)
            {
                SuiteLog.Line(PartyRoleLogLine.Format(entry, skillId, rate, nameOf));
                SuiteLog.Keep();
            }
        }

        /// <summary>
        /// Run the automatic pass for heroes whose party-role facet is set to Auto. The facet is
        /// party-wide rather than per hero, so a single hero opting in enables the pass.
        /// </summary>
        public int RunAutomaticPass()
        {
            if (Campaign.Current == null || !AnyHeroOptedIn())
            {
                return 0;
            }

            return ApplyAutomatic();
        }

        private bool AnyHeroOptedIn()
        {
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (_behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Only heroes actually travelling with the player can hold a party role - a governor in a
        /// distant town or a hero leading their own party would occupy a slot without contributing.
        /// </summary>
        private IEnumerable<Hero> Heroes()
        {
            foreach (Hero hero in _behavior.ManagedHeroes())
            {
                if (HeroEligibility.IsInMainParty(hero))
                {
                    yield return hero;
                }
            }

            if (HeroEligibility.IsInMainParty(Hero.MainHero))
            {
                yield return Hero.MainHero;
            }
        }
    }

    /// <summary>A plan for display plus what is needed to name its heroes and explain the role cap.</summary>
    public sealed class PartyRolePreview
    {
        private readonly IReadOnlyDictionary<string, string> _names;

        public PartyRolePreview(PartyRolePlan plan, IReadOnlyDictionary<string, string> names, int roleCap)
        {
            Plan = plan;
            _names = names;
            RoleCap = roleCap;
        }

        public PartyRolePlan Plan { get; }

        public int RoleCap { get; }

        public string NameOf(string heroId)
        {
            return heroId != null && _names.TryGetValue(heroId, out string name) ? name : heroId;
        }
    }
}
