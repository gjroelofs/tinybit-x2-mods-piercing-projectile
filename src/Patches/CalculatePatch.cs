using System;
using System.Collections.Generic;
using System.Reflection;
using Artitas;
using Artitas.Utils;
using Common.Boards;
using Common.Boards.DataStructures.Linecast;
using Common.Util;
using HarmonyLib;
using log4net;
using TinyBit.PiercingProjectile.Components;
using UnityEngine;
using Xenonauts.GroundCombat;
using Xenonauts.GroundCombat.Abilities;
using Xenonauts.GroundCombat.Abilities.Shoot;
using Xenonauts.GroundCombat.Animation.Acts;
using Xenonauts.GroundCombat.Utils;

namespace TinyBit.PiercingProjectile.Patches
{
    [HarmonyPatch(typeof(StraightProjectile), "Calculate")]
    public static class CalculatePatch
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;
        private static readonly bool IsDebugEnabled = Log.IsDebugEnabled;

        [HarmonyPostfix]
        public static void Postfix(StraightProjectile __instance, Projectile __result)
        {
            var conflict = __instance.Conflict;

            // Gate: only pierce if weapon has the PiercingRate component
            if (conflict.AbilitySource == null || !conflict.AbilitySource.Has<PiercingRate>())
                return;

            if (IsInfoEnabled)
            {
                Log.Info($"[PiercingProjectile][Calculate] Piercing weapon detected. " +
                         $"Result={__instance.Result}, ImpactEntity={__instance.ImpactEntity?.ID ?? -1}, " +
                         $"ImpactAddress={__instance.ImpactAddress}, " +
                         $"TrajectoryType={__instance.TrajectoryType}");
            }

            var board = conflict.Board;
            var shot = __instance.shot;

            // Compute effective piercing rate: base rate reduced by weapon+ammo AP
            var baseRate = conflict.AbilitySource.Get<PiercingRate>().Value;
            var ap = conflict.AbilitySource.HasArmourPenetration()
                ? (float) conflict.AbilitySource.ArmourPenetration()
                : 0f;

            // Stack ammo AP if present
            if (conflict is FirearmConflict fc && fc.Ammo.IsSet && fc.Ammo.Value.HasArmourPenetration())
                ap += (float) fc.Ammo.Value.ArmourPenetration();

            // PiercingRate is the damage retention rate: 1.0 = full pierce, 0.0 = no pierce.
            // AP closes the gap between baseRate and 1.0 (full retention).
            var effectiveRate = baseRate + (1f - baseRate) * (ap / PiercingConfig.ApScalingFactor);
            effectiveRate = Mathf.Clamp(effectiveRate, 0f, 1f);

            if (IsInfoEnabled)
            {
                Log.Info($"[PiercingProjectile][Calculate] Rate: base={baseRate:F3}, AP={ap:F1}, " +
                         $"effective={effectiveRate:F3}");
            }

            // Determine base damage for threshold check
            var baseDamage = conflict.AbilitySource.HasDamage()
                ? (float) conflict.AbilitySource.Damage()
                : 0f;

            if (baseDamage < PiercingConfig.MinimumDamageThreshold)
            {
                if (IsDebugEnabled)
                    Log.Debug($"[PiercingProjectile][Calculate] Base damage {baseDamage:F1} below threshold " +
                              $"{PiercingConfig.MinimumDamageThreshold:F1}, skipping pierce.");
                return;
            }

            // Calculate board exit along the shot ray
            float exitDistance;
            var hasExit = GeometricCalculations.RayIntersectAABB(
                shot, board.BoardParam.BoundingBox(), out exitDistance);
            var exitPoint = hasExit
                ? shot.origin + shot.direction * exitDistance
                : __instance.UnimpededTrajectoryExitPoint;
            var exitAddress = Address.ClampToLegal(new Address(exitPoint, board.BoardParam));

            if (IsDebugEnabled)
            {
                Log.Debug($"[PiercingProjectile][Calculate] Shot ray: origin={shot.origin}, dir={shot.direction}, " +
                          $"hasExit={hasExit}, exitDist={exitDistance:F1}, exitPoint={exitPoint}");
            }

            // LinecastCollidedEntities from start to board exit along the shot ray
            var set = new HashSet<Entity>();
            var found = new List<TTuple<Slot, Entity>>();
            var probe = new BoardProbe(board);
            probe.LinecastCollidedEntities(__instance.StartAddress, exitAddress,
                GroundCombatConstants.INTRA_FLOOR_HIT,
                GroundCombatConstants.INTER_FLOOR_HIT,
                ref found, ref set, true);

            if (IsDebugEnabled)
                Log.Debug($"[PiercingProjectile][Calculate] LinecastCollidedEntities found {found.Count} entities " +
                          $"from {__instance.StartAddress} to {exitAddress}");

            // Build ignore list
            var entitiesToIgnore = new HashSet<Entity>();
            entitiesToIgnore.Add(conflict.Attacker);
            if (__instance.ImpactEntity != null)
                entitiesToIgnore.Add(__instance.ImpactEntity);

            // Collect secondary piercing targets beyond the primary impact
            var piercingData = new PiercingData
            {
                FinalExitPoint = exitPoint,
                EffectiveRate = effectiveRate
            };

            bool pastPrimary = __instance.ImpactEntity == null;
            int pierceIndex = 1;

            // Full path distance for normalized distance calculation
            float fullPathDistance = (exitPoint - __instance.Start).magnitude;
            if (fullPathDistance < 0.01f)
            {
                if (IsDebugEnabled)
                    Log.Debug("[PiercingProjectile][Calculate] Full path distance near zero, aborting.");
                return;
            }

            if (IsDebugEnabled)
                Log.Debug($"[PiercingProjectile][Calculate] Scanning for pierce targets. " +
                          $"pastPrimary={pastPrimary}, fullPathDistance={fullPathDistance:F1}, " +
                          $"baseDamage={baseDamage:F1}");

            foreach (var entry in found)
            {
                var entity = entry.Y;
                var slot = entry.X;

                // Skip until we're past the primary target
                if (!pastPrimary)
                {
                    if (__instance.ImpactEntity != null && entity.Equals(__instance.ImpactEntity))
                    {
                        pastPrimary = true;
                        if (IsDebugEnabled)
                            Log.Debug($"[PiercingProjectile][Calculate] Passed primary target (ID={entity.ID})");
                    }
                    continue;
                }

                // Standard filtering (mirrors DetermineChanceToHit logic)
                if (!entity.HasAddress()) { if (IsDebugEnabled) Log.Debug($"[PiercingProjectile][Calculate] Skip entity {entity.ID}: no address"); continue; }
                if (!entity.HasHitPoints()) { if (IsDebugEnabled) Log.Debug($"[PiercingProjectile][Calculate] Skip entity {entity.ID}: no hitpoints"); continue; }
                if (entity.IsMemberOfCombatants() && entity.IsCombatantDead()) { if (IsDebugEnabled) Log.Debug($"[PiercingProjectile][Calculate] Skip entity {entity.ID}: dead combatant"); continue; }
                if (entitiesToIgnore.Contains(entity)) { if (IsDebugEnabled) Log.Debug($"[PiercingProjectile][Calculate] Skip entity {entity.ID}: in ignore list"); continue; }

                if (AdjacentCoverFinder.IsIgnoredAdjacent(
                    conflict.AttackerAddress, entity.Address(), entity,
                    CrouchAct.IsCrouching(conflict.Attacker)))
                {
                    if (IsDebugEnabled) Log.Debug($"[PiercingProjectile][Calculate] Skip entity {entity.ID}: adjacent crouching");
                    continue;
                }

                if (piercingData.Targets.Count >= PiercingConfig.MaxPiercedTargets)
                {
                    if (IsInfoEnabled) Log.Info($"[PiercingProjectile][Calculate] Hit max pierced targets cap ({PiercingConfig.MaxPiercedTargets})");
                    break;
                }

                float multiplier = Mathf.Pow(effectiveRate, pierceIndex);
                float projectedDamage = baseDamage * multiplier;
                if (projectedDamage < PiercingConfig.MinimumDamageThreshold)
                {
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][Calculate] Damage {projectedDamage:F1} below threshold at " +
                                 $"pierce #{pierceIndex}, stopping collection.");
                    break;
                }

