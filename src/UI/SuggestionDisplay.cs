using CompanionSuite.Integration;
using CompanionSuite.Suitability;
using TaleWorlds.Localization;

namespace CompanionSuite.UI
{
    /// <summary>
    /// Localized player text for an <see cref="ArchetypeSuggestion"/>. The advisor's English
    /// <see cref="ArchetypeSuggestion.Reason"/> stays for the log only.
    /// </summary>
    public static class SuggestionDisplay
    {
        public static string Text(ArchetypeSuggestion suggestion)
        {
            string role = ArchetypeDisplay.Label(suggestion.Archetype);
            if (suggestion.SkillId == null)
            {
                return new TextObject("{=CMS_Detail_SuggestedNone}Suggested: nothing yet - no weapon skills").ToString();
            }

            if (suggestion.Kept)
            {
                return new TextObject("{=CMS_Detail_SuggestedKept}Suggested: {ROLE} - kept, because no other role is clearly better")
                    .SetTextVariable("ROLE", role).ToString();
            }

            string template = suggestion.Mounted
                ? "{=CMS_Detail_SuggestedMounted}Suggested: {ROLE} - best skill {SKILL} {VALUE}, strong rider"
                : "{=CMS_Detail_Suggested}Suggested: {ROLE} - best skill {SKILL} {VALUE}";
            return new TextObject(template)
                .SetTextVariable("ROLE", role)
                .SetTextVariable("SKILL", SkillNames.Localized(suggestion.SkillId))
                .SetTextVariable("VALUE", suggestion.SkillValue).ToString();
        }
    }
}
