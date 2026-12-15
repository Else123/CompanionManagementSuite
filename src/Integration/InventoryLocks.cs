using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// Item ids the player locked in the inventory UI. Locked gear is never moved by any automatic path
    /// (inventory pass, away pass, leader loot), so a deliberate manual choice always survives.
    /// </summary>
    public static class InventoryLocks
    {
        public static HashSet<string> Ids()
        {
            var locked = new HashSet<string>();
            IViewDataTracker tracker = Campaign.Current?.GetCampaignBehavior<IViewDataTracker>();
            if (tracker == null)
            {
                return locked;
            }

            foreach (string id in tracker.GetInventoryLocks() ?? Enumerable.Empty<string>())
            {
                locked.Add(id);
            }

            return locked;
        }
    }
}
