namespace CompanionSuite.Building
{
    /// <summary>A building the settlement could start work on, described without any game types.</summary>
    public sealed class BuildingCandidate
    {
        public BuildingCandidate(
            string buildingId,
            string displayName,
            BuildingFocus focus,
            int currentLevel,
            int maxLevel)
        {
            BuildingId = buildingId;
            DisplayName = displayName;
            Focus = focus;
            CurrentLevel = currentLevel;
            MaxLevel = maxLevel;
        }

        public string BuildingId { get; }

        public string DisplayName { get; }

        public BuildingFocus Focus { get; }

        public int CurrentLevel { get; }

        /// <summary>Highest tier this settlement can take the building to.</summary>
        public int MaxLevel { get; }

        public bool CanBeImproved => CurrentLevel < MaxLevel;

        /// <summary>Nothing built yet - the first level is usually the biggest single gain.</summary>
        public bool IsUnbuilt => CurrentLevel <= 0;
    }
}
