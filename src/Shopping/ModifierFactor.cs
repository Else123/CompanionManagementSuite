using System;

namespace CompanionSuite.Shopping
{
    /// <summary>
    /// How an item modifier ("fine", "masterwork", "rusty", ...) scales an item's base effectiveness.
    /// Every factor is modified stat / base stat, taken from the same stats vanilla's effectiveness formula
    /// uses, so a null modifier yields exactly 1. Pure ratios over plain numbers; the integration layer
    /// reads the stats from the engine (<c>ItemViewMapper.ToView(EquipmentElement)</c>).
    /// </summary>
    public static class ModifierFactor
    {
        // Vanilla armor effectiveness = (head*34 + body*42 + leg*12 + arm*12) * 0.03.
        private const double HeadWeight = 34;
        private const double BodyWeight = 42;
        private const double LegWeight = 12;
        private const double ArmWeight = 12;

        /// <summary>Modified over base; 1 when the base is not positive; never negative.</summary>
        public static double Ratio(double modified, double baseValue)
        {
            if (baseValue <= 0)
            {
                return 1.0;
            }

            return Math.Max(0.0, modified / baseValue);
        }

        /// <summary>Armor pieces: the weighted armor sum, modified over base.</summary>
        public static double Armor(
            double head, double body, double leg, double arm,
            double baseHead, double baseBody, double baseLeg, double baseArm)
        {
            return Ratio(Weighted(head, body, leg, arm), Weighted(baseHead, baseBody, baseLeg, baseArm));
        }

        /// <summary>
        /// Melee weapons: vanilla scores the better of the swing and thrust attack (speed x damage), so
        /// the factor follows that attack. Handling, length and weight are not modifier stats.
        /// </summary>
        public static double Melee(double swingPower, double thrustPower, double baseSwingPower, double baseThrustPower)
        {
            return Ratio(Math.Max(swingPower, thrustPower), Math.Max(baseSwingPower, baseThrustPower));
        }

        /// <summary>Bows, crossbows, thrown weapons and ammo: two stats multiplied (missile damage x speed).</summary>
        public static double Product(double a, double b, double baseA, double baseB)
        {
            return Ratio(a * b, baseA * baseB);
        }

        /// <summary>
        /// Mounts: vanilla effectiveness is (charge x speed + maneuver x speed + body term) x hit points;
        /// the body term (body length x weight) is not modified and is passed through unchanged.
        /// </summary>
        public static double Mount(
            double charge, double speed, double maneuver, double hitPoints,
            double baseCharge, double baseSpeed, double baseManeuver, double baseHitPoints,
            double bodyTerm)
        {
            double modified = (charge * speed + maneuver * speed + bodyTerm) * hitPoints;
            double original = (baseCharge * baseSpeed + baseManeuver * baseSpeed + bodyTerm) * baseHitPoints;
            return Ratio(modified, original);
        }

        private static double Weighted(double head, double body, double leg, double arm)
        {
            return head * HeadWeight + body * BodyWeight + leg * LegWeight + arm * ArmWeight;
        }
    }
}
