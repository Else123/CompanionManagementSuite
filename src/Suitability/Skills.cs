namespace CompanionSuite.Suitability
{
    /// <summary>
    /// Vanilla skill StringIds used as keys into <see cref="IHeroStats"/>. Kept as constants so
    /// the pure logic and the game-side adapter agree on the same identifiers without the adapter
    /// leaking a game dependency into this assembly.
    /// </summary>
    public static class Skills
    {
        public const string OneHanded = "OneHanded";
        public const string TwoHanded = "TwoHanded";
        public const string Polearm = "Polearm";
        public const string Bow = "Bow";
        public const string Crossbow = "Crossbow";
        public const string Throwing = "Throwing";
        public const string Riding = "Riding";
        public const string Athletics = "Athletics";

        // Party support role skills.
        public const string Scouting = "Scouting";
        public const string Steward = "Steward";
        public const string Engineering = "Engineering";
        public const string Medicine = "Medicine";

        // Governing skills.
        public const string Leadership = "Leadership";
        public const string Charm = "Charm";
        public const string Trade = "Trade";
        public const string Tactics = "Tactics";
    }
}
