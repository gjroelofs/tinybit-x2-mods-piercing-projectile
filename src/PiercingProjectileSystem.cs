using System.Reflection;
using Artitas;
using Artitas.Systems;
using Artitas.Utils;
using log4net;
using UnityEngine;
using Xenonauts.GroundCombat.Abilities;

namespace TinyBit.PiercingProjectile
{
    public class PiercingProjectileSystem : EventSystem
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;
        private static readonly bool IsDebugEnabled = Log.IsDebugEnabled;
        private static readonly bool IsWarnEnabled = Log.IsWarnEnabled;

        [Subscriber]
        public void OnPiercingImpact(PiercingImpactEvent report)
        {
            if (IsInfoEnabled)
                Log.Info($"[PiercingProjectile][Damage] OnPiercingImpact received: " +
                         $"pierce #{report.PierceIndex}, target={report.Target?.ID ?? -1}, " +
                         $"addr={report.ImpactAddress}, mult={report.DamageMultiplier:F3}");

            var conflict = report.Conflict;

            // Safety: entity may have been killed by a prior event in this frame
            if (report.Target == null || !report.Target.IsAlive() || !report.Target.HasAddress())
            {
                if (IsInfoEnabled)
                    Log.Info($"[PiercingProjectile][Damage] Pierce #{report.PierceIndex}: " +
                             $"target dead/gone (null={report.Target == null}, " +
                             $"alive={report.Target?.IsAlive() ?? false}, " +
                             $"hasAddr={report.Target?.HasAddress() ?? false}), skipping damage.");
                return;
            }

            if (IsDebugEnabled)
            {
                Log.Debug($"[PiercingProjectile][Damage] Producing fresh damage from DamageVector. " +
                          $"AbilitySource={conflict.AbilitySource?.ID ?? -1}");
            }

            // Produce fresh damage from the conflict (same path as vanilla HandleProjectileDamage)
            var damage = conflict.AbilitySource.DamageVector().value.ProduceDamage(conflict);

            if (damage is SingleTargetDamage std)
            {
                if (IsDebugEnabled)
                {
                    Log.Debug($"[PiercingProjectile][Damage] Pre-scale damage: " +
                              $"direct={std.direct}, stun={std.stun}, suppression={std.suppression}, " +
                              $"emp={std.empDamage}, armour={std.armour}, morale={std.morale}");
                }

                // Scale all damage fields by the piercing multiplier
                std.direct = Mathf.RoundToInt(std.direct * report.DamageMultiplier);
                std.stun = Mathf.RoundToInt(std.stun * report.DamageMultiplier);
                std.suppression = Mathf.RoundToInt(std.suppression * report.DamageMultiplier);
                std.empDamage = Mathf.RoundToInt(std.empDamage * report.DamageMultiplier);
                std.armour = Mathf.RoundToInt(std.armour * report.DamageMultiplier);
                std.morale = Mathf.RoundToInt(std.morale * report.DamageMultiplier);

                if (IsInfoEnabled)
                {
                    Log.Info($"[PiercingProjectile][Damage] Pierce #{report.PierceIndex} -> " +
                             $"entity {report.Target.ID} at {report.ImpactAddress}: " +
                             $"mult={report.DamageMultiplier:F3}, " +
                             $"direct={std.direct}, stun={std.stun}, suppression={std.suppression}, " +
                             $"emp={std.empDamage}, armour={std.armour}");
                }

                if (IsDebugEnabled)
                    Log.Debug($"[PiercingProjectile][Damage] Calling SingleTargetDamage.Apply()...");

                std.Apply(conflict, report);

                if (IsInfoEnabled)
                {
                    // Log post-apply state
                    var targetAlive = report.Target.IsAlive();
                    var hpRemaining = report.Target.HasHitPoints() ? report.Target.HitPoints().Value : -1f;
                    Log.Info($"[PiercingProjectile][Damage] Apply complete for pierce #{report.PierceIndex}. " +
                             $"Target alive={targetAlive}, HP remaining={hpRemaining:F0}");
                }
            }
            else
            {
                if (IsWarnEnabled)
                    Log.Warn($"[PiercingProjectile][Damage] DamageVector produced " +
                             $"{damage?.GetType().Name ?? "null"} instead of SingleTargetDamage — " +
                             $"piercing damage skipped for pierce #{report.PierceIndex}.");
            }
        }
    }
}
