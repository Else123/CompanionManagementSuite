using System.Collections.Generic;
using CompanionSuite.Assignments;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>Owned-settlement governor review-and-assign screen.</summary>
    public static class GovernorsScreen
    {
        private const string ApplyGovernorsId = "__apply_governors__";

        /// <summary>
        /// Shows each owned settlement with its governor and the suite's pick. Applying is explicit:
        /// a new governor has to travel there, so this never happens as a side effect.
        /// </summary>
        internal static void OpenGovernors()
        {
            if (SuiteServices.GovernorService == null)
            {
                return;
            }

            SuiteLog.UiWindow("governors inquiry", true);
            var recommended = new Dictionary<string, GovernorAssignment>();
            foreach (GovernorAssignment assignment in SuiteServices.GovernorService.Recommend())
            {
                recommended[assignment.SettlementId] = assignment;
            }

            var elements = new List<InquiryElement>
            {
                new InquiryElement(ApplyGovernorsId, "> Assign best-suited governors now", null, true,
                    "Sends the proposed heroes to govern. They leave your party and travel there."),
            };

            IReadOnlyList<Settlement> settlements = SuiteServices.GovernorService.OwnedSettlements();
            foreach (Settlement settlement in settlements)
            {
                Hero holder = SuiteServices.GovernorService.CurrentGovernor(settlement);
                string current = holder != null ? holder.Name.ToString() : "nobody";
                recommended.TryGetValue(settlement.StringId, out GovernorAssignment pick);

                string title = settlement.Name + ": " + current;
                string hint;
                if (pick == null)
                {
                    hint = "No suitable hero found.";
                }
                else if (holder != null && holder.StringId == pick.HeroId)
                {
                    hint = "Best fit already assigned (" + pick.Reason + ").";
                }
                else
                {
                    hint = "Suggested: " + RosterContext.HeroName(pick.HeroId) + " (" + pick.Reason + ").";
                    title += "   -> " + RosterContext.HeroName(pick.HeroId);
                }

                elements.Add(new InquiryElement(settlement.StringId, title, null, false, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Governors",
                settlements.Count > 0
                    ? "Arrows mark a better-suited hero for that settlement."
                    : "Your clan owns no settlements yet.",
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnGovernorsConfirmed,
                _ => RosterScreen.Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnGovernorsConfirmed(List<InquiryElement> selected)
        {
            if (selected != null && selected.Count > 0 && Equals(selected[0].Identifier, ApplyGovernorsId))
            {
                SuiteLog.UiClick("governors inquiry", "assign best-suited governors now");
                int changed = SuiteServices.GovernorService != null ? SuiteServices.GovernorService.ApplyRecommendation() : 0;
                SuiteLog.UiResult("governors inquiry", "assign best-suited governors now", changed + " governor(s) changed");
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: reassigned " + changed + " governor(s)."
                        : "Companion Suite: governors already optimal.",
                    Colors.Green));
            }

            OpenGovernors();
        }
    }
}
