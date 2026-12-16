using System;
using System.Collections.Generic;
using System.Text;
using CompanionSuite.Equip;

namespace CompanionSuite.Core
{
    /// <summary>
    /// What sits in one armor slot, by string ids only (item StringId plus modifier StringId), so a saved
    /// mark never needs the item to exist: an uninstalled item mod cannot break loading. Empty ids = empty slot.
    /// </summary>
    public sealed class ArmorMark : IEquatable<ArmorMark>
    {
        public static readonly ArmorMark Empty = new ArmorMark(null, null);

        public ArmorMark(string itemId, string modifierId)
        {
            ItemId = itemId ?? string.Empty;
            ModifierId = modifierId ?? string.Empty;
        }

        public string ItemId { get; }

        public string ModifierId { get; }

        public bool IsEmpty => ItemId.Length == 0;

        public bool Equals(ArmorMark other)
        {
            return other != null
                && string.Equals(ItemId, other.ItemId, StringComparison.Ordinal)
                && string.Equals(ModifierId, other.ModifierId, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ArmorMark);
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(ItemId) * 31 + StringComparer.Ordinal.GetHashCode(ModifierId);
        }

        public override string ToString()
        {
            return IsEmpty ? "(empty)" : (ModifierId.Length > 0 ? ModifierId + " " : string.Empty) + ItemId;
        }
    }

    /// <summary>Answer of <see cref="PlayerArmorLocks.Check"/> for one slot.</summary>
    public enum PlayerSlotCheck
    {
        /// <summary>The mod may put better armor into the slot.</summary>
        MayEquip,

        /// <summary>The player changed the slot by hand: the mod leaves it alone.</summary>
        LockedByHand,
    }

    /// <summary>
    /// Per-slot hand lock for the player's automatic armor (T-0630). The mod remembers what it last put into
    /// each armor slot itself. If the slot later holds something else, the player changed it by hand and the
    /// slot is locked until it is empty again or the player releases it. Engine-free; the saved form is one
    /// string (<see cref="Serialize"/>), so the save needs no new saveable type.
    /// </summary>
    public sealed class PlayerArmorLocks
    {
        /// <summary>The five armor slots the mod may touch - never weapons, never the horse or harness.</summary>
        public static readonly EquipSlot[] Slots =
        {
            EquipSlot.Head, EquipSlot.Body, EquipSlot.Gloves, EquipSlot.Leg, EquipSlot.Cape,
        };

        private sealed class SlotState
        {
            public ArmorMark Remembered;
            public bool Locked;
        }

        private readonly Dictionary<EquipSlot, SlotState> _states = new Dictionary<EquipSlot, SlotState>();

        public static bool IsArmorSlot(EquipSlot slot)
        {
            return Array.IndexOf(Slots, slot) >= 0;
        }

        /// <summary>Whether the slot is currently locked because the player changed it by hand.</summary>
        public bool IsLocked(EquipSlot slot)
        {
            SlotState state;
            return _states.TryGetValue(slot, out state) && state.Locked;
        }

        /// <summary>
        /// Read-only view for the UI: the slot counts as locked if it is locked now, or if it holds something other
        /// than what the mod put there (a hand change the next pass will turn into a lock); an empty slot is free.
        /// Changes no state.
        /// </summary>
        public bool IsLockedFor(EquipSlot slot, ArmorMark worn)
        {
            if (worn == null || worn.IsEmpty)
            {
                return false;
            }

            SlotState state;
            return _states.TryGetValue(slot, out state)
                && (state.Locked || (state.Remembered != null && !state.Remembered.Equals(worn)));
        }

        /// <summary>What the mod last put into the slot, or null if it never did (or the memory was cleared).</summary>
        public ArmorMark Remembered(EquipSlot slot)
        {
            SlotState state;
            return _states.TryGetValue(slot, out state) ? state.Remembered : null;
        }

        /// <summary>The slots that are locked right now, in slot order.</summary>
        public IReadOnlyList<EquipSlot> LockedSlots()
        {
            var locked = new List<EquipSlot>();
            foreach (EquipSlot slot in Slots)
            {
                if (IsLocked(slot))
                {
                    locked.Add(slot);
                }
            }

            return locked;
        }

