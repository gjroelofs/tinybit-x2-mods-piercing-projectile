using Artitas;
using Common;

namespace TinyBit.PiercingProjectile.Components
{
    /// <summary>
    /// Weapon template component that enables piercing behavior.
    /// The Value field is the damage retention rate per entity pierced (0.0 to 1.0).
    /// 1.0 = full damage passes through (maximum pierce), 0.0 = no pierce.
    /// A weapon WITHOUT this component does not pierce at all.
    ///
    /// The effective rate is boosted by the weapon+ammo ArmourPenetration value:
    ///   effectiveRate = PiercingRate + (1 - PiercingRate) * (AP / ApScalingFactor)
    ///   multiplier[n] = effectiveRate ^ n
    ///
    /// Add to weapon GC templates as:
    /// {
    ///   "_min": 0.0,
    ///   "_val": 0.65,
    ///   "_max": 1.0,
    ///   "$type": "TinyBit.PiercingProjectile.Components.PiercingRate"
    /// }
    /// </summary>
    public class PiercingRate : global::Common.Components.RangeComponent
    {
        public PiercingRate(float min, float value, float max) : base(min, value, max) { }

        public PiercingRate() { }

        protected override IRange Clone()
        {
            return new PiercingRate(Minimum, Value, Maximum);
        }
    }
}
