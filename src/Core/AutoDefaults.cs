namespace CompanionSuite.Core
{
    /// <summary>What <see cref="AutoDefaults.Apply"/> did to a profile.</summary>
    public enum AutoDefaultsOutcome
    {
        /// <summary>The defaults were already considered earlier; nothing changed.</summary>
        AlreadyDone = 0,

        /// <summary>The player had touched the profile; it is left as is and only marked as considered.</summary>
        KeptAsIs = 1,

        /// <summary>A never-touched profile received the auto defaults.</summary>
        Applied = 2,
    }

    /// <summary>Which path considers the defaults: a genuinely new companion, or the old-save catch-up.</summary>
    public enum AutoDefaultsTrigger
    {
        /// <summary>A companion just joined the clan (<c>NewCompanionAdded</c>).</summary>
        NewCompanion = 0,

        /// <summary>Daily tick over heroes the join hook never saw (old saves, family members).</summary>
        CatchUp = 1,
    }

    /// <summary>
    /// Defaults for companions the player never configured: equip and party role run on their own,
    /// development only for a genuinely new companion and only when the global irreversible-automation switch
    /// is on - the catch-up for old saves never turns development on. Pure rules, no game
    /// dependency. "Touched" is derived from the profile itself, plus the one-time
    /// <see cref="CompanionProfile.DefaultsApplied"/> marker so a deliberate all-Off choice made
    /// after the defaults ran is never overwritten again.
    /// </summary>
    public static class AutoDefaults
    {
        /// <summary>
        /// A hero without a stored profile, or with every automation level Off, no pinned archetype and
        /// no task assignment, counts as never touched. A null profile is the "no profile" case.
        /// </summary>
        public static bool IsUntouched(CompanionProfile profile)
        {
            if (profile == null)
            {
                return true;
            }

            return profile.ArchetypeSource != ValueSource.ManualOverride
                && profile.EquipAutomation == AutomationLevel.Off
                && profile.DevelopmentAutomation == AutomationLevel.Off
                && profile.PartyRoleAutomation == AutomationLevel.Off
                && profile.TaskAutomation == AutomationLevel.Off
                && profile.TaskAssignment == TaskAssignmentKind.None;
        }

        /// <summary>
        /// Considers the defaults for a profile exactly once. A never-touched profile gets Equip and
        /// Party role Auto (the archetype stays a live suggestion), Development Auto only for
        /// <see cref="AutoDefaultsTrigger.NewCompanion"/> and only when <paramref name="allowIrreversible"/>
        /// is set (spending points cannot be undone, so an old save never gets it by surprise). Either way the profile is marked, so the caller
        /// must persist it unless the outcome is <see cref="AutoDefaultsOutcome.AlreadyDone"/>.
        /// </summary>
        public static AutoDefaultsOutcome Apply(
            CompanionProfile profile, AutoDefaultsTrigger trigger, bool allowIrreversible)
        {
            if (profile.DefaultsApplied)
            {
                return AutoDefaultsOutcome.AlreadyDone;
            }

            bool untouched = IsUntouched(profile);
            profile.DefaultsApplied = true;
            if (!untouched)
            {
                return AutoDefaultsOutcome.KeptAsIs;
            }

            profile.EquipAutomation = AutomationLevel.Auto;
            profile.PartyRoleAutomation = AutomationLevel.Auto;
            if (allowIrreversible && trigger == AutoDefaultsTrigger.NewCompanion)
            {
                profile.DevelopmentAutomation = AutomationLevel.Auto;
            }

            return AutoDefaultsOutcome.Applied;
        }
    }
}