                // Try to get a raycast hit on the entity's collider for impact point.
                // RaycastOnCollider returns false if the ray doesn't hit — in that case
                // hit stays default (point=Vector3.zero) which produces garbage distances.
                // Always fall back to address centre if raycast misses.
                var hit = new RaycastHit();
                var addressCentre = slot.address.position + slot.address.ComputeVolume() / 2;
                bool rayHit = entity.HasGameObject()
                    && AbilityFactory.RaycastOnCollider(shot, entity.GameObject(), ref hit);

                if (!rayHit)
                {
                    hit = new RaycastHit { point = addressCentre };
                    if (IsDebugEnabled)
                        Log.Debug($"[PiercingProjectile][Calculate] Raycast miss on entity {entity.ID}, " +
                                  $"using address centre: {addressCentre}");
                }

                float distFromStart = (hit.point - __instance.Start).magnitude;
                float normalizedDistance = distFromStart / fullPathDistance;

                piercingData.Targets.Add(new PiercedTarget
                {
                    Entity = entity,
                    Address = slot.address,
                    NormalizedDistance = normalizedDistance,
                    DamageMultiplier = multiplier,
                    Hit = hit
                });

                if (IsInfoEnabled)
                {
                    Log.Info($"[PiercingProjectile][Calculate] Pierce target #{pierceIndex}: " +
                             $"entity={entity.ID}, addr={slot.address}, " +
                             $"dist={distFromStart:F1}, norm={normalizedDistance:F3}, " +
                             $"mult={multiplier:F3}, projDmg={projectedDamage:F1}");
                }

                pierceIndex++;
            }

            if (piercingData.Targets.Count == 0)
            {
                if (IsDebugEnabled)
                    Log.Debug("[PiercingProjectile][Calculate] No secondary targets found, piercing disabled for this shot.");
                return;
            }

            PiercingDataStore.Set(__instance, piercingData);

            // Remove pierced entities from DirectlyMissedCombatants (they're hit, not missed)
            var piercedEntities = new HashSet<Entity>();
            foreach (var t in piercingData.Targets)
                piercedEntities.Add(t.Entity);

            int removedMissed = __instance.DirectlyMissedCombatants.RemoveAll(t => piercedEntities.Contains(t.X));

            if (IsInfoEnabled)
            {
                Log.Info($"[PiercingProjectile][Calculate] COMPLETE: {piercingData.Targets.Count} pierce target(s), " +
                         $"effectiveRate={effectiveRate:F3}, exitPoint={exitPoint}, " +
                         $"removedFromMissed={removedMissed}. " +
                         $"PointOfImpact/DistanceVector left UNCHANGED for vanilla pipeline.");
            }
        }
    }
}
