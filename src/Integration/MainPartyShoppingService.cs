using System;
using System.Collections.Generic;
using System.Linq;
using CompanionSuite.Allowance;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Persistence;
using CompanionSuite.Shopping;
using CompanionSuite.UI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CompanionSuite.Integration
{
    /// <summary>
    /// D19: what the companions in the main party do when the player enters a town. First every taking-part companion
    /// takes better pieces from the party inventory (the existing equip path, trigger "town"), then each one shops from
    /// their own allowance (<see cref="LeaderShoppingService.ShopAsMainPartyMember"/>). All inventory steps run before the
    /// first purchase, so a piece one companion hands back can still serve the next one. One decision line and at most
    /// one chat line per visit.
    /// </summary>
    public sealed class MainPartyShoppingService
    {
        private readonly CompanionSuiteBehavior _profiles;
        private readonly AutoEquipService _equip;
        private readonly LeaderShoppingService _shopping;
        private readonly AllowanceService _allowance;

        public MainPartyShoppingService(
            CompanionSuiteBehavior profiles,
            AutoEquipService equip,
            LeaderShoppingService shopping,
            AllowanceService allowance)
        {
            _profiles = profiles;
            _equip = equip;
            _shopping = shopping;
            _allowance = allowance;
        }

        /// <summary>
        /// One town visit of the main party. Deterministic for a given game state; the settlement-entered hook calls it and
        /// the in-game test rig can call it directly. Never throws: a fault of one hero is logged and the others go on.
        /// </summary>
        public MainPartyVisitResult RunTownVisit(Settlement town)
        {
            var visit = new MainPartyVisitResult(town != null && town.Name != null ? town.Name.ToString() : string.Empty);
            try
            {
                string refusal = VisitRefusal(town);
                if (refusal != null)
                {
                    visit.SkipReason = refusal;
                    SuiteLog.Skip("town-visit", "main party", refusal);
                    return visit;
                }

                RunVisit(town, visit);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("main party town visit", ex);
                SuiteLog.Count("town-visit", ProofOutcome.Failed);
            }

            return visit;
        }

        private void RunVisit(Settlement town, MainPartyVisitResult visit)
        {
            // Snapshot first: nobody joins or leaves the roster while the visit runs.
            var taking = new List<Hero>();
            foreach (Hero hero in new List<Hero>(_profiles.ManagedHeroes()))
            {
                if (!HeroEligibility.IsMainPartyCompanion(hero))
                {
                    continue;
                }

                var entry = new MainPartyHeroResult(hero.StringId, hero.Name.ToString());
                visit.Heroes.Add(entry);
                string reason = ParticipationSkip(hero);
                if (reason != null)
                {
                    entry.SkipReason = reason;
                    SuiteLog.Skip("shopping", entry.HeroName, reason);
                    continue;
                }

                taking.Add(hero);
            }

            // Step 1: the inventory, for everybody, before any purchase.
            Dictionary<Hero, int> equipped = null;
            try
            {
                equipped = _equip.EquipForTownVisit(taking);
            }
            catch (Exception ex)
            {
                SuiteLog.Error("town visit inventory step", ex);
                SuiteLog.Count("equip", ProofOutcome.Failed);
            }

            foreach (Hero hero in taking)
            {
                int slots;
                if (equipped != null && equipped.TryGetValue(hero, out slots))
                {
                    HeroEntry(visit, hero).InventorySlots = slots;
                }
            }

            // Step 2: each one shops; a fault stops that hero only.
            foreach (Hero hero in taking)
            {
                MainPartyHeroResult entry = HeroEntry(visit, hero);
                try
                {
                    ShoppingResult result = _shopping.ShopAsMainPartyMember(hero, town);
                    if (result == null || !result.Ran)
                    {
                        entry.SkipReason = result != null ? result.SkipReason : "no result";
                        continue;
                    }

                    entry.BoughtItemIds.AddRange(result.BoughtItemIds);
                    entry.BoughtNames.AddRange(result.BoughtNames);
                    entry.SoldItemIds.AddRange(result.SoldItemIds);
                    entry.NetCost = result.NetCost;
                    entry.ItemsMovedToInventory = result.ItemsMovedToInventory;
                    entry.ShoppingError = result.Failed;
                }
                catch (Exception ex)
                {
                    entry.Failed = true;
                    SuiteLog.Error("main party shopping " + entry.HeroName, ex);
                    SuiteLog.Count("shopping", ProofOutcome.Failed);
                }
            }

            MainPartyVisitLine line = MainPartyVisitSummary.Build(visit);
            visit.ChatShown = PlayerMessages.MainPartyVisit(visit.TownName, line, AllowanceSettings.Current.ShowMessages);
            LogVisit(visit, taking.Count);
        }

        private static MainPartyHeroResult HeroEntry(MainPartyVisitResult visit, Hero hero)
        {
            return visit.Heroes.Find(h => h.HeroId == hero.StringId);
        }

        /// <summary>Why the whole visit does not run (null = it runs). Stable text: it goes into the skip line.</summary>
        private static string VisitRefusal(Settlement town)
        {
            if (!AllowanceSettings.Current.Enabled)
            {
                return "allowance disabled";
            }

            if (town == null || !town.IsTown || town.Town == null)
            {
                return "not a town";
            }

            var party = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
            if (party == null || party.CurrentSettlement != town)
            {
                return "main party is not in the town";
            }

            if (FactionManager.IsAtWarAgainstFaction(party.MapFaction, town.MapFaction))
            {
                return "at war with the town";
            }

            if (town.IsUnderSiege)
            {
                return "town under siege";
            }

            if (party.MapEvent != null)
            {
                return "main party is in a battle";
            }

            return Hero.MainHero != null && Hero.MainHero.IsPrisoner ? "player is a prisoner" : null;
        }

        /// <summary>
        /// The hero-level reason (switch, Equip level, account, self-shopping) that keeps a companion out of the visit;
        /// null when they take part. The budget is not checked here: a hero without budget still takes better gear from the
        /// inventory, and the shopping step ends before the market is read.
        /// </summary>
        private string ParticipationSkip(Hero hero)
        {
            AllowanceAccount account;
            bool hasAccount = _allowance.TryGetAccount(hero, out account);
            MainPartyShoppingSkip reason = MainPartyShoppingRules.SkipForHero(
                AllowanceSettings.Current.Enabled,
                _profiles.GetProfile(hero).EquipAutomation == AutomationLevel.Auto,
                hasAccount,
                hasAccount && account.ShopsOnOwn);
            return MainPartyShoppingRules.Text(reason);
        }

        private static void LogVisit(MainPartyVisitResult visit, int takingPart)
        {
            if (takingPart == 0)
            {
                SuiteLog.Skip("town-visit", "main party", "no companion takes part");
                return;
            }

            int bought = visit.TotalBought;
            int slots = visit.TotalInventorySlots;
            int moved = visit.TotalMovedToInventory;
            int sold = visit.Heroes.Sum(h => h.SoldItemIds.Count);
            int errorGold = visit.Heroes.Where(h => h.ShoppingError).Sum(h => h.NetCost);
            bool errorWithGold = visit.Heroes.Any(h => h.ShoppingError && h.NetCost != 0);
            bool errored = visit.Heroes.Any(h => h.ShoppingError || h.Failed);
            if (bought > 0 || sold > 0 || slots > 0 || moved > 0 || errorWithGold)
            {
                string after = bought + " item(s) bought, " + slots + " inventory slot(s), chat line " + (visit.ChatShown ? "shown" : "not shown");
                if (moved > 0)
                {
                    after += ", " + moved + " item(s) moved to the inventory";
                }

                if (errorWithGold)
                {
                    after += ", error after " + errorGold + " gold net";
                }

                SuiteLog.Decision("town-visit", visit.TownName,
                    takingPart + " companion(s) took part", after, null, "net cost " + visit.NetCost);
                SuiteLog.Count("town-visit", errored ? ProofOutcome.Failed : ProofOutcome.Changed);
            }
            else
            {
                SuiteLog.Decision("town-visit", visit.TownName,
                    takingPart + " companion(s) took part", "nothing changed", null, null);
                SuiteLog.Count("town-visit", errored ? ProofOutcome.Failed : ProofOutcome.Skipped);
            }
        }
    }
}
