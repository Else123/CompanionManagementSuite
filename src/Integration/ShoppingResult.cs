using System.Collections.Generic;

namespace CompanionSuite.Integration
{
    /// <summary>Outcome of one shopping visit of a party leader (see <see cref="LeaderShoppingService.ShopNow"/>).</summary>
    public sealed class ShoppingResult
    {
        private ShoppingResult(string skipReason)
        {
            SkipReason = skipReason;
            BoughtItemIds = new List<string>();
            SoldItemIds = new List<string>();
            BoughtNames = new List<string>();
            LootNames = new List<string>();
        }

        /// <summary>Why the visit did not shop at all; null when the plan was executed (even if it bought nothing).</summary>
        public string SkipReason { get; }

        public bool Ran
        {
            get { return SkipReason == null; }
        }

        /// <summary>StringIds of the items now worn that were bought or taken from the party's loot.</summary>
        public List<string> BoughtItemIds { get; }

        /// <summary>Display names of the items bought on the market, for the player message.</summary>
        public List<string> BoughtNames { get; }

        /// <summary>Display names of the items taken from the party's own loot, for the player message.</summary>
        public List<string> LootNames { get; }

        /// <summary>StringIds of the replaced items sold back to the town.</summary>
        public List<string> SoldItemIds { get; }

        /// <summary>Gold the player's purse actually lost (negative = net gain from resale).</summary>
        public int NetCost { get; internal set; }

        /// <summary>What the leader may still spend after the visit (allowance bounded by the player's gold above the reserve).</summary>
        public int RemainingBudget { get; internal set; }

        /// <summary>Governor visit only: displaced items the town could not pay for, handed to the player's inventory (units).</summary>
        public int ItemsMovedToInventory { get; internal set; }

        /// <summary>True when the visit hit an error after it had started (gold may already have moved; see <see cref="NetCost"/>).</summary>
        public bool Failed { get; internal set; }

        /// <summary>Why execution stopped early (e.g. the player could not fund a step); null if every planned step ran.</summary>
        public string StopReason { get; internal set; }

        public static ShoppingResult Skipped(string reason)
        {
            return new ShoppingResult(reason);
        }

        public static ShoppingResult Executed()
        {
            return new ShoppingResult(null);
        }
    }
}
