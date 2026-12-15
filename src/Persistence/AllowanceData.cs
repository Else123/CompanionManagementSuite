using CompanionSuite.Allowance;
using CompanionSuite.Trips;
using TaleWorlds.SaveSystem;

namespace CompanionSuite.Persistence
{
    /// <summary>
    /// Flat, save-friendly representation of an <see cref="AllowanceAccount"/>. Booleans are stored
    /// as 0/1 ints; field ids 6-10 hold the leader's trip state (slice A3), 11 and up are left free.
    /// Version 1 saves have no trip fields: they load as Idle with an unknown last purchase day.
    /// </summary>
    public sealed class AllowanceData
    {
        public const int CurrentVersion = 2;

        [SaveableField(1)] public int Version;
        [SaveableField(2)] public int WeeklyAmount;
        [SaveableField(3)] public int Unlimited;
        [SaveableField(4)] public int Balance;
        [SaveableField(5)] public int ShopsOnOwn;

        // Trip state (slice A3); primitives only. Days are campaign days (CampaignTime.ToDays).
        [SaveableField(6)] public int TripPhase;
        [SaveableField(7)] public int TripCancelReason;
        [SaveableField(8)] public string TripTargetId;
        [SaveableField(9)] public double TripStartedAtDays;

        /// <summary>Campaign day of the last purchase; 0 = unknown (never bought, or a version 1 save).</summary>
        [SaveableField(10)] public double LastPurchaseDay;

        public AllowanceData()
        {
            Version = CurrentVersion;
        }

        public static AllowanceData FromDomain(AllowanceAccount account)
        {
            return new AllowanceData
            {
                Version = CurrentVersion,
                WeeklyAmount = account.WeeklyAmount,
                Unlimited = account.Unlimited ? 1 : 0,
                Balance = account.Balance,
                ShopsOnOwn = account.ShopsOnOwn ? 1 : 0,
            };
        }

        /// <summary>Writes the account fields into this entry and leaves the trip fields untouched.</summary>
        public void ApplyDomain(AllowanceAccount account)
        {
            Version = CurrentVersion;
            WeeklyAmount = account.WeeklyAmount;
            Unlimited = account.Unlimited ? 1 : 0;
            Balance = account.Balance;
            ShopsOnOwn = account.ShopsOnOwn ? 1 : 0;
        }

        /// <summary>The trip state of this entry; never null, unreadable values fall back to Idle.</summary>
        public TripState ToTripState()
        {
            return TripState.FromFields(TripPhase, TripCancelReason, TripTargetId ?? string.Empty, TripStartedAtDays);
        }

        public void SetTripState(TripState state)
        {
            int phase;
            int reason;
            string target;
            double started;
            state.ToFields(out phase, out reason, out target, out started);
            Version = CurrentVersion;
            TripPhase = phase;
            TripCancelReason = reason;
            TripTargetId = target ?? string.Empty;
            TripStartedAtDays = started;
        }

        /// <summary>Records the day of the leader's last purchase (a version 1 entry becomes version 2 here).</summary>
        public void SetLastPurchaseDay(double day)
        {
            Version = CurrentVersion;
            LastPurchaseDay = day;
        }

        public AllowanceAccount ToDomain()
        {
            return new AllowanceAccount(WeeklyAmount, Unlimited != 0, Balance, ShopsOnOwn != 0);
        }
    }
}
