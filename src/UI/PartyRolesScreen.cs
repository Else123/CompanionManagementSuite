using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using CompanionSuite.PartyRoles;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>Party support roles (scout, quartermaster, engineer, surgeon) review-and-assign screen.</summary>
    public static class PartyRolesScreen
    {
        private const string ApplyPartyRolesId = "__apply_party_roles__";
        private const string ToggleAutoRolesId = "__toggle_auto_roles__";

        /// <summary>
        /// Shows who currently holds each party support role next to who the suite would pick, so the
        /// player can see the difference before applying it.
        /// </summary>
        internal static void OpenPartyRoles()
        {
            CompanionSuiteBehavior behavior = RosterContext.Behavior();
            if (behavior == null || SuiteServices.RoleService == null)
            {
                return;
            }

            var recommended = new Dictionary<PartySupportRole, RoleAssignment>();
            foreach (RoleAssignment assignment in SuiteServices.RoleService.Recommend())
            {
                recommended[assignment.Role] = assignment;
            }

            SuiteLog.UiWindow("party roles inquiry", true);
            bool autoOn = AnyRoleAutomationOn(behavior);
            var elements = new List<InquiryElement>
            {
                new InquiryElement(ApplyPartyRolesId, "> Assign best-suited heroes now", null, true,
                    "Applies the suggested holder for every party role."),
                new InquiryElement(ToggleAutoRolesId,
                    autoOn ? "> Automatic role assignment: ON" : "> Automatic role assignment: OFF", null, true,
                    "When on, roles are reassigned automatically as your companions' skills grow."),
            };

            foreach (PartySupportRole role in AllSupportRoles())
            {
                Hero holder = PartyRoleGateway.GetHolder(role);
                string current = holder != null ? holder.Name.ToString() : "nobody";
                recommended.TryGetValue(role, out RoleAssignment pick);

                string title = RoleLabel(role) + ": " + current;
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

                elements.Add(new InquiryElement(role, title, null, false, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Party Roles",
                "Scout, quartermaster, engineer and surgeon. Arrows mark a better-suited hero.",
                elements,
                true,
                0,
                1,
                "Select",
                "Back",
                OnPartyRolesConfirmed,
                _ => RosterScreen.Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnPartyRolesConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0)
            {
                OpenPartyRoles();
                return;
            }

            object identifier = selected[0].Identifier;
            if (Equals(identifier, ApplyPartyRolesId))
            {
                SuiteLog.UiClick("party roles inquiry", "assign best-suited heroes now");
                int changed = SuiteServices.RoleService != null ? SuiteServices.RoleService.ApplyRecommendation() : 0;
                SuiteLog.UiResult("party roles inquiry", "assign best-suited heroes now", changed + " role(s) reassigned");
                InformationManager.DisplayMessage(new InformationMessage(
                    changed > 0
                        ? "Companion Suite: reassigned " + changed + " party role(s)."
                        : "Companion Suite: party roles already optimal.",
                    Colors.Green));
            }
            else if (Equals(identifier, ToggleAutoRolesId))
            {
                SuiteLog.UiClick("party roles inquiry", "automatic role assignment toggle");
                ToggleRoleAutomation();
            }

            OpenPartyRoles();
        }

        /// <summary>
        /// Party roles are a party-wide concern, so the automation switch is flipped for every managed
        /// hero at once rather than pretending it is a per-hero setting.
        /// </summary>
        private static void ToggleRoleAutomation()
        {
            CompanionSuiteBehavior behavior = RosterContext.Behavior();
            if (behavior == null)
            {
                return;
            }

            bool turnOn = !AnyRoleAutomationOn(behavior);
            int heroes = 0;
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                profile.PartyRoleAutomation = turnOn ? AutomationLevel.Auto : AutomationLevel.Off;
                behavior.SetProfile(hero, profile);
                heroes++;
            }

            SuiteLog.UiResult("party roles inquiry", "automatic role assignment toggle",
                (turnOn ? "Auto" : "Off") + " for " + heroes + " hero(es)");
        }

        private static bool AnyRoleAutomationOn(CompanionSuiteBehavior behavior)
        {
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                if (behavior.GetProfile(hero).PartyRoleAutomation == AutomationLevel.Auto)
                {
                    return true;
                }
            }

            return false;
        }

        private static IEnumerable<PartySupportRole> AllSupportRoles()
        {
            yield return PartySupportRole.Scout;
            yield return PartySupportRole.Quartermaster;
            yield return PartySupportRole.Engineer;
            yield return PartySupportRole.Surgeon;
        }

        private static string RoleLabel(PartySupportRole role)
        {
            switch (role)
            {
                case PartySupportRole.Scout: return "Scout";
                case PartySupportRole.Quartermaster: return "Quartermaster";
                case PartySupportRole.Engineer: return "Engineer";
                case PartySupportRole.Surgeon: return "Surgeon";
                default: return role.ToString();
            }
        }
    }
}
