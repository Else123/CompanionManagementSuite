using System;
using CompanionSuite.Core;
using TaleWorlds.Library;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>One button of the combat-role grid in the hero detail view: a role to pin, or "Automatic" (the reset).</summary>
    public sealed class HeroRoleOptionVM : ViewModel
    {
        private readonly Action<HeroRoleOptionVM> _onPick;
        private bool _isSelected;

        public HeroRoleOptionVM(CombatArchetype archetype, bool isReset, string text, bool isSelected, Action<HeroRoleOptionVM> onPick)
        {
            Archetype = archetype;
            IsReset = isReset;
            Text = text;
            _isSelected = isSelected;
            _onPick = onPick;
        }

        public CombatArchetype Archetype { get; }

        /// <summary>True for the "Automatic (use suggestion)" entry.</summary>
        public bool IsReset { get; }

        [DataSourceProperty]
        public string Text { get; }

        /// <summary>The pinned role, or the Automatic entry while no role is pinned.</summary>
        [DataSourceProperty]
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (value != _isSelected)
                {
                    _isSelected = value;
                    OnPropertyChangedWithValue(value, "IsSelected");
                }
            }
        }

        /// <summary>Bound to the role button's Command.Click.</summary>
        public void ExecutePick()
        {
            _onPick?.Invoke(this);
        }
    }
}
