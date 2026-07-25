using CompanionSuite.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Reads and writes vanilla party support roles on the player's party. Isolates the mapping
    /// between the suite's <see cref="PartySupportRole"/> and vanilla <see cref="PartyRole"/>.
    /// </summary>
    public static class PartyRoleGateway
    {
        public static PartyRole ToVanilla(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return PartyRole.Scout;
                case PartySupportRole.Quartermaster: return PartyRole.Quartermaster;
                case PartySupportRole.Engineer: return PartyRole.Engineer;
                case PartySupportRole.Surgeon: return PartyRole.Surgeon;
                default: return PartyRole.None;
            }
        }

        /// <summary>Hero currently holding the role in the player's party, or null.</summary>
        public static Hero GetHolder(PartySupportRole role)
        {
            MobileParty party = MobileParty.MainParty;
            return party?.GetRoleHolder(ToVanilla(role));
        }

        /// <summary>
        /// Assign a hero to a role. Returns false when nothing changed (already the holder, or no party).
        /// </summary>
        public static bool Assign(PartySupportRole role, Hero hero)
        {
            MobileParty party = MobileParty.MainParty;
            if (party == null || hero == null)
            {
                return false;
            }

            PartyRole vanillaRole = ToVanilla(role);
            if (vanillaRole == PartyRole.None || party.GetRoleHolder(vanillaRole) == hero)
            {
                return false;
            }

            party.SetHeroPartyRole(hero, vanillaRole);
            return true;
        }

        /// <summary>
        /// How many support roles a single hero may hold, per the campaign's own model. Assigning
        /// beyond this makes the game silently drop one of the hero's existing roles.
        /// </summary>
        public static int MaxRolesPerHero()
        {
            return Campaign.Current?.Models?.ClanMemberPartyRoleModel?.MaximumPartyRoleAssignmentCount ?? 1;
        }
    }
}
