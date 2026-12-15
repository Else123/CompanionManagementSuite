using TaleWorlds.SaveSystem;

namespace CompanionSuite.Persistence
{
    /// <summary>
    /// Flat, save-friendly representation of a leader's muster plan. Targets are one string
    /// (<c>troopId=count;...</c>) so no extra container definition is needed. <see cref="Mode"/> and
    /// <see cref="Shares"/> are reserved for the composition-share mode (0 = per-troop, 1 = shares,
    /// <c>Infantry=50;Ranged=30;...</c>) so that slice needs no save migration. Field ids 6 and up are free.
    /// </summary>
    public sealed class MusterPlanData
    {
        public const int CurrentVersion = 1;

        [SaveableField(1)] public int Version;
        [SaveableField(2)] public string CultureId;
        [SaveableField(3)] public string Targets;
        [SaveableField(4)] public int Mode;
        [SaveableField(5)] public string Shares;

        public MusterPlanData()
        {
            Version = CurrentVersion;
            CultureId = string.Empty;
            Targets = string.Empty;
            Shares = string.Empty;
        }
    }
}
