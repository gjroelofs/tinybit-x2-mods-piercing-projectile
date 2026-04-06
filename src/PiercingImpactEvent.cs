using Artitas;
using Common.Boards;
using UnityEngine;
using Xenonauts.GroundCombat;
using Xenonauts.GroundCombat.Abilities.Shoot;
using Xenonauts.GroundCombat.Events;
using Event = Artitas.Event;

namespace TinyBit.PiercingProjectile
{
    /// <summary>
    /// Custom event fired when a piercing projectile hits a secondary target.
    /// Implements IImpactReport so it can be passed to SingleTargetDamage.Apply().
    ///
    /// Inherits from Artitas.Event (NOT ProjectileFinishedEvent) to avoid triggering
    /// the vanilla FirearmAbility.HandleProjectileDamage subscriber, which would cause
    /// double-damage on the primary target.
    /// </summary>
    public class PiercingImpactEvent : Event, IImpactReport
    {
        public Entity Target { get; set; }

        public RaycastHit Hit { get; set; }

        public Address ImpactAddress { get; set; }

        public Address OriginAddress { get; set; }

        public BaseConflict Conflict { get; set; }

        /// <summary>Cumulative damage multiplier: (1 - effectiveRate) ^ pierceIndex.</summary>
        public float DamageMultiplier { get; set; }

        /// <summary>0 = first secondary target, 1 = second, etc.</summary>
        public int PierceIndex { get; set; }

        /// <summary>The originating projectile (for context/logging).</summary>
        public Projectile Projectile { get; set; }
    }
}
