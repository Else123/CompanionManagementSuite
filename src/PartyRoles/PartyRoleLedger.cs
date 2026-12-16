using System;
using System.Collections.Generic;
using System.Text;
using CompanionSuite.Core;

namespace CompanionSuite.PartyRoles
{
    /// <summary>
    /// Remembers per role which hero the automation last put there, or that the player changed
    /// the role by hand ("Manual"). Lets the automation tell its own assignments from the player's
    /// and release only the former.
    /// </summary>
    public sealed class PartyRoleLedger
    {
        private const string Prefix = "v1:";
        private const string ManualToken = "@manual";

        // role -> hero id, or null for Manual. Absent = no record.
        private readonly Dictionary<PartySupportRole, string> _records = new Dictionary<PartySupportRole, string>();

        public bool IsManual(PartySupportRole role)
        {
            return _records.TryGetValue(role, out string hero) && hero == null;
        }

        /// <summary>Record exists, is not Manual and names the current live holder.</summary>
        public bool IsAutomationOwned(PartySupportRole role, string liveHolderId)
        {
            return liveHolderId != null
                && _records.TryGetValue(role, out string hero)
                && hero != null
                && hero == liveHolderId;
        }

        /// <summary>The hero id the automation recorded for the role; null when Manual or no record.</summary>
        public string RecordedHolder(PartySupportRole role)
        {
            return _records.TryGetValue(role, out string hero) ? hero : null;
        }

        public void RecordAssigned(PartySupportRole role, string heroId)
        {
            if (heroId == null)
            {
                throw new ArgumentNullException(nameof(heroId));
            }

            _records[role] = heroId;
        }

        /// <summary>The automation released the role: no record, the role is free again.</summary>
        public void RecordReleased(PartySupportRole role)
        {
            _records.Remove(role);
        }

        /// <summary>
        /// Marks every automation-recorded role whose live holder differs (including nobody) as Manual,
        /// unless the recorded hero is gone (not in the main party any more, or dead): then the record is
        /// dropped and the role is free for the automation again. Missing keys in <paramref name="liveHolders"/>
        /// mean "nobody". Returns the roles turned Manual.
        /// </summary>
        /// <param name="isInMainPartyAndAlive">Whether a hero id is still a living main-party member; null = everybody is.</param>
        public IReadOnlyList<PartySupportRole> Reconcile(IReadOnlyDictionary<PartySupportRole, string> liveHolders, Func<string, bool> isInMainPartyAndAlive = null)
        {
            var changed = new List<PartySupportRole>();
            foreach (PartySupportRole role in AllRoles)
            {
                if (!_records.TryGetValue(role, out string recorded) || recorded == null)
                {
                    continue;
                }

                string live = null;
                if (liveHolders != null)
                {
                    liveHolders.TryGetValue(role, out live);
                }

                if (live != recorded)
                {
                    if (isInMainPartyAndAlive != null && !isInMainPartyAndAlive(recorded))
                    {
                        _records.Remove(role);
                    }
                    else
                    {
                        _records[role] = null;
                        changed.Add(role);
                    }
                }
            }

            return changed;
        }

        /// <summary>
        /// Migration for saves without a ledger: every live holder that is an Auto-facet hero counts
        /// as automation-owned (the old semantics). Only call when no ledger string was stored.
        /// </summary>
        public void SeedFromLegacy(IReadOnlyDictionary<PartySupportRole, string> liveHolders, Func<string, bool> isAutoFacetHero)
        {
            if (liveHolders == null || isAutoFacetHero == null)
            {
                return;
            }

            foreach (PartySupportRole role in AllRoles)
            {
                if (liveHolders.TryGetValue(role, out string hero) && hero != null && isAutoFacetHero(hero))
                {
                    _records[role] = hero;
                }
            }
        }

        /// <summary>Single-string form, e.g. "v1:Scout=hur;Engineer=@manual". Never empty.</summary>
        public string Serialize()
        {
            var sb = new StringBuilder(Prefix);
            bool first = true;
            foreach (PartySupportRole role in AllRoles)
            {
                if (!_records.TryGetValue(role, out string hero))
                {
                    continue;
                }

                if (!first)
                {
                    sb.Append(';');
                }

                first = false;
                sb.Append(role.ToString()).Append('=')
                  .Append(hero == null ? ManualToken : Uri.EscapeDataString(hero));
            }

            return sb.ToString();
        }

        /// <summary>Parses <see cref="Serialize"/> output; null, empty or malformed input yields an empty ledger. Never throws.</summary>
        public static PartyRoleLedger Parse(string text)
        {
            var ledger = new PartyRoleLedger();
            try
            {
                if (string.IsNullOrEmpty(text) || !text.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    return ledger;
                }

                string body = text.Substring(Prefix.Length);
                if (body.Length == 0)
                {
                    return ledger;
                }

                var parsed = new Dictionary<PartySupportRole, string>();
                foreach (string part in body.Split(';'))
                {
                    int eq = part.IndexOf('=');
                    if (eq <= 0 || eq == part.Length - 1)
                    {
                        return new PartyRoleLedger();
                    }

                    string roleName = part.Substring(0, eq);
                    if (!Enum.TryParse(roleName, false, out PartySupportRole role)
                        || !Enum.IsDefined(typeof(PartySupportRole), role)
                        || char.IsDigit(roleName[0]))
                    {
                        return new PartyRoleLedger();
                    }

                    string value = part.Substring(eq + 1);
                    parsed[role] = value == ManualToken ? null : Uri.UnescapeDataString(value);
                }

                foreach (KeyValuePair<PartySupportRole, string> pair in parsed)
                {
                    ledger._records[pair.Key] = pair.Value;
                }
            }
            catch (Exception)
            {
                return new PartyRoleLedger();
            }

            return ledger;
        }

        private static readonly PartySupportRole[] AllRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };
    }
}
