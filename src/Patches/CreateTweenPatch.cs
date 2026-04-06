using System;
using System.Reflection;
using Artitas;
using Artitas.Utils;
using Common.Boards;
using HarmonyLib;
using log4net;
using UnityEngine;
using UniversalTweenEngine;
using UniversalTweenEngine.Extensions;
using Xenonauts.GroundCombat;
using Xenonauts.GroundCombat.Abilities.Shoot;
using Xenonauts.GroundCombat.Animation.Acts;
using Xenonauts.GroundCombat.Systems;
using Xenonauts.GroundCombat.Utils;

namespace TinyBit.PiercingProjectile.Patches
{
    /// <summary>
    /// Shared logic for building piercing tween tracks, used by both the
    /// StraightProjectile and LineProjectile CreateTween patches.
    /// </summary>
    internal static class PiercingTweenHelper
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;
        private static readonly bool IsDebugEnabled = Log.IsDebugEnabled;

        // Cached MethodInfo for the protected CreateTouchThroughFragileObjectsTimeline method
        internal static readonly MethodInfo CreateFragileTimeline = typeof(Projectile)
            .GetMethod("CreateTouchThroughFragileObjectsTimeline", BindingFlags.NonPublic | BindingFlags.Instance);

        internal static Timeline BuildMissTickerTrack(StraightProjectile projectile, float totalTime)
        {
            var conflict = projectile.Conflict;
            var world = conflict.World;
            float maxDistance = Math.Max(1, projectile.StartAddress.EuclidTileDistanceTo(projectile.ImpactAddress));
            float normalizedDistanceCovered = 0f;
            Timeline showMissedMarkers = Timeline.CreateSequence();
            int missCount = 0;

            if (world.GetSystem<EntityMessageTickerSystem>().ShowEnemyDamageTicker)
            {
                foreach (var loopVariable in projectile.DirectlyMissedCombatants)
                {
                    var missedCombatant = loopVariable;

                    if (AdjacentCoverFinder.IsIgnoredAdjacent(
                        projectile.StartAddress, missedCombatant.Y, missedCombatant.X,
                        CrouchAct.IsCrouching(conflict.Attacker)))
                        continue;

                    float distance = projectile.StartAddress.EuclidTileDistanceTo(missedCombatant.Y) / maxDistance;
                    float deltaDistanceSinceLastShot = distance - normalizedDistanceCovered;
                    showMissedMarkers.PushPause(deltaDistanceSinceLastShot * totalTime);
                    showMissedMarkers.Push(() =>
                    {
                        world.HandleEvent(new MessageTickerCommand(missedCombatant.X,
                            GroundCombatTranslation.TICKER_MISS));
                    });
                    normalizedDistanceCovered = distance;
                    missCount++;
                }
            }

            if (IsDebugEnabled)
                Log.Debug($"[PiercingProjectile][Tween] Built miss ticker track: {missCount} markers, " +
                          $"maxNormDist={normalizedDistanceCovered:F3}, maxDistance={maxDistance:F1}");

            return showMissedMarkers;
        }

