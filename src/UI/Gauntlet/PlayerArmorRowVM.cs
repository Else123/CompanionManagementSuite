using System;
using CompanionSuite.Equip;
using TaleWorlds.Library;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>
    /// One armor slot in the "Your character" detail view (T-0630): slot name, the worn piece, "auto" or
    /// "locked (changed by hand)", and a Release button while the slot is locked. A plain display row; the
    /// release itself is done by the owner (<see cref="RosterVM"/>), which also refreshes every row.
    /// </summary>
    public sealed class PlayerArmorRowVM : ViewModel
    {
        private readonly Action<EquipSlot> _onRelease;
        private string _pieceText = string.Empty;
        private string _stateText = string.Empty;
        private bool _isLocked;

        public PlayerArmorRowVM(EquipSlot slot, string slotText, string releaseText, Action<EquipSlot> onRelease)
        {
            Slot = slot;
            SlotText = slotText;
            ReleaseText = releaseText;
            _onRelease = onRelease;
        }

        public EquipSlot Slot { get; }

        [DataSourceProperty]
        public string SlotText { get; }

        [DataSourceProperty]
        public string ReleaseText { get; }

        [DataSourceProperty]
        public string PieceText
        {
            get { return _pieceText; }
            private set
            {
                if (value != _pieceText)
                {
                    _pieceText = value;
                    OnPropertyChangedWithValue(value, "PieceText");
                }
            }
        }

        [DataSourceProperty]
        public string StateText
        {
            get { return _stateText; }
            private set
            {
                if (value != _stateText)
                {
                    _stateText = value;
                    OnPropertyChangedWithValue(value, "StateText");
                }
            }
        }

        /// <summary>True while the slot is locked (the Release button is shown only then).</summary>
        [DataSourceProperty]
        public bool IsLocked
        {
            get { return _isLocked; }
            private set
            {
                if (value != _isLocked)
                {
                    _isLocked = value;
                    OnPropertyChangedWithValue(value, "IsLocked");
                }
            }
        }

        public void Set(string pieceText, string stateText, bool isLocked)
        {
            PieceText = pieceText;
            StateText = stateText;
            IsLocked = isLocked;
        }

        /// <summary>Bound to the row's Release button.</summary>
        public void ExecuteRelease()
        {
            _onRelease?.Invoke(Slot);
        }
    }
}
