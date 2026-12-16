using System;
using System.Collections.Generic;
using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    public enum RolePlanAction
    {
        /// <summary>The player still gains XP from this role; the automation does not assign it (and releases an own holder).</summary>
        KeptForPlayer,

        /// <summary>Set by hand, or held by a non-Auto hero / the player: not touched.</summary>
        LeftAlone,

        /// <summary>Put <see cref="RolePlanEntry.HeroId"/> into the role.</summary>
        Assign,

        /// <summary>The chosen hero already holds it.</summary>
        Keep,

        /// <summary>Nobody suitable (no candidate with skill, or caps exhausted).</summary>
        NoCandidate,
    }

    /// <summary>One ranked candidate for a role (proof log).</summary>
    public sealed class RoleRanking
    {
        public RoleRanking(string heroId, int skill, int perks)
        {
            HeroId = heroId;
            Skill = skill;
            Perks = perks;
        }

        public string HeroId { get; }

        public int Skill { get; }

        public int Perks { get; }
    }

    /// <summary>The player's standing for one role's skill, computed by the integration layer.</summary>
    public sealed class PlayerRoleInfo
    {
        public PlayerRoleInfo(int skill, bool canGainXp)
        {
            Skill = skill;
            CanGainXp = canGainXp;
        }

        public int Skill { get; }

        /// <summary>See <see cref="PlayerRoleXp.CanGainXp"/>.</summary>
        public bool CanGainXp { get; }
    }

    /// <summary>A candidate who ranks above the chosen holder but is at the role cap (proof log / UI).</summary>
    public sealed class RoleCapSkip
    {
        public RoleCapSkip(string heroId, int skill, IReadOnlyList<PartySupportRole> heldRoles, int otherHeldCount)
        {
            HeroId = heroId;
            Skill = skill;
            HeldRoles = heldRoles;
            OtherHeldCount = otherHeldCount;
        }

        public string HeroId { get; }

        public int Skill { get; }

        /// <summary>The managed roles this hero holds after the plan (assigned, kept, or left alone).</summary>
        public IReadOnlyList<PartySupportRole> HeldRoles { get; }

        /// <summary>Roles outside the managed four (War Sails) that also count toward the cap.</summary>
        public int OtherHeldCount { get; }
    }

    public sealed class RolePlanEntry
    {
        public RolePlanEntry(
            PartySupportRole role,
            RolePlanAction action,
            string heroId,
            bool release,
            string liveHolderId,
            IReadOnlyList<RoleRanking> ranked,
            int playerSkill,
            bool playerCanGainXp,
            IReadOnlyList<RoleCapSkip> capSkipped = null)
        {
            CapSkipped = capSkipped ?? new RoleCapSkip[0];
            Role = role;
            Action = action;
            HeroId = heroId;
            Release = release;
            LiveHolderId = liveHolderId;
            Ranked = ranked;
            PlayerSkill = playerSkill;
            PlayerCanGainXp = playerCanGainXp;
        }

        public PartySupportRole Role { get; }

        public RolePlanAction Action { get; }

        /// <summary>Target hero for Assign / Keep; null otherwise.</summary>
        public string HeroId { get; }

        /// <summary>
        /// True when the live holder is automation-owned and must be set to nobody
        /// (KeptForPlayer, or NoCandidate for a holder who no longer qualifies).
        /// </summary>
        public bool Release { get; }

        public string LiveHolderId { get; }

        /// <summary>Candidates with skill &gt; 0, best first (skill, perks, hero id).</summary>
        public IReadOnlyList<RoleRanking> Ranked { get; }

        public int PlayerSkill { get; }

        public bool PlayerCanGainXp { get; }

        /// <summary>Candidates better than the chosen holder (best first) who were skipped because they are at the role cap.</summary>
        public IReadOnlyList<RoleCapSkip> CapSkipped { get; }
    }

    public sealed class PartyRolePlan
    {
        public PartyRolePlan(IReadOnlyList<RolePlanEntry> entries)
        {
            Entries = entries;
        }

        /// <summary>One entry per role, in <see cref="PartySupportRole"/> order.</summary>
        public IReadOnlyList<RolePlanEntry> Entries { get; }

        public RolePlanEntry For(PartySupportRole role)
        {
            foreach (RolePlanEntry entry in Entries)
            {
                if (entry.Role == role)
                {
                    return entry;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Full plan for the automatic party-role pass. Per role: left alone if the player set it (Manual)
    /// or a non-automation holder has it; kept for the player if he still gains XP from it; otherwise
    /// part of the optimum computed by <see cref="PartyRoleAdvisor"/> over the remaining roles.
    /// </summary>
    public static class PartyRolePlanner
    {
        private static readonly PartySupportRole[] AllRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };

        /// <param name="candidates">Auto-facet companions in the main party.</param>
        /// <param name="liveHolders">Current holder id per role; missing/null = nobody.</param>
        /// <param name="ledger">Reconciled ledger (call <see cref="PartyRoleLedger.Reconcile"/> first).</param>
        /// <param name="rolesAlreadyHeld">Roles per hero outside the four managed ones (War Sails); see <see cref="PartyRoleAdvisor.Assign"/>.</param>
        /// <param name="player">Per role the player's skill and XP flag; a missing role counts as "cannot gain XP".</param>
        public static PartyRolePlan Plan(
            IReadOnlyList<RoleCandidate> candidates,
            IReadOnlyDictionary<PartySupportRole, string> liveHolders,
            PartyRoleLedger ledger,
            int maxRolesPerHero,
            IReadOnlyDictionary<string, int> rolesAlreadyHeld,
            IReadOnlyDictionary<PartySupportRole, PlayerRoleInfo> player)
        {
            candidates = candidates ?? new List<RoleCandidate>();
            ledger = ledger ?? new PartyRoleLedger();

            var held = new Dictionary<string, int>();
            if (rolesAlreadyHeld != null)
            {
                foreach (KeyValuePair<string, int> pair in rolesAlreadyHeld)
                {
                    held[pair.Key] = pair.Value;
                }
            }

            var candidateIds = new HashSet<string>();
            foreach (RoleCandidate c in candidates)
            {
                candidateIds.Add(c.HeroId);
            }

            var kind = new Dictionary<PartySupportRole, RolePlanAction>();
            var release = new Dictionary<PartySupportRole, bool>();
            var locked = new HashSet<PartySupportRole>();

            foreach (PartySupportRole role in AllRoles)
            {
                string live = HolderOf(liveHolders, role);
                // A holder who is no longer an Auto candidate (switched to Off/Suggest) is left alone; the
                // ledger keeps its record, so he is automation-owned again when switched back to Auto.
                bool owned = ledger.IsAutomationOwned(role, live) && candidateIds.Contains(live);
                PlayerRoleInfo info = PlayerOf(player, role);

                if (ledger.IsManual(role) || (live != null && !owned))
                {
                    // Untouchable: the roles it holds count against that hero's cap.
                    kind[role] = RolePlanAction.LeftAlone;
                    locked.Add(role);
                    if (live != null)
                    {
                        held.TryGetValue(live, out int n);
                        held[live] = n + 1;
                    }
                }
                else if (info.CanGainXp)
                {
                    kind[role] = RolePlanAction.KeptForPlayer;
                    release[role] = owned;
                    locked.Add(role);
                }
            }

            IReadOnlyList<RoleAssignment> optimum = new PartyRoleAdvisor().Assign(candidates, maxRolesPerHero, held, locked);

            int cap = maxRolesPerHero < 1 ? 1 : maxRolesPerHero;

            // Managed roles each hero ends up with: left-alone holdings plus the optimum.
            var load = new Dictionary<string, List<PartySupportRole>>();
            void AddLoad(string hero, PartySupportRole role)
            {
                if (!load.TryGetValue(hero, out List<PartySupportRole> l))
                {
                    load[hero] = l = new List<PartySupportRole>();
                }

                l.Add(role);
            }

            foreach (PartySupportRole role in AllRoles)
            {
                string live = HolderOf(liveHolders, role);
                if (kind.TryGetValue(role, out RolePlanAction k) && k == RolePlanAction.LeftAlone && live != null)
                {
                    AddLoad(live, role);
                }
            }

            foreach (RoleAssignment a in optimum)
            {
                AddLoad(a.HeroId, a.Role);
            }

            var entries = new List<RolePlanEntry>();
            foreach (PartySupportRole role in AllRoles)
            {
                string live = HolderOf(liveHolders, role);
                PlayerRoleInfo info = PlayerOf(player, role);
                IReadOnlyList<RoleRanking> ranked = Rank(candidates, role);

                if (kind.TryGetValue(role, out RolePlanAction fixedAction))
                {
                    bool rel = release.TryGetValue(role, out bool r) && r;
                    entries.Add(new RolePlanEntry(role, fixedAction, null, rel, live, ranked, info.Skill, info.CanGainXp));
                    continue;
                }

                RoleAssignment chosen = null;
                foreach (RoleAssignment a in optimum)
                {
                    if (a.Role == role)
                    {
                        chosen = a;
                    }
                }

                var skips = new List<RoleCapSkip>();
                foreach (RoleRanking rank in ranked)
                {
                    if (chosen != null && rank.HeroId == chosen.HeroId)
                    {
                        break;
                    }

                    load.TryGetValue(rank.HeroId, out List<PartySupportRole> roles);
                    int outside = 0;
                    if (rolesAlreadyHeld != null)
                    {
                        rolesAlreadyHeld.TryGetValue(rank.HeroId, out outside);
                    }

                    int total = (roles == null ? 0 : roles.Count) + outside;
                    if (total >= cap)
                    {
                        skips.Add(new RoleCapSkip(rank.HeroId, rank.Skill, roles ?? new List<PartySupportRole>(), outside));
                    }
                }

                if (chosen == null)
                {
                    // Role is open but nobody qualifies; an automation-owned holder who dropped out is released.
                    entries.Add(new RolePlanEntry(role, RolePlanAction.NoCandidate, null, live != null, live, ranked, info.Skill, info.CanGainXp, skips));
                }
                else
                {
                    RolePlanAction action = chosen.HeroId == live ? RolePlanAction.Keep : RolePlanAction.Assign;
                    entries.Add(new RolePlanEntry(role, action, chosen.HeroId, false, live, ranked, info.Skill, info.CanGainXp, skips));
                }
            }

            return new PartyRolePlan(entries);
        }

        private static string HolderOf(IReadOnlyDictionary<PartySupportRole, string> holders, PartySupportRole role)
        {
            string id = null;
            if (holders != null)
            {
                holders.TryGetValue(role, out id);
            }

            return id;
        }

        private static PlayerRoleInfo PlayerOf(IReadOnlyDictionary<PartySupportRole, PlayerRoleInfo> player, PartySupportRole role)
        {
            PlayerRoleInfo info = null;
            if (player != null)
            {
                player.TryGetValue(role, out info);
            }

            return info ?? new PlayerRoleInfo(0, false);
        }

        private static IReadOnlyList<RoleRanking> Rank(IReadOnlyList<RoleCandidate> candidates, PartySupportRole role)
        {
            string skillId = PartyRoleAdvisor.SkillFor(role);
            var list = new List<RoleRanking>();
            foreach (RoleCandidate c in candidates)
            {
                int skill = c.Stats.GetSkill(skillId);
                if (skill > 0)
                {
                    list.Add(new RoleRanking(c.HeroId, skill, c.PerkCount(role)));
                }
            }

            list.Sort((a, b) =>
            {
                int bySkill = b.Skill.CompareTo(a.Skill);
                if (bySkill != 0)
                {
                    return bySkill;
                }

                int byPerks = b.Perks.CompareTo(a.Perks);
                return byPerks != 0 ? byPerks : string.CompareOrdinal(a.HeroId, b.HeroId);
            });
            return list;
        }
    }
}