        /// <summary>
        /// Decides whether the mod may equip into the slot, given what the slot holds now, and applies the
        /// transitions: an empty slot is free again (lock and memory cleared); a slot that holds something
        /// other than what the mod put there becomes locked; a slot never touched by the mod is free.
        /// </summary>
        public PlayerSlotCheck Check(EquipSlot slot, ArmorMark worn)
        {
            RequireArmorSlot(slot);
            if (worn == null || worn.IsEmpty)
            {
                _states.Remove(slot);
                return PlayerSlotCheck.MayEquip;
            }

            SlotState state;
            if (!_states.TryGetValue(slot, out state))
            {
                return PlayerSlotCheck.MayEquip;
            }

            if (state.Locked)
            {
                return PlayerSlotCheck.LockedByHand;
            }

            if (state.Remembered != null && !state.Remembered.Equals(worn))
            {
                state.Locked = true;
                return PlayerSlotCheck.LockedByHand;
            }

            return PlayerSlotCheck.MayEquip;
        }

        /// <summary>The mod put this into the slot: remember it (and make sure the slot is not locked).</summary>
        public void RecordEquipped(EquipSlot slot, ArmorMark placed)
        {
            RequireArmorSlot(slot);
            if (placed == null || placed.IsEmpty)
            {
                _states.Remove(slot);
                return;
            }

            _states[slot] = new SlotState { Remembered = placed, Locked = false };
        }

        /// <summary>Player action: forget lock and memory of one slot. True if there was anything to release.</summary>
        public bool Release(EquipSlot slot)
        {
            RequireArmorSlot(slot);
            return _states.Remove(slot);
        }

        /// <summary>Player action: release every slot. Returns how many slots held a lock or a memory.</summary>
        public int ReleaseAll()
        {
            int count = _states.Count;
            _states.Clear();
            return count;
        }

        // --- Saved form ---------------------------------------------------------
        // One entry per slot with a state, ';'-separated: "<Slot>,<L|R>,<itemId>,<modifierId>" with the ids
        // percent-escaped. L = locked, R = remembered (unlocked). Empty string = no state at all.

        public string Serialize()
        {
            var text = new StringBuilder();
            foreach (EquipSlot slot in Slots)
            {
                SlotState state;
                if (!_states.TryGetValue(slot, out state) || state.Remembered == null)
                {
                    continue;
                }

                if (text.Length > 0)
                {
                    text.Append(';');
                }

                text.Append(slot).Append(',')
                    .Append(state.Locked ? 'L' : 'R').Append(',')
                    .Append(Uri.EscapeDataString(state.Remembered.ItemId)).Append(',')
                    .Append(Uri.EscapeDataString(state.Remembered.ModifierId));
            }

            return text.ToString();
        }

        /// <summary>Replaces the whole state from <see cref="Serialize"/> text. Null, empty or damaged text yields "no state".</summary>
        public void Load(string text)
        {
            _states.Clear();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            foreach (string entry in text.Split(';'))
            {
                string[] parts = entry.Split(',');
                EquipSlot slot;
                if (parts.Length != 4
                    || !Enum.TryParse(parts[0], out slot) || !IsArmorSlot(slot)
                    || (parts[1] != "L" && parts[1] != "R"))
                {
                    continue;
                }

                string itemId = SafeUnescape(parts[2]);
                if (itemId.Length == 0)
                {
                    continue;
                }

                _states[slot] = new SlotState
                {
                    Remembered = new ArmorMark(itemId, SafeUnescape(parts[3])),
                    Locked = parts[1] == "L",
                };
            }
        }

        public static PlayerArmorLocks Parse(string text)
        {
            var locks = new PlayerArmorLocks();
            locks.Load(text);
            return locks;
        }

        private static string SafeUnescape(string value)
        {
            try
            {
                return Uri.UnescapeDataString(value);
            }
            catch (UriFormatException)
            {
                return string.Empty;
            }
        }

        private static void RequireArmorSlot(EquipSlot slot)
        {
            if (!IsArmorSlot(slot))
            {
                throw new ArgumentOutOfRangeException("slot", slot, "not a player armor slot");
            }
        }
    }
}
