using CompanionSuite.Development;
using CompanionSuite.Diagnostics;
using CompanionSuite.Integration;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;

namespace CompanionSuite.Config
{
    /// <summary>
    /// Global settings surface. MCM owns the values; <see cref="Apply"/> bridges them into the plain
    /// settings objects the logic reads, so no game logic depends on MCM being installed.
    /// </summary>
    public sealed class CompanionSuiteMcmSettings : AttributeGlobalSettings<CompanionSuiteMcmSettings>
    {
        private const string DevelopmentGroup = "1. Development";
        private const string PerksGroup = "2. Perk excellence";
        private const string DiagnosticsGroup = "3. Diagnostics";

        public override string Id => "CompanionManagementSuite_v1";

        public override string DisplayName => "Companion Management Suite";

        public override string FolderName => "CompanionManagementSuite";

        public override string FormatType => "json2";

        // --- 1. Development --------------------------------------------------

        [SettingPropertyBool("Allow irreversible automation", Order = 0, RequireRestart = false,
            HintText = "Master switch. While off, heroes set to Auto are still only previewed - spent points "
                       + "and granted perks cannot be undone in a save, so this stays off until you decide otherwise.")]
        [SettingPropertyGroup(DevelopmentGroup, GroupOrder = 0)]
        public bool AllowIrreversibleAutomation { get; set; }

        [SettingPropertyBool("Spend focus points", Order = 1, RequireRestart = false,
            HintText = "Invest unspent focus points along the hero's combat role priorities.")]
        [SettingPropertyGroup(DevelopmentGroup, GroupOrder = 0)]
        public bool SpendFocusPoints { get; set; } = true;

        [SettingPropertyBool("Spend attribute points", Order = 2, RequireRestart = false,
            HintText = "Invest unspent attribute points into the attribute governing the hero's primary skill.")]
        [SettingPropertyGroup(DevelopmentGroup, GroupOrder = 0)]
        public bool SpendAttributePoints { get; set; } = true;

        [SettingPropertyInteger("Focus cap per skill", 1, 5, "0", Order = 3, RequireRestart = false,
            HintText = "How far a single skill is topped up before investment moves to the next priority.")]
        [SettingPropertyGroup(DevelopmentGroup, GroupOrder = 0)]
        public int FocusCapPerSkill { get; set; } = 5;

        // --- 2. Perk excellence ----------------------------------------------

        [SettingPropertyBool("Enable perk excellence", Order = 0, RequireRestart = false,
            HintText = "Grants the perk a hero gave up at a milestone once their skill has clearly outgrown it, "
                       + "instead of forcing the choice to stand forever.")]
        [SettingPropertyGroup(PerksGroup, GroupOrder = 1)]
        public bool PerkExcellenceEnabled { get; set; } = true;

        [SettingPropertyInteger("Skill offset", 0, 200, "0", Order = 1, RequireRestart = false,
            HintText = "How far past the milestone the skill must be. With 50, the perk pair at skill 50 "
                       + "completes at 100. Lower is more generous; 0 grants both at the milestone itself.")]
        [SettingPropertyGroup(PerksGroup, GroupOrder = 1)]
        public int PerkExcellenceSkillOffset { get; set; } = PerkExcellenceRule.DefaultSkillOffset;

        [SettingPropertyBool("Exclude Doctor's Oath", Order = 2, RequireRestart = false,
            HintText = "Doctor's Oath turns enemy casualties into prisoners, so granting it retroactively changes "
                       + "how battles resolve rather than just strengthening a hero. Turn this off to let the rule "
                       + "grant it like any other perk.")]
        [SettingPropertyGroup(PerksGroup, GroupOrder = 1)]
        public bool ExcludeDoctorsOath { get; set; } = true;

        // --- 3. Diagnostics --------------------------------------------------

        [SettingPropertyBool("Verbose log", Order = 0, RequireRestart = false,
            HintText = "Writes the full candidate tables and skipped alternatives to the session log. On by "
                       + "default while the suite is being play-tested.")]
        [SettingPropertyGroup(DiagnosticsGroup, GroupOrder = 2)]
        public bool VerboseLog { get; set; } = true;

        /// <summary>
        /// Push the current values into the plain settings objects. Called on load and whenever a
        /// setting changes, so the logic never reads MCM types directly.
        /// </summary>
        public void Apply()
        {
            DevelopmentSettings settings = DevelopmentSettings.Current;
            settings.PerkExcellenceEnabled = PerkExcellenceEnabled;
            settings.PerkExcellenceSkillOffset = PerkExcellenceSkillOffset;
            settings.SpendFocusPoints = SpendFocusPoints;
            settings.SpendAttributePoints = SpendAttributePoints;
            settings.FocusCapPerSkill = FocusCapPerSkill;

            if (ExcludeDoctorsOath)
            {
                settings.ExcludedPerkIds.Add(DevelopmentSettings.DoctorsOathPerkId);
            }
            else
            {
                settings.ExcludedPerkIds.Remove(DevelopmentSettings.DoctorsOathPerkId);
            }

            DevelopmentService.AllowIrreversibleAutomation = AllowIrreversibleAutomation;
            SuiteLog.Verbose = VerboseLog;
        }
    }
}
