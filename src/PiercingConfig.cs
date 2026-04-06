namespace TinyBit.PiercingProjectile
{
    /// <summary>
    /// Global tuning constants for the piercing projectile mechanic.
    /// Per-weapon piercing rate is controlled via the PiercingRate component on weapon templates.
    /// </summary>
    public static class PiercingConfig
    {
        /// <summary>
        /// Controls how much ArmourPenetration reduces the piercing rate.
        /// effectiveRate = PiercingRate * (1 - AP / ApScalingFactor)
        /// At default 100: AP of 25 reduces the rate by 25%, AP of 50 halves it.
        /// </summary>
        public static float ApScalingFactor = 100f;

        /// <summary>
        /// Stop piercing when remaining damage (baseDamage * multiplier) falls below this threshold.
        /// Prevents insignificant trickle hits and bounds the performance cost.
        /// </summary>
        public static float MinimumDamageThreshold = 5f;

        /// <summary>
        /// Maximum number of secondary targets a single projectile can pierce.
        /// Performance safety cap.
        /// </summary>
        public static int MaxPiercedTargets = 5;
    }
}
