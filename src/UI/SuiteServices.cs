using CompanionSuite.Integration;
using CompanionSuite.PartyRoles;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Holds the service instances the roster screens call into. Wired up once during module init.
    /// </summary>
    public static class SuiteServices
    {
        /// <summary>Set during module init; equips heroes on demand from the roster UI.</summary>
        public static AutoEquipService EquipService { get; set; }

        /// <summary>Set during module init; assigns party support roles from the roster UI.</summary>
        public static PartyRoleService RoleService { get; set; }

        /// <summary>Set during module init; spends development points from the roster UI.</summary>
        public static DevelopmentService DevelopmentService { get; set; }

        /// <summary>Set during module init; assigns governors from the roster UI.</summary>
        public static GovernorService GovernorService { get; set; }

        /// <summary>Set during module init; suggests clan party leaders from the roster UI.</summary>
        public static ClanPartyService ClanPartyService { get; set; }
    }
}
