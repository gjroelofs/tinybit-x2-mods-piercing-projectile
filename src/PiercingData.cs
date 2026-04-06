using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Artitas;
using Common.Boards;
using UnityEngine;
using Xenonauts.GroundCombat.Abilities.Shoot;

namespace TinyBit.PiercingProjectile
{
    /// <summary>
    /// Represents a single entity that will be hit by a piercing projectile.
    /// </summary>
    public class PiercedTarget
    {
        /// <summary>The entity to be hit.</summary>
        public Entity Entity;

        /// <summary>Board address of the entity.</summary>
        public Address Address;

        /// <summary>0..1 along the full extended path (Start → FinalExitPoint).</summary>
        public float NormalizedDistance;

        /// <summary>Cumulative damage multiplier at this point: (1 - effectiveRate) ^ pierceIndex.</summary>
        public float DamageMultiplier;

        /// <summary>Raycast hit point on the entity model (for impact effects and IImpactReport).</summary>
        public RaycastHit Hit;
    }

    /// <summary>
    /// Per-projectile piercing data, computed in the Calculate() postfix and consumed
    /// by the CreateTween() prefix to schedule damage events along the flight path.
    /// </summary>
    public class PiercingData
    {
        /// <summary>Secondary targets, ordered by distance from Start.</summary>
        public List<PiercedTarget> Targets = new List<PiercedTarget>();

        /// <summary>Where the projectile actually exits the map (or the last pierced target).</summary>
        public Vector3 FinalExitPoint;

        /// <summary>The effective piercing rate after AP adjustment.</summary>
        public float EffectiveRate;
    }

    /// <summary>
    /// Associates PiercingData with Projectile instances without modifying the base class.
    /// ConditionalWeakTable ensures data is garbage-collected when the projectile is.
    /// </summary>
    public static class PiercingDataStore
    {
        private static readonly ConditionalWeakTable<Projectile, PiercingData> Store
            = new ConditionalWeakTable<Projectile, PiercingData>();

        public static void Set(Projectile projectile, PiercingData data)
        {
            Store.Remove(projectile);
            Store.Add(projectile, data);
        }

        public static bool TryGet(Projectile projectile, out PiercingData data)
        {
            return Store.TryGetValue(projectile, out data);
        }
    }
}
