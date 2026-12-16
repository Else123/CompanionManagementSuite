using System.Collections.Generic;
using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    public enum PartyJobState
    {
        NotInParty,
        AutomationOff,

        /// <summary>The hero holds (or will be given) a role; <see cref="PartyJobInfo.Role"/> is the first one.</summary>
        HoldsRoles,

        /// <summary>The hero's best role is kept for the player's XP.</summary>
        KeptForPlayer,

        /// <summary>The hero's best role goes to <see cref="PartyJobInfo.OtherHeroId"/>.</summary>
        OthersBetter,

        /// <summary>The hero's best role is taken (set by hand / non-Auto holder) or the cap blocks him.</summary>
        AllTaken,

        /// <summary>
        /// The hero is the best by skill for <see cref="PartyJobInfo.Role"/> but already holds the vanilla
        /// maximum of roles, so <see cref="PartyJobInfo.OtherHeroId"/> got it; <see cref="PartyJobInfo.HeldRoles"/> lists his roles.
        /// Takes precedence over HoldsRoles.
        /// </summary>
        AtRoleCap,

        /// <summary>The hero has no skill in any role.</summary>
        NoSkill,
    }

    public struct PartyJobInfo
    {
        public PartyJobInfo(PartyJobState state, PartySupportRole? role, string otherHeroId, IReadOnlyList<PartySupportRole> heldRoles = null)
        {
            State = state;
            Role = role;
            OtherHeroId = otherHeroId;
            HeldRoles = heldRoles ?? new PartySupportRole[0];
        }

        /// <summary>For AtRoleCap: the managed roles the hero holds after the plan. Never null.</summary>
        public IReadOnlyList<PartySupportRole> HeldRoles { get; }

        public PartyJobState State { get; }

        public PartySupportRole? Role { get; }

        public string OtherHeroId { get; }
    }

    /// <summary>Why a hero does (not) have a party job; the UI turns the result into one line.</summary>
    public static class PartyJobStatus
    {
        private static readonly PartySupportRole[] AllRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };

        /// <param name="heldRoles">Roles the hero holds right now; may be null.</param>
        public static PartyJobInfo Evaluate(
            PartyRolePlan plan,
            string heroId,
            bool inMainParty,
            AutomationLevel level,
            IReadOnlyList<PartySupportRole> heldRoles)
        {
            if (!inMainParty)
            {
                return new PartyJobInfo(PartyJobState.NotInParty, null, null);
            }

            if (level != AutomationLevel.Auto)
            {
                return new PartyJobInfo(PartyJobState.AutomationOff, null, null);
            }

            if (plan != null)
            {
                foreach (PartySupportRole role in AllRoles)
                {
                    RolePlanEntry entry = plan.For(role);
                    if (entry == null || entry.HeroId == null)
                    {
                        continue;
                    }

                    foreach (RoleCapSkip skip in entry.CapSkipped)
                    {
                        if (skip.HeroId == heroId)
                        {
                            return new PartyJobInfo(PartyJobState.AtRoleCap, role, entry.HeroId, skip.HeldRoles);
                        }
                    }
                }
            }

            if (heldRoles != null && heldRoles.Count > 0)
            {
                return new PartyJobInfo(PartyJobState.HoldsRoles, heldRoles[0], null);
            }

            RolePlanEntry best = null;
            RoleRanking bestRank = null;
            if (plan != null)
            {
                foreach (PartySupportRole role in AllRoles)
                {
                    RolePlanEntry entry = plan.For(role);
                    if (entry == null)
                    {
                        continue;
                    }

                    if ((entry.Action == RolePlanAction.Assign || entry.Action == RolePlanAction.Keep) && entry.HeroId == heroId)
                    {
                        return new PartyJobInfo(PartyJobState.HoldsRoles, role, null);
                    }

                    foreach (RoleRanking rank in entry.Ranked)
                    {
                        if (rank.HeroId != heroId)
                        {
                            continue;
                        }

                        if (bestRank == null || rank.Skill > bestRank.Skill || (rank.Skill == bestRank.Skill && rank.Perks > bestRank.Perks))
                        {
                            best = entry;
                            bestRank = rank;
                        }
                    }
                }
            }

            if (best == null)
            {
                return new PartyJobInfo(PartyJobState.NoSkill, null, null);
            }

            switch (best.Action)
            {
                case RolePlanAction.KeptForPlayer:
                    return new PartyJobInfo(PartyJobState.KeptForPlayer, best.Role, null);
                case RolePlanAction.Assign:
                case RolePlanAction.Keep:
                    return new PartyJobInfo(PartyJobState.OthersBetter, best.Role, best.HeroId);
                default:
                    return new PartyJobInfo(PartyJobState.AllTaken, best.Role, best.LiveHolderId);
            }
        }
    }
}
