using System.Collections.Generic;
using System.Linq;

namespace CompanionSuite.Shopping
{
    /// <summary>What one main-party companion got during a town visit (D19). Plain data so rigs and tests can assert on it.</summary>
    public sealed class MainPartyHeroResult
    {
        public MainPartyHeroResult(string heroId, string heroName)
        {
            HeroId = heroId ?? string.Empty;
            HeroName = heroName ?? string.Empty;
            BoughtNames = new List<string>();
            BoughtItemIds = new List<string>();
            SoldItemIds = new List<string>();
        }

        public string HeroId { get; }

        public string HeroName { get; }

        /// <summary>Display names of what the hero now wears and bought on the market.</summary>
        public List<string> BoughtNames { get; }

        /// <summary>StringIds of the items now worn that were bought.</summary>
        public List<string> BoughtItemIds { get; }

        /// <summary>StringIds of the replaced items sold back to the town.</summary>
        public List<string> SoldItemIds { get; }

        /// <summary>Equipment slots the hero changed from the party inventory (the inventory step, before any purchase).</summary>
        public int InventorySlots { get; set; }

        /// <summary>Gold the player's purse lost for this hero (negative = net gain from resale).</summary>
        public int NetCost { get; set; }

        /// <summary>Replaced items the town could not pay for, handed to the party inventory (units).</summary>
        public int ItemsMovedToInventory { get; set; }

        /// <summary>True when the shopping step hit an error after it had started (the net cost is what was really paid).</summary>
        public bool ShoppingError { get; set; }

        /// <summary>Stable reason why the hero did not shop (or did not take part); null when the shopping step ran.</summary>
        public string SkipReason { get; set; }

        /// <summary>True when the hero's shopping or inventory step threw (logged; the other heroes went on).</summary>
        public bool Failed { get; set; }

        public bool Changed
        {
            get
            {
                return BoughtItemIds.Count > 0 || SoldItemIds.Count > 0 || InventorySlots > 0
                    || ItemsMovedToInventory > 0 || (ShoppingError && NetCost != 0);
            }
        }
    }

    /// <summary>Outcome of one main-party town visit (see <c>MainPartyShoppingService.RunTownVisit</c>).</summary>
    public sealed class MainPartyVisitResult
    {
        public MainPartyVisitResult(string townName)
        {
            TownName = townName ?? string.Empty;
            Heroes = new List<MainPartyHeroResult>();
        }

        public string TownName { get; }

        /// <summary>One entry per managed main-party companion looked at, in the order they were handled.</summary>
        public List<MainPartyHeroResult> Heroes { get; }

        /// <summary>True when the visit was refused as a whole (war, siege, ...); the reason is in <see cref="SkipReason"/>.</summary>
        public string SkipReason { get; set; }

        /// <summary>Whether the visit's one chat line was shown.</summary>
        public bool ChatShown { get; set; }

        /// <summary>Gold the player's purse lost over all heroes (negative = net gain).</summary>
        public int NetCost
        {
            get { return Heroes.Sum(h => h.NetCost); }
        }

        public int TotalInventorySlots
        {
            get { return Heroes.Sum(h => h.InventorySlots); }
        }

        public int TotalMovedToInventory
        {
            get { return Heroes.Sum(h => h.ItemsMovedToInventory); }
        }

        public int TotalBought
        {
            get { return Heroes.Sum(h => h.BoughtItemIds.Count); }
        }
    }

    /// <summary>Which chat line a visit gets.</summary>
    public enum MainPartyLineKind
    {
        /// <summary>Nothing changed: no line.</summary>
        None = 0,

        /// <summary>At least one hero bought something (inventory changes are appended).</summary>
        Shopped = 1,

        /// <summary>Only inventory changes.</summary>
        InventoryOnly = 2,

        /// <summary>Nobody bought or changed slots, but items went to the inventory or an error booked gold.</summary>
        EventsOnly = 3,
    }

    /// <summary>The data of the visit's one chat line, without any localized text.</summary>
    public sealed class MainPartyVisitLine
    {
        public MainPartyLineKind Kind { get; set; }

        /// <summary>Gold the player's purse lost over the visit (negative = ahead).</summary>
        public int NetCost { get; set; }

        /// <summary>"Ana (Fine Helmet, Boots), Bor (Sword)" - heroes that bought, with what they bought.</summary>
        public string Shoppers { get; set; } = string.Empty;

        /// <summary>Replaced items the town could not pay for that went to the party inventory (units, 0 = none).</summary>
        public int MovedToInventory { get; set; }

        /// <summary>True when at least one shopping step ended in an error after gold had moved (even if the heroes' costs cancel out).</summary>
        public bool ErrorWithGold { get; set; }

        /// <summary>Gold the player's purse lost in such errors (sum of the positive costs only; 0 = nothing to print, a gain gets no amount).</summary>
        public int ErrorNetCost { get; set; }

        /// <summary>Heroes that changed slots from the inventory with their slot count (always &gt; 0).</summary>
        public List<KeyValuePair<string, int>> InventoryEntries { get; } = new List<KeyValuePair<string, int>>();
    }

    /// <summary>Builds the data of the visit's one chat line. Counts what is shown: nothing changed = <see cref="MainPartyLineKind.None"/>.</summary>
    public static class MainPartyVisitSummary
    {
        public static MainPartyVisitLine Build(MainPartyVisitResult visit)
        {
            var line = new MainPartyVisitLine();
            if (visit == null)
            {
                return line;
            }

            var shoppers = new List<string>();
            foreach (MainPartyHeroResult hero in visit.Heroes)
            {
                if (hero.BoughtItemIds.Count > 0)
                {
                    string items = hero.BoughtNames.Count > 0 ? string.Join(", ", hero.BoughtNames) : hero.BoughtItemIds.Count.ToString();
                    shoppers.Add(hero.HeroName + " (" + items + ")");
                }

                if (hero.InventorySlots > 0)
                {
                    line.InventoryEntries.Add(new KeyValuePair<string, int>(hero.HeroName, hero.InventorySlots));
                }
            }

            line.Shoppers = string.Join(", ", shoppers);
            line.NetCost = visit.NetCost;
            line.MovedToInventory = visit.TotalMovedToInventory;
            line.ErrorWithGold = visit.Heroes.Any(h => h.ShoppingError && h.NetCost != 0);
            line.ErrorNetCost = visit.Heroes.Where(h => h.ShoppingError && h.NetCost > 0).Sum(h => h.NetCost);
            bool events = line.MovedToInventory > 0 || line.ErrorWithGold;
            line.Kind = shoppers.Count > 0
                ? MainPartyLineKind.Shopped
                : line.InventoryEntries.Count > 0
                    ? MainPartyLineKind.InventoryOnly
                    : events ? MainPartyLineKind.EventsOnly : MainPartyLineKind.None;
            return line;
        }
    }
}
