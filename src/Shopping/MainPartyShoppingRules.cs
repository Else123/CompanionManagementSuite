using System;

namespace CompanionSuite.Shopping
{
    /// <summary>Why a companion in the main party does not shop in a town (D19). <see cref="None"/> = they may.</summary>
    public enum MainPartyShoppingSkip
    {
        None = 0,

        /// <summary>The allowance master switch is off.</summary>
        SwitchOff = 1,

        /// <summary>The hero's Equip level is not Auto.</summary>
        AutoEquipNotAuto = 2,

        /// <summary>The hero has no allowance account.</summary>
        NoAccount = 3,

        /// <summary>The account has self-shopping switched off.</summary>
        SelfShoppingOff = 4,

        /// <summary>Budget 0 because the allowance balance is empty (the player has gold above the reserve).</summary>
        BalanceEmpty = 5,

        /// <summary>Budget 0 because the player's gold is at or below the reserve.</summary>
        ReserveReached = 6,
    }

    /// <summary>Engine-free rules of D19 main-party shopping: who gets a default account, and why someone does not shop.</summary>
    public static class MainPartyShoppingRules
    {
        /// <summary>
        /// Whether the automation round opens the default account for a hero: master switch on, Equip Auto, no account yet,
        /// and the hero is a companion in the main party. The account itself is the "already considered" marker.
        /// </summary>
        public static bool ShouldOpenDefaultAccount(bool masterSwitchOn, bool equipIsAuto, bool hasAccount, bool isMainPartyCompanion)
        {
            return masterSwitchOn && equipIsAuto && !hasAccount && isMainPartyCompanion;
        }

        /// <summary>
        /// The first reason that stops a hero from shopping, from facts about the hero only (no budget). Order: switch,
        /// Equip level, account, self-shopping. <see cref="MainPartyShoppingSkip.None"/> when none applies.
        /// </summary>
        public static MainPartyShoppingSkip SkipForHero(bool masterSwitchOn, bool equipIsAuto, bool hasAccount, bool shopsOnOwn)
        {
            if (!masterSwitchOn)
            {
                return MainPartyShoppingSkip.SwitchOff;
            }

            if (!equipIsAuto)
            {
                return MainPartyShoppingSkip.AutoEquipNotAuto;
            }

            if (!hasAccount)
            {
                return MainPartyShoppingSkip.NoAccount;
            }

            return shopsOnOwn ? MainPartyShoppingSkip.None : MainPartyShoppingSkip.SelfShoppingOff;
        }

        /// <summary>
        /// The reason the budget is 0, or None when something may be spent. The budget is the balance (or unlimited)
        /// bounded by the player's gold above the reserve (<c>AllowanceAccount.AvailableBudget</c>). When the player's gold is
        /// at the reserve nothing could be spent even with a full balance, so that reason wins over an empty balance.
        /// </summary>
        public static MainPartyShoppingSkip SkipForBudget(bool unlimited, int balance, int playerGold, int reserve)
        {
            long spendable = Math.Max(0L, (long)Math.Max(0, playerGold) - Math.Max(0, reserve));
            if (spendable <= 0)
            {
                return MainPartyShoppingSkip.ReserveReached;
            }

            return unlimited || balance > 0 ? MainPartyShoppingSkip.None : MainPartyShoppingSkip.BalanceEmpty;
        }

        /// <summary>The first reason of <see cref="SkipForHero"/>, else of <see cref="SkipForBudget"/>, else None.</summary>
        public static MainPartyShoppingSkip SkipFor(
            bool masterSwitchOn, bool equipIsAuto, bool hasAccount, bool shopsOnOwn,
            bool unlimited, int balance, int playerGold, int reserve)
        {
            MainPartyShoppingSkip hero = SkipForHero(masterSwitchOn, equipIsAuto, hasAccount, shopsOnOwn);
            return hero != MainPartyShoppingSkip.None ? hero : SkipForBudget(unlimited, balance, playerGold, reserve);
        }

        /// <summary>
        /// Modifier factor an OFFER is rated with for a main-party companion: a bonus is ignored, a malus counts. The inventory
        /// equip pass sees items without modifiers, so a purchase must also be an improvement at the plain rating.
        /// </summary>
        public static double OfferFactor(double factor)
        {
            return Math.Min(1.0, factor);
        }

        /// <summary>
        /// Modifier factor a WORN item is rated with for a main-party companion: a bonus counts, a malus is ignored (the
        /// mirror of <see cref="OfferFactor"/>), so a swap back by the equip pass cannot make the next purchase look new.
        /// </summary>
        public static double WornFactor(double factor)
        {
            return Math.Max(1.0, factor);
        }

        /// <summary>
        /// Stable log text of a reason (no numbers, no names, so the skip dedupe works). Null for None. View C maps the
        /// enum to its own localized note.
        /// </summary>
        public static string Text(MainPartyShoppingSkip skip)
        {
            switch (skip)
            {
                case MainPartyShoppingSkip.SwitchOff: return "allowance disabled";
                case MainPartyShoppingSkip.AutoEquipNotAuto: return "auto-equip is not Auto";
                case MainPartyShoppingSkip.NoAccount: return "no allowance account";
                case MainPartyShoppingSkip.SelfShoppingOff: return "shopping on own is off";
                case MainPartyShoppingSkip.BalanceEmpty: return "allowance balance is empty";
                case MainPartyShoppingSkip.ReserveReached: return "player gold is at the reserve";
                default: return null;
            }
        }
    }
}
