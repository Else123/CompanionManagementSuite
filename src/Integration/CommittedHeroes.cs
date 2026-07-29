using System.Collections.Generic;
using CompanionSuite.Core;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Heroes already doing something the clan depends on, and therefore off-limits to any facet that
    /// would send them elsewhere.
    ///
    /// This lives in one place on purpose: governors and party leaders both need the same answer, and
    /// two separate lists would eventually disagree - at which point one feature sends away the hero
    /// the other is protecting.
    /// </summary>
    public static class CommittedHeroes
    {
        private static readonly PartySupportRole[] ManagedRoles =
        {
            PartySupportRole.Scout,
            PartySupportRole.Quartermaster,
            PartySupportRole.Engineer,
            PartySupportRole.Surgeon,
        };

        /// <summary>Ids of heroes holding a party support role.</summary>
        public static HashSet<string> Ids()
        {
            var committed = new HashSet<string>();
            foreach (PartySupportRole role in ManagedRoles)
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                if (holder != null)
                {
                    committed.Add(holder.StringId);
                }
            }

            return committed;
        }
    }
}
