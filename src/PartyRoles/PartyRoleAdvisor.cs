using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Suitability;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// Works out who should hold which party support role: the exact optimum over all assignments,
    /// maximising total skill. Ties: (1) higher total perk count, (2) the first solution in stable
    /// order (role order, then hero id ascending; a filled role beats an empty one).
    ///
    /// Two vanilla constraints shape the result: a role has exactly one holder, and a hero may only
    /// hold a limited number of roles (<c>ClanMemberPartyRoleModel.MaximumPartyRoleAssignmentCount</c>).
    /// Exceeding that cap would make the game silently drop one of the hero's existing roles, so the
    /// cap is enforced here instead of being discovered after the fact.
    /// </summary>
    public sealed class PartyRoleAdvisor
    {
        private static readonly PartySupportRole[] AllRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };

        /// <summary>The vanilla skill that governs each role.</summary>
        public static string SkillFor(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return Skills.Scouting;
                case PartySupportRole.Quartermaster: return Skills.Steward;
                case PartySupportRole.Engineer: return Skills.Engineering;
                case PartySupportRole.Surgeon: return Skills.Medicine;
                default: return null;
            }
        }

        /// <summary>
        /// Propose a holder for each role. Heroes with no skill at all in a role are never proposed -
        /// an empty role is no worse than a holder who contributes nothing, and it keeps that hero
        /// free for a role they are actually good at.
        /// </summary>
        /// <param name="candidates">Heroes available for assignment.</param>
        /// <param name="maxRolesPerHero">Vanilla cap on roles per hero; values below 1 are treated as 1.</param>
        /// <param name="rolesAlreadyHeld">
        /// Per hero, how many party roles they hold that this advisor does **not** manage - notably the
        /// War Sails first mate and navigator, which count toward vanilla's cap all the same. Those
        /// consume cap that is not available for scout, quartermaster, engineer or surgeon; without
        /// them the advisor would push a hero past the cap and vanilla would silently drop one of the
        /// hero's existing roles. The four managed roles must not be counted here: they are being
        /// re-planned, so counting them would double up. May be null.
        /// </param>
        /// <param name="lockedRoles">
        /// Roles that must not be proposed at all, e.g. because the player assigned them by hand. May be null.
        /// </param>
        public IReadOnlyList<RoleAssignment> Assign(
            IReadOnlyList<RoleCandidate> candidates,
            int maxRolesPerHero,
            IReadOnlyDictionary<string, int> rolesAlreadyHeld = null,
            ISet<PartySupportRole> lockedRoles = null)
        {
            var result = new List<RoleAssignment>();
            if (candidates == null || candidates.Count == 0)
            {
                return result;
            }

            int cap = maxRolesPerHero < 1 ? 1 : maxRolesPerHero;

            // Heroes in stable id order: the first optimum found wins ties, so the outcome is deterministic.
            var heroes = new List<RoleCandidate>(candidates);
            heroes.Sort((x, y) => string.CompareOrdinal(x.HeroId, y.HeroId));

            var roles = new List<PartySupportRole>();
            foreach (PartySupportRole role in AllRoles)
            {
                if (lockedRoles == null || !lockedRoles.Contains(role))
                {
                    roles.Add(role);
                }
            }

            // Per open role: heroes with skill > 0, plus the best skill for the bound.
            var options = new List<RoleOption>[roles.Count];
            var maxSkill = new int[roles.Count];
            for (int r = 0; r < roles.Count; r++)
            {
                options[r] = new List<RoleOption>();
                string skillId = SkillFor(roles[r]);
                for (int h = 0; h < heroes.Count; h++)
                {
                    int skill = heroes[h].Stats.GetSkill(skillId);
                    if (skill > 0)
                    {
                        options[r].Add(new RoleOption(h, skill, heroes[h].PerkCount(roles[r])));
                        if (skill > maxSkill[r])
                        {
                            maxSkill[r] = skill;
                        }
                    }
                }
            }

            // Suffix sums of the per-role maxima: an upper bound on what the remaining roles can add.
            var bound = new long[roles.Count + 1];
            for (int r = roles.Count - 1; r >= 0; r--)
            {
                bound[r] = bound[r + 1] + maxSkill[r];
            }

            var used = new int[heroes.Count];
            if (rolesAlreadyHeld != null)
            {
                for (int h = 0; h < heroes.Count; h++)
                {
                    rolesAlreadyHeld.TryGetValue(heroes[h].HeroId, out used[h]);
                }
            }

            var current = new int[roles.Count];
            var best = new int[roles.Count];
            for (int r = 0; r < roles.Count; r++)
            {
                current[r] = -1;
                best[r] = -1;
            }

            long bestSkill = -1;
            long bestPerks = -1;

            void Search(int r, long skill, long perks)
            {
                if (r == roles.Count)
                {
                    // Strictly better only: ties keep the first (lowest role/hero order) solution.
                    if (skill > bestSkill || (skill == bestSkill && perks > bestPerks))
                    {
                        bestSkill = skill;
                        bestPerks = perks;
                        Array.Copy(current, best, current.Length);
                    }

                    return;
                }

                if (skill + bound[r] < bestSkill)
                {
                    return;
                }

                foreach (RoleOption option in options[r])
                {
                    if (used[option.HeroIndex] >= cap)
                    {
                        continue;
                    }

                    used[option.HeroIndex]++;
                    current[r] = option.HeroIndex;
                    Search(r + 1, skill + option.Skill, perks + option.Perks);
                    current[r] = -1;
                    used[option.HeroIndex]--;
                }

                // "Nobody" is always an option; tried last so a filled role wins an exact tie.
                Search(r + 1, skill, perks);
            }

            Search(0, 0, 0);

            for (int r = 0; r < roles.Count; r++)
            {
                if (best[r] < 0)
                {
                    continue;
                }

                RoleCandidate hero = heroes[best[r]];
                string skillId = SkillFor(roles[r]);
                int score = hero.Stats.GetSkill(skillId);
                int perks = hero.PerkCount(roles[r]);
                result.Add(new RoleAssignment(roles[r], hero.HeroId, score, skillId + " " + score + ", " + perks + " perk(s)", perks));
            }

            return result;
        }

        private struct RoleOption
        {
            public RoleOption(int heroIndex, int skill, int perks)
            {
                HeroIndex = heroIndex;
                Skill = skill;
                Perks = perks;
            }

            public int HeroIndex { get; }

            public int Skill { get; }

            public int Perks { get; }
        }
    }
}
