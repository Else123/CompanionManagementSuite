using CompanionSuite.Core;
using Xunit;

namespace CompanionSuite.Tests
{
    public class HeroDetailRulesTests
    {
        [Fact]
        public void Confirm_does_nothing_until_armed()
        {
            var step = new TwoStepConfirm();

            Assert.False(step.IsArmed);
            Assert.False(step.Confirm());
            Assert.False(step.IsArmed);
        }

        [Fact]
        public void First_click_arms_second_click_confirms_once()
        {
            var step = new TwoStepConfirm();

            Assert.True(step.Arm());
            Assert.True(step.IsArmed);
            Assert.True(step.Confirm());
            Assert.False(step.IsArmed);
            Assert.False(step.Confirm());
        }

        [Fact]
        public void Arming_twice_changes_nothing_the_second_time()
        {
            var step = new TwoStepConfirm();

            Assert.True(step.Arm());
            Assert.False(step.Arm());
            Assert.True(step.IsArmed);
        }

        [Fact]
        public void Disarm_cancels_so_a_later_confirm_applies_nothing()
        {
            var step = new TwoStepConfirm();
            step.Arm();

            step.Disarm();

            Assert.False(step.IsArmed);
            Assert.False(step.Confirm());
        }

        [Fact]
        public void Equip_is_ready_only_for_a_hero_the_party_inventory_reaches()
        {
            Assert.Equal(EquipAvailability.Ready, HeroDetailRules.EquipOf(true));
            Assert.Equal(EquipAvailability.NotInParty, HeroDetailRules.EquipOf(false));
        }

        [Theory]
        [InlineData(false, 0, DevelopAvailability.NotManageable)]
        [InlineData(false, 3, DevelopAvailability.NotManageable)]
        [InlineData(true, 0, DevelopAvailability.NothingToDo)]
        [InlineData(true, 1, DevelopAvailability.Ready)]
        public void Develop_availability_follows_manageability_then_preview(bool canDevelop, int previewCount, DevelopAvailability expected)
        {
            Assert.Equal(expected, HeroDetailRules.DevelopOf(canDevelop, previewCount));
        }

        [Fact]
        public void Only_a_ready_hero_can_arm_the_irreversible_step()
        {
            Assert.True(HeroDetailRules.CanArm(DevelopAvailability.Ready));
            Assert.False(HeroDetailRules.CanArm(DevelopAvailability.NothingToDo));
            Assert.False(HeroDetailRules.CanArm(DevelopAvailability.NotManageable));
        }

        [Fact]
        public void Development_level_cycles_off_suggest_auto_off()
        {
            Assert.Equal(AutomationLevel.Suggest, HeroDetailRules.NextDevelopmentLevel(AutomationLevel.Off));
            Assert.Equal(AutomationLevel.Auto, HeroDetailRules.NextDevelopmentLevel(AutomationLevel.Suggest));
            Assert.Equal(AutomationLevel.Off, HeroDetailRules.NextDevelopmentLevel(AutomationLevel.Auto));
        }

        [Fact]
        public void Toggle_flips_between_auto_and_off_and_turns_suggest_on()
        {
            Assert.Equal(AutomationLevel.Off, HeroDetailRules.Toggle(AutomationLevel.Auto));
            Assert.Equal(AutomationLevel.Auto, HeroDetailRules.Toggle(AutomationLevel.Off));
            Assert.Equal(AutomationLevel.Auto, HeroDetailRules.Toggle(AutomationLevel.Suggest));
        }

        [Theory]
        [InlineData(AutomationLevel.Auto, false, DevelopmentAutoNote.AutoDisabledGlobally)]
        [InlineData(AutomationLevel.Auto, true, DevelopmentAutoNote.None)]
        [InlineData(AutomationLevel.Suggest, false, DevelopmentAutoNote.None)]
        [InlineData(AutomationLevel.Off, false, DevelopmentAutoNote.None)]
        public void Auto_note_shows_only_when_auto_is_blocked_by_the_global_switch(AutomationLevel level, bool allow, DevelopmentAutoNote expected)
        {
            Assert.Equal(expected, HeroDetailRules.NoteFor(level, allow));
        }

        [Fact]
        public void SamePreview_is_true_for_identical_lines_and_for_two_empty_previews()
        {
            Assert.True(HeroDetailRules.SamePreview(new[] { "a", "b" }, new[] { "a", "b" }));
            Assert.True(HeroDetailRules.SamePreview(new string[0], null));
        }

        [Fact]
        public void SamePreview_is_false_when_count_text_or_order_differs()
        {
            Assert.False(HeroDetailRules.SamePreview(new[] { "a" }, new[] { "a", "b" }));
            Assert.False(HeroDetailRules.SamePreview(new[] { "a", "b" }, new[] { "a", "c" }));
            Assert.False(HeroDetailRules.SamePreview(new[] { "a", "b" }, new[] { "b", "a" }));
            Assert.False(HeroDetailRules.SamePreview(new string[0], new[] { "a" }));
        }

        [Fact]
        public void Assignable_roles_exclude_the_undefined_role_and_have_no_duplicates()
        {
            // Seven roles plus the "Automatic" button fill the 4x2 role grid of the detail view.
            Assert.Equal(7, HeroDetailRules.AssignableArchetypes.Count);
            Assert.DoesNotContain(CombatArchetype.Undefined, HeroDetailRules.AssignableArchetypes);
            Assert.Equal(HeroDetailRules.AssignableArchetypes.Count, new System.Collections.Generic.HashSet<CombatArchetype>(HeroDetailRules.AssignableArchetypes).Count);
        }

        [Fact]
        public void Assignable_roles_are_in_display_order_and_cover_every_defined_role()
        {
            Assert.Equal(
                new[]
                {
                    CombatArchetype.Infantry, CombatArchetype.Bow, CombatArchetype.Crossbow, CombatArchetype.Cavalry,
                    CombatArchetype.HorseArcher, CombatArchetype.Skirmisher, CombatArchetype.MountedSkirmisher,
                },
                HeroDetailRules.AssignableArchetypes);

            foreach (CombatArchetype archetype in System.Enum.GetValues(typeof(CombatArchetype)))
            {
                if (archetype != CombatArchetype.Undefined)
                {
                    Assert.Contains(archetype, HeroDetailRules.AssignableArchetypes);
                }
            }
        }
    }
}
