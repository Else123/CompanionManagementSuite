using TaleWorlds.Library;

namespace CompanionSuite.UI.Gauntlet
{
    /// <summary>One troop class in the composition block: target share and current share as two bars.</summary>
    public sealed class CompositionBarVM : ViewModel
    {
        private int _targetPercent;
        private int _currentPercent;

        public CompositionBarVM(string name)
        {
            NameText = name;
        }

        [DataSourceProperty]
        public string NameText { get; }

        /// <summary>Target share, whole percent 0..100.</summary>
        [DataSourceProperty]
        public int TargetPercent
        {
            get { return _targetPercent; }
        }

        /// <summary>Current share of the party, whole percent 0..100.</summary>
        [DataSourceProperty]
        public int CurrentPercent
        {
            get { return _currentPercent; }
        }

        /// <summary>Always 100; the fill bars run against it.</summary>
        [DataSourceProperty]
        public int MaxPercent
        {
            get { return 100; }
        }

        [DataSourceProperty]
        public string TargetText
        {
            get { return _targetPercent + " %"; }
        }

        [DataSourceProperty]
        public string CurrentText
        {
            get { return _currentPercent + " %"; }
        }

        public void Set(double targetShare, double currentShare)
        {
            _targetPercent = ToPercent(targetShare);
            _currentPercent = ToPercent(currentShare);
            OnPropertyChangedWithValue(_targetPercent, nameof(TargetPercent));
            OnPropertyChangedWithValue(_currentPercent, nameof(CurrentPercent));
            OnPropertyChangedWithValue(TargetText, nameof(TargetText));
            OnPropertyChangedWithValue(CurrentText, nameof(CurrentText));
        }

        private static int ToPercent(double share)
        {
            int percent = (int)System.Math.Round(share * 100.0);
            return percent < 0 ? 0 : (percent > 100 ? 100 : percent);
        }
    }
}
