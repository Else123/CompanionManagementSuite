using System;
using System.Collections.Generic;
using CompanionSuite.Core;
using CompanionSuite.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Slice 0 management surface: a vanilla inquiry that lists managed companions/family with their
    /// suggested or manually-pinned combat role, and lets the player override a role or reset it to
    /// automatic. A polished in-screen badge view is a later, dedicated UI slice.
    /// </summary>
    public static class CompanionRosterInquiry
    {
        // Identifier used for the "reset to automatic" option in the per-hero editor.
        private const string ResetToAutoId = "__reset_to_auto__";

        public static void Open()
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            var elements = new List<InquiryElement>();
            foreach (Hero hero in behavior.ManagedHeroes())
            {
                CompanionProfile profile = behavior.GetProfile(hero);
                string source = profile.ArchetypeSource == ValueSource.ManualOverride ? "manual" : "auto";
                string title = hero.Name + "  -  " + ArchetypeDisplay.Label(profile.Archetype) + "  (" + source + ")";
                string hint = "Suggested: " + behavior.SuggestArchetype(hero).Reason;
                elements.Add(new InquiryElement(hero, title, null, true, hint));
            }

            var data = new MultiSelectionInquiryData(
                "Companion Roles",
                elements.Count > 0 ? "Select a companion to change its combat role." : "No companions or family members to manage yet.",
                elements,
                true,
                0,
                1,
                "Edit",
                "Close",
                OnRosterConfirmed,
                null);

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnRosterConfirmed(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0)
            {
                return;
            }

            if (selected[0].Identifier is Hero hero)
            {
                OpenRoleEditor(hero);
            }
        }

        private static void OpenRoleEditor(Hero hero)
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null)
            {
                return;
            }

            var elements = new List<InquiryElement>
            {
                new InquiryElement(ResetToAutoId, "Automatic (use suggestion)", null, true,
                    "Suggested: " + behavior.SuggestArchetype(hero).Reason),
            };
            foreach (CombatArchetype archetype in AssignableArchetypes())
            {
                elements.Add(new InquiryElement(archetype, ArchetypeDisplay.Label(archetype), null, true, null));
            }

            var data = new MultiSelectionInquiryData(
                "Role: " + hero.Name,
                "Pick a combat role for this companion, or choose Automatic to follow the suggestion.",
                elements,
                true,
                1,
                1,
                "Set",
                "Back",
                selected => OnRoleChosen(hero, selected),
                _ => Open());

            MBInformationManager.ShowMultiSelectionInquiry(data);
        }

        private static void OnRoleChosen(Hero hero, List<InquiryElement> selected)
        {
            CompanionSuiteBehavior behavior = Campaign.Current?.GetCampaignBehavior<CompanionSuiteBehavior>();
            if (behavior == null || selected == null || selected.Count == 0)
            {
                return;
            }

            CompanionProfile profile = behavior.GetProfile(hero);
            object identifier = selected[0].Identifier;
            if (identifier is CombatArchetype archetype)
            {
                profile.SetManualArchetype(archetype);
            }
            else
            {
                // Reset to automatic: drop the pin and re-apply the current suggestion immediately.
                profile.ResetArchetypeToAuto();
                profile.ApplySuggestedArchetype(behavior.SuggestArchetype(hero).Archetype);
            }

            behavior.SetProfile(hero, profile);
            Open();
        }

        private static IEnumerable<CombatArchetype> AssignableArchetypes()
        {
            yield return CombatArchetype.Infantry;
            yield return CombatArchetype.Bow;
            yield return CombatArchetype.Crossbow;
            yield return CombatArchetype.Cavalry;
            yield return CombatArchetype.HorseArcher;
            yield return CombatArchetype.Skirmisher;
        }
    }
}
