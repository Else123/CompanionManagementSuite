using System;
using System.Collections.Generic;

namespace CompanionSuite.Equip
{
    /// <summary>One hero and how many equipment slots changed for them.</summary>
    public readonly struct EquipChange
    {
        public EquipChange(string heroName, int slots)
        {
            HeroName = heroName;
            Slots = slots;
        }

        public string HeroName { get; }

        public int Slots { get; }
    }

    /// <summary>
    /// Collects the automatic equip changes of one in-game day into at most one summary: changes of the
    /// same hero merge, and a day that was already reported yields nothing more, so the player sees a
    /// single chat line per day however many passes ran.
    /// </summary>
    public sealed class DailyEquipSummary
    {
        private readonly List<EquipChange> _changes = new List<EquipChange>();
        private int _day = int.MinValue;
        private int _reportedDay = int.MinValue;

        /// <summary>Adds a hero's changed slots to the given day; a later day starts a fresh summary.</summary>
        public void Record(int day, string heroName, int slots)
        {
            if (slots <= 0 || string.IsNullOrEmpty(heroName))
            {
                return;
            }

            if (day != _day)
            {
                _day = day;
                _changes.Clear();
            }

            int index = _changes.FindIndex(c => string.Equals(c.HeroName, heroName, StringComparison.Ordinal));
            if (index >= 0)
            {
                _changes[index] = new EquipChange(heroName, _changes[index].Slots + slots);
            }
            else
            {
                _changes.Add(new EquipChange(heroName, slots));
            }
        }

        /// <summary>
        /// The merged changes of the day, once. Returns an empty list when nothing changed that day or
        /// the day was already reported.
        /// </summary>
        public IReadOnlyList<EquipChange> TakeReport(int day)
        {
            if (day != _day || _reportedDay == day || _changes.Count == 0)
            {
                return new List<EquipChange>();
            }

            _reportedDay = day;
            return new List<EquipChange>(_changes);
        }
    }
}
