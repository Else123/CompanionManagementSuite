using System.Collections.Generic;

namespace CompanionSuite.Core
{
    /// <summary>Whether "Equip now" can reach the hero (the party inventory only serves the main party).</summary>
    public enum EquipAvailability
    {
        Ready = 0,
        NotInParty = 1,
    }

    /// <summary>What the "Develop now" button may do for a hero.</summary>
    public enum DevelopAvailability
    {
        /// <summary>The suite never develops this hero (the player's own character).</summary>
        NotManageable = 0,

        /// <summary>Manageable, but no unspent points and no perks are due.</summary>
        NothingToDo = 1,

        /// <summary>There is something to apply: the button may arm.</summary>
        Ready = 2,
    }

    /// <summary>A note shown next to the development automation level.</summary>
    public enum DevelopmentAutoNote
    {
        None = 0,

        /// <summary>Level is Auto, but the global "Allow irreversible automation" switch is off: nothing is spent automatically.</summary>
        AutoDisabledGlobally = 1,
    }

    /// <summary>
    /// Two-step confirmation for an irreversible action in a detail view: the first click arms, the second confirms,
    /// cancel (or leaving the view) disarms. Engine-free so the sequence is unit-tested.
    /// </summary>
    public sealed class TwoStepConfirm
    {
        public bool IsArmed { get; private set; }

        /// <summary>First click. Returns true when the state changed to armed; false when it already was.</summary>
        public bool Arm()
        {
            if (IsArmed)
            {
                return false;
            }

            IsArmed = true;
            return true;
        }

        /// <summary>Second click. Returns true (and disarms) only when armed: the caller applies the action then.</summary>
        public bool Confirm()
        {
            if (!IsArmed)
            {
                return false;
            }

            IsArmed = false;
            return true;
        }

        /// <summary>Cancel, or any navigation away: back to unarmed.</summary>
        public void Disarm()
        {
            IsArmed = false;
        }
    }

    /// <summary>
    /// Button enablement and next-state rules of the per-hero detail view, kept out of the view model so they are
    /// testable without a game. The view model maps the results to localized texts.
    /// </summary>
    public static class HeroDetailRules
    {
        /// <summary>The combat roles a player may pin, in display order.</summary>
        public static IReadOnlyList<CombatArchetype> AssignableArchetypes { get; } = new[]
        {
            CombatArchetype.Infantry,
            CombatArchetype.Bow,
            CombatArchetype.Crossbow,
            CombatArchetype.Cavalry,
            CombatArchetype.HorseArcher,
            CombatArchetype.Skirmisher,
            CombatArchetype.MountedSkirmisher,
        };

        public static EquipAvailability EquipOf(bool canEquip)
        {
            return canEquip ? EquipAvailability.Ready : EquipAvailability.NotInParty;
        }

        public static DevelopAvailability DevelopOf(bool canDevelop, int previewCount)
        {
            if (!canDevelop)
            {
                return DevelopAvailability.NotManageable;
            }

            return previewCount > 0 ? DevelopAvailability.Ready : DevelopAvailability.NothingToDo;
        }

        /// <summary>Only a hero with something to apply can arm the irreversible step.</summary>
        public static bool CanArm(DevelopAvailability availability)
        {
            return availability == DevelopAvailability.Ready;
        }

        /// <summary>True when both previews list the same lines in the same order (null counts as empty).</summary>
        public static bool SamePreview(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            int countA = a == null ? 0 : a.Count;
            int countB = b == null ? 0 : b.Count;
            if (countA != countB)
            {
                return false;
            }

            for (int i = 0; i < countA; i++)
            {
                if (!string.Equals(a[i], b[i], System.StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Off -> Suggest -> Auto -> Off. Suggest is the safe middle for irreversible changes.</summary>
        public static AutomationLevel NextDevelopmentLevel(AutomationLevel level)
        {
            switch (level)
            {
                case AutomationLevel.Off: return AutomationLevel.Suggest;
                case AutomationLevel.Suggest: return AutomationLevel.Auto;
                default: return AutomationLevel.Off;
            }
        }

        /// <summary>On/Off switch (auto-equip, party-role automation): Auto becomes Off, anything else becomes Auto.</summary>
        public static AutomationLevel Toggle(AutomationLevel level)
        {
            return level == AutomationLevel.Auto ? AutomationLevel.Off : AutomationLevel.Auto;
        }

        /// <summary>
        /// The player can still cycle to Auto while the global switch is off (as before); the view says that Auto then
        /// spends nothing, so the setting is not mistaken for active automation.
        /// </summary>
        public static DevelopmentAutoNote NoteFor(AutomationLevel level, bool allowIrreversible)
        {
            return level == AutomationLevel.Auto && !allowIrreversible
                ? DevelopmentAutoNote.AutoDisabledGlobally
                : DevelopmentAutoNote.None;
        }
    }
}
