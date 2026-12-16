using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// The one proof-log decision line per role of the automatic party-role pass (English, id-stable:
    /// role and skill names are the enum/skill ids, hero names come from the caller).
    /// </summary>
    public static class PartyRoleLogLine
    {
        /// <param name="entry">The role's plan entry.</param>
        /// <param name="skillId">The skill that governs the role (e.g. "Engineering").</param>
        /// <param name="learningRate">The game's learning rate of the player for that skill (as logged).</param>
        /// <param name="nameOf">Display name for a hero id; null yields "nobody".</param>
        public static string Format(RolePlanEntry entry, string skillId, double learningRate, Func<string, string> nameOf)
        {
            string head = "party-role " + entry.Role + ": ";
            if (entry.Action == RolePlanAction.LeftAlone)
            {
                return head + "set by you (" + Name(nameOf, entry.LiveHolderId) + ") -> left alone";
            }

            var sb = new StringBuilder(head);
            if (entry.PlayerCanGainXp)
            {
                sb.Append("you learn ").Append(skillId);
            }
            else
            {
                sb.Append("you learn nothing more in ").Append(skillId);
            }

            sb.Append(" (skill ").Append(entry.PlayerSkill).Append(", rate ")
              .Append(learningRate.ToString("0.##", CultureInfo.InvariantCulture)).Append(") -> ");

            switch (entry.Action)
            {
                case RolePlanAction.KeptForPlayer:
                    sb.Append("kept for you");
                    break;
                case RolePlanAction.Assign:
                case RolePlanAction.Keep:
                    sb.Append(entry.Action == RolePlanAction.Keep ? "keep " : "assign ").Append(Name(nameOf, entry.HeroId));
                    RoleRanking chosen = Find(entry.Ranked, entry.HeroId);
                    if (chosen != null)
                    {
                        sb.Append(" (").Append(skillId).Append(' ').Append(chosen.Skill).Append(", ").Append(Perks(chosen.Perks)).Append(')');
                    }

                    break;
                default:
                    sb.Append("nobody qualified");
                    break;
            }

            if (entry.Release)
            {
                sb.Append("; released ").Append(Name(nameOf, entry.LiveHolderId)).Append(" (set by the automation)");
            }

            if (entry.CapSkipped.Count > 0)
            {
                sb.Append("; at cap: ");
                for (int i = 0; i < entry.CapSkipped.Count; i++)
                {
                    RoleCapSkip skip = entry.CapSkipped[i];
                    var held = new List<string>();
                    foreach (PartySupportRole role in skip.HeldRoles)
                    {
                        held.Add(role.ToString());
                    }

                    if (skip.OtherHeldCount > 0)
                    {
                        held.Add("+" + skip.OtherHeldCount + " other");
                    }

                    sb.Append(i > 0 ? ", " : string.Empty).Append(Name(nameOf, skip.HeroId)).Append(' ').Append(skip.Skill)
                      .Append(" (holds ").Append(string.Join(", ", held.ToArray())).Append(')');
                }
            }

            if (entry.Action == RolePlanAction.KeptForPlayer || entry.Action == RolePlanAction.NoCandidate)
            {
                if (entry.Ranked.Count > 0)
                {
                    sb.Append("; candidates: ");
                    for (int i = 0; i < entry.Ranked.Count; i++)
                    {
                        RoleRanking r = entry.Ranked[i];
                        sb.Append(i > 0 ? ", " : string.Empty).Append(Name(nameOf, r.HeroId)).Append(' ').Append(r.Skill)
                          .Append(" (").Append(Perks(r.Perks)).Append(')');
                    }
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// What makes a decision "different" for the log: role, action (Keep = Assign), chosen hero, whether the
        /// player still gains XP, and for LeftAlone the holder. Skill, rate, perks and the candidate list are not part of it.
        /// </summary>
        public static string DedupeKey(RolePlanEntry entry)
        {
            RolePlanAction action = entry.Action == RolePlanAction.Keep ? RolePlanAction.Assign : entry.Action;
            return entry.Role + "|" + action + "|" + (entry.HeroId ?? string.Empty) + "|" + (entry.PlayerCanGainXp ? "xp" : "noxp")
                + "|" + (entry.Action == RolePlanAction.LeftAlone ? entry.LiveHolderId ?? string.Empty : string.Empty);
        }

        /// <summary>The line for a role that turned Manual because the player changed it.</summary>
        public static string ChangedByYou(PartySupportRole role, string wasName, string nowName)
        {
            return "party-role " + role + ": changed by you (was " + wasName + ", now " + nowName + ") - left alone from now on";
        }

        private static string Perks(int count)
        {
            return count + (count == 1 ? " perk" : " perks");
        }

        private static string Name(Func<string, string> nameOf, string id)
        {
            return id == null ? "nobody" : (nameOf == null ? id : nameOf(id) ?? id);
        }

        private static RoleRanking Find(IReadOnlyList<RoleRanking> ranked, string heroId)
        {
            foreach (RoleRanking r in ranked)
            {
                if (r.HeroId == heroId)
                {
                    return r;
                }
            }

            return null;
        }
    }
}
