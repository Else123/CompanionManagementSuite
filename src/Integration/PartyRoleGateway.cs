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

            // Vanilla can refuse or reroute an assignment (role cap, hero not eligible), so report
            // what actually happened rather than assuming the call took effect.
            return party.GetRoleHolder(vanillaRole) == hero;
        }

        /// <summary>
        /// Party roles the hero holds that the suite does not manage - the War Sails first mate and
        /// navigator. They consume vanilla's per-hero role cap, so the advisor has to know about them
        /// or it will push a hero over the cap and have one of these silently dropped.
        /// </summary>
        public static int UnmanagedRolesHeldBy(Hero hero)
        {
            MobileParty party = MobileParty.MainParty;
            if (party == null || hero == null)
            {
                return 0;
            }

            int held = 0;
            if (party.GetRoleHolder(PartyRole.FirstMate) == hero)
            {
                held++;
            }

            if (party.GetRoleHolder(PartyRole.Navigator) == hero)
            {
                held++;
            }

            return held;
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
