using System.Collections.Generic;

namespace CompanionSuite.Core
{
    /// <summary>
    /// How many managed companions have the equip and party-role automation on (Auto) - the numbers of the
    /// one chat line shown when a session starts. Engine-free.
    /// </summary>
    public readonly struct SessionStartCounts
    {
        public SessionStartCounts(int total, int equipOn, int rolesOn)
        {
            Total = total;
            EquipOn = equipOn;
            RolesOn = rolesOn;
        }

        public int Total { get; }

        public int EquipOn { get; }

        public int RolesOn { get; }

        /// <summary>The line is only worth showing when there is at least one managed companion.</summary>
        public bool ShowLine => Total > 0;

        public static SessionStartCounts From(IEnumerable<CompanionProfile> profiles)
        {
            int total = 0;
            int equip = 0;
            int roles = 0;
            if (profiles != null)
            {
                foreach (CompanionProfile profile in profiles)
                {
                    if (profile == null)
                    {
                        continue;
                    }

                    total++;
                    if (profile.EquipAutomation == AutomationLevel.Auto)
                    {
                        equip++;
                    }

                    if (profile.PartyRoleAutomation == AutomationLevel.Auto)
                    {
                        roles++;
                    }
                }
            }

            return new SessionStartCounts(total, equip, roles);
        }
    }
}
