using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>Clan party leader suggestion screen: who could take a free party slot.</summary>
    public static class ClanPartiesScreen
    {
        internal static string FreeSlotSuffix()
        {
            if (SuiteServices.ClanPartyService == null)
            {
                return string.Empty;
            }

            int free = SuiteServices.ClanPartyService.FreeSlots();
            return free > 0 ? "  (" + free + " slot(s) free)" : "  (no free slots)";
        }

        /// <summary>
        /// Lists companions who could take a free party slot. Creating one is always an explicit
        /// choice - it costs gold now and wages from then on - so the confirmation says so plainly.
        /// </summary>
        internal static void OpenClanParties()
        {
            if (SuiteServices.ClanPartyService == null)
            {
                return;
            }

            SuiteLog.UiWindow("clan parties inquiry", true);
            int free = SuiteServices.ClanPartyService.FreeSlots();
            IReadOnlyList<HeroScore> suggestions = SuiteServices.ClanPartyService.Suggestions();

            var elements = new List<InquiryElement>();
            foreach (HeroScore suggestion in suggestions)
            {
                elements.Add(new InquiryElement(suggestion.HeroId,
                    RosterContext.HeroName(suggestion.HeroId) + "  -  " + suggestion.Reason, null, true,
                    "Select to send " + RosterContext.HeroName(suggestion.HeroId) + " off to lead their own party."));
            }

            string description;
            if (free <= 0)
            {
                description = "Your clan already fields as many parties as its tier allows ("
                    + SuiteServices.ClanPartyService.ActivePartyCount() + " / " + SuiteServices.ClanPartyService.PartyLimit() + ").";
            }
            else if (elements.Count == 0)
            {
                description = free + " slot(s) free, but no companion is both available and capable of "
                    + "leading. Governors and party-role holders are left where they are.";
            }
            else
            {
                description = free + " of " + SuiteServices.ClanPartyService.PartyLimit()
                    + " party slot(s) free. Pick a companion to lead one.";
            }

            var data = new MultiSelectionInquiryData(
                "Clan Parties",
                description,
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnClanPartyConfirmed,
                _ => RosterScreen.Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnClanPartyConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0 || SuiteServices.ClanPartyService == null)
            {
                RosterScreen.Open();
                return;
            }

            var heroId = selected[0].Identifier as string;
            Hero hero = RosterContext.FindManagedHero(heroId);
            if (hero == null)
            {
                RosterScreen.Open();
                return;
            }

            SuiteLog.UiClick("clan parties inquiry", "select " + hero.Name);
            InformationManager.ShowInquiry(new InquiryData(
                "Send " + hero.Name + " to lead a party?",
                hero.Name + " leaves your party and takes command of their own.\n\n"
                + "This costs gold to raise troops and adds their wages permanently. "
                + "You can disband the party later, but the spent gold is gone.",
                true,
                true,
                "Send",
                "Cancel",
                () =>
                {
                    SuiteLog.UiClick("clan party confirmation", hero.Name + " -> Send");
                    bool created = SuiteServices.ClanPartyService.CreatePartyFor(hero);
                    SuiteLog.UiResult("clan party confirmation", "send " + hero.Name, created ? "party created" : "no party created");
                    InformationManager.DisplayMessage(new InformationMessage(
                        created
                            ? "Companion Suite: " + hero.Name + " now leads their own party."
                            : "Companion Suite: could not create a party for " + hero.Name + ".",
                        created ? Colors.Green : Colors.Red));
                    RosterScreen.Open();
                },
                () =>
                {
                    SuiteLog.UiClick("clan party confirmation", hero.Name + " -> Cancel");
                    OpenClanParties();
                }));
        }
    }
}