        internal static Timeline BuildPiercingDamageTrack(
            StraightProjectile projectile, PiercingData piercingData, float totalTime)
        {
            var conflict = projectile.Conflict;
            var world = conflict.World;
            Timeline piercingDamageTrack = Timeline.CreateSequence();
            float piercingDistanceCovered = 0f;

            if (IsInfoEnabled)
                Log.Info($"[PiercingProjectile][Tween] Building piercing damage track: " +
                         $"{piercingData.Targets.Count} target(s), totalTime={totalTime:F2}s");

            for (int i = 0; i < piercingData.Targets.Count; i++)
            {
                var capturedTarget = piercingData.Targets[i];
                var capturedConflict = conflict;
                var capturedIndex = i;

                float deltaSinceLastPierce = capturedTarget.NormalizedDistance - piercingDistanceCovered;
                float pauseTime = deltaSinceLastPierce * totalTime;

                if (IsDebugEnabled)
                    Log.Debug($"[PiercingProjectile][Tween] Pierce #{i}: entity={capturedTarget.Entity.ID}, " +
                              $"normDist={capturedTarget.NormalizedDistance:F3}, " +
                              $"delta={deltaSinceLastPierce:F3}, pauseTime={pauseTime:F3}s, " +
                              $"mult={capturedTarget.DamageMultiplier:F3}");

                piercingDamageTrack.PushPause(pauseTime);
                piercingDamageTrack.Push(() =>
                {
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][Tween] DISPATCHING pierce #{capturedIndex} -> " +
                                 $"entity={capturedTarget.Entity?.ID ?? -1}, " +
                                 $"alive={capturedTarget.Entity?.IsAlive() ?? false}");

                    if (capturedTarget.Entity == null
                        || !capturedTarget.Entity.IsAlive()
                        || !capturedTarget.Entity.HasAddress())
                    {
                        if (IsInfoEnabled)
                            Log.Info($"[PiercingProjectile][Tween] Pierce #{capturedIndex}: " +
                                     "target dead/gone, skipping event dispatch.");
                        return;
                    }

                    world.HandleEvent(new PiercingImpactEvent
                    {
                        Target = capturedTarget.Entity,
                        Hit = capturedTarget.Hit,
                        ImpactAddress = capturedTarget.Address,
                        OriginAddress = projectile.StartAddress,
                        Conflict = capturedConflict,
                        DamageMultiplier = capturedTarget.DamageMultiplier,
                        PierceIndex = capturedIndex,
                        Projectile = projectile
                    });

                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][Tween] Pierce #{capturedIndex}: HandleEvent dispatched.");
                });

                piercingDistanceCovered = capturedTarget.NormalizedDistance;
            }

            if (IsDebugEnabled)
                Log.Debug($"[PiercingProjectile][Tween] Pierce track total normalized coverage: " +
                          $"{piercingDistanceCovered:F3} (should be <= 1.0)");

            return piercingDamageTrack;
        }
    }

    [HarmonyPatch(typeof(StraightProjectile), "CreateTween")]
    public static class CreateTweenPatch
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;
        private static readonly bool IsDebugEnabled = Log.IsDebugEnabled;

        [HarmonyPrefix]
        public static bool Prefix(StraightProjectile __instance, GameObject target, ref IBaseTween __result)
        {
            if (!PiercingDataStore.TryGet(__instance, out var piercingData))
            {
                if (IsDebugEnabled)
                    Log.Debug("[PiercingProjectile][StraightTween] No piercing data, falling through to vanilla.");
                return true;
            }

            float extendedDistance = (piercingData.FinalExitPoint - __instance.Start).magnitude;
            float totalTime = extendedDistance * __instance.TimePerTile;
            totalTime = Math.Min(GroundCombatConstants.PROJECTILE_MAX_ANIMATION_TIME, totalTime);

            if (IsInfoEnabled)
            {
                Log.Info($"[PiercingProjectile][StraightTween] Building extended tween. " +
                         $"extendedDist={extendedDistance:F1}, timePerTile={__instance.TimePerTile:F3}, " +
                         $"totalTime={totalTime:F2}s (cap={GroundCombatConstants.PROJECTILE_MAX_ANIMATION_TIME:F2}s), " +
                         $"exitPoint={piercingData.FinalExitPoint}, " +
                         $"vanillaPointOfImpact={__instance.PointOfImpact.point} (left unchanged), " +
                         $"targets={piercingData.Targets.Count}");
            }

            var showMissedMarkers = PiercingTweenHelper.BuildMissTickerTrack(__instance, totalTime);

            if (IsDebugEnabled)
                Log.Debug("[PiercingProjectile][StraightTween] Invoking CreateTouchThroughFragileObjectsTimeline...");

            var touchFragileObjects = (Timeline) PiercingTweenHelper.CreateFragileTimeline
                .Invoke(__instance, new object[] { totalTime });

            if (IsDebugEnabled)
                Log.Debug("[PiercingProjectile][StraightTween] Fragile timeline created.");

            var piercingDamageTrack = PiercingTweenHelper.BuildPiercingDamageTrack(
                __instance, piercingData, totalTime);

            // Capture for closure logging
            var capturedShotIndex = __instance.IndexInBurst;
            var capturedEntityId = __instance.ProjectileEntity?.ID ?? -1;

            __result = Timeline.CreateSequence()
                .Push(() => {
                    target.SetActive(true);
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][StraightTween][Shot#{capturedShotIndex + 1}][E:{capturedEntityId}] " +
                                 "Tween STARTED (GO activated).");
                })
                .BeginParallel()
                .Push(showMissedMarkers)
                .Push(touchFragileObjects)
                .Push(piercingDamageTrack)
                .Push(__instance.ProjectileEntity
                    .TweenTransformationXYZ(piercingData.FinalExitPoint, totalTime)
                    .Ease(TweenEquations.easeNone))
                .End()
                .Push(() => {
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][StraightTween][Shot#{capturedShotIndex + 1}][E:{capturedEntityId}] " +
                                 "Tween COMPLETED (parallel group finished). Impact event should fire next.");
                });

            if (IsInfoEnabled)
                Log.Info($"[PiercingProjectile][StraightTween] Tween assembled (parallel: missMarkers + fragile + " +
                         $"pierceDamage + movement). Returning false to skip vanilla.");

            return false;
        }
    }

    [HarmonyPatch(typeof(LineProjectile), "CreateTween")]
    public static class CreateTweenLinePatch
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;
        private static readonly bool IsDebugEnabled = Log.IsDebugEnabled;

        [HarmonyPrefix]
        public static bool Prefix(LineProjectile __instance, GameObject target, ref IBaseTween __result)
        {
            if (!PiercingDataStore.TryGet(__instance, out var piercingData))
            {
                if (IsDebugEnabled)
                    Log.Debug("[PiercingProjectile][LineTween] No piercing data, falling through to vanilla.");
                return true;
            }

            float extendedDistance = (piercingData.FinalExitPoint - __instance.Start).magnitude;
            float totalTime = Math.Min(GroundCombatConstants.PROJECTILE_MAX_ANIMATION_TIME,
                extendedDistance * __instance.TimePerTile);

            if (IsInfoEnabled)
            {
                Log.Info($"[PiercingProjectile][LineTween] Building extended laser tween. " +
                         $"extendedDist={extendedDistance:F1}, totalTime={totalTime:F2}s, " +
                         $"targets={piercingData.Targets.Count}");
            }

            var showMissedMarkers = PiercingTweenHelper.BuildMissTickerTrack(__instance, totalTime);
            var touchFragileObjects = (Timeline) PiercingTweenHelper.CreateFragileTimeline
                .Invoke(__instance, new object[] { totalTime });
            var piercingDamageTrack = PiercingTweenHelper.BuildPiercingDamageTrack(
                __instance, piercingData, totalTime);

            var capturedShotIndex = __instance.IndexInBurst;
            var capturedEntityId = __instance.ProjectileEntity?.ID ?? -1;

            __result = Timeline.CreateSequence()
                .OnStart((a) =>
                {
                    target.SetActive(true);
                    var animator = target.GetComponent<Animator>();
                    if (animator != null)
                    {
                        animator.SetTrigger("start");
                    }
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][LineTween][Shot#{capturedShotIndex + 1}][E:{capturedEntityId}] " +
                                 "Tween STARTED.");
                })
                .BeginParallel()
                .Push(touchFragileObjects)
                .Push(showMissedMarkers)
                .Push(piercingDamageTrack)
                .End()
                .Push(() => {
                    if (IsInfoEnabled)
                        Log.Info($"[PiercingProjectile][LineTween][Shot#{capturedShotIndex + 1}][E:{capturedEntityId}] " +
                                 "Tween COMPLETED. Impact event should fire next.");
                });

            if (IsInfoEnabled)
                Log.Info($"[PiercingProjectile][LineTween] Laser tween assembled (parallel: fragile + " +
                         $"missMarkers + pierceDamage). Returning false to skip vanilla.");

            return false;
        }
    }
}
