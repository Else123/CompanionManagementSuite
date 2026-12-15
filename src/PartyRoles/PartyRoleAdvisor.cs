using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Suitability;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// Works out who should hold which party support role. Greedy over the best (role, hero) pairs:
    /// the strongest single fit is locked in first, then the next, which is what a player does by hand.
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

            var pairs = new List<RoleAssignment>();
            foreach (PartySupportRole role in AllRoles)
            {
                if (lockedRoles != null && lockedRoles.Contains(role))
                {
                    continue;
                }

                string skillId = SkillFor(role);
                foreach (RoleCandidate candidate in candidates)
                {
                    int score = candidate.Stats.GetSkill(skillId);
                    if (score > 0)
                    {
                        pairs.Add(new RoleAssignment(role, candidate.HeroId, score, skillId + " " + score));
                    }
                }
            }

            // Highest score first; ties broken by role then hero id so the outcome is deterministic
            // and does not shuffle between passes.
            pairs.Sort((a, b) =>
            {
                int byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0)
                {
                    return byScore;
                }

                int byRole = ((int)a.Role).CompareTo((int)b.Role);
                return byRole != 0 ? byRole : string.CompareOrdinal(a.HeroId, b.HeroId);
            });

            var filledRoles = new HashSet<PartySupportRole>();

            // Seed with what each hero already holds, so the cap is measured against the live state
            // rather than against this recommendation alone.
            var rolesPerHero = new Dictionary<string, int>();
            if (rolesAlreadyHeld != null)
            {
                foreach (KeyValuePair<string, int> held in rolesAlreadyHeld)
                {
                    rolesPerHero[held.Key] = held.Value;
                }
            }

            foreach (RoleAssignment pair in pairs)
            {
                if (filledRoles.Contains(pair.Role))
                {
                    continue;
                }

                rolesPerHero.TryGetValue(pair.HeroId, out int held);
                if (held >= cap)
                {
                    continue;
                }

                result.Add(pair);
                filledRoles.Add(pair.Role);
                rolesPerHero[pair.HeroId] = held + 1;
            }

            return result;
        }
    }
}
