using System.Reflection;
using Artitas;
using Artitas.Utils;
using Common;
using HarmonyLib;
using log4net;
using Xenonauts.GroundCombat.Abilities.Shoot;
using Xenonauts.GroundCombat.Events;

namespace TinyBit.PiercingProjectile.Patches
{
    /// <summary>
    /// Diagnostic Harmony patches for debugging projectile lifecycle issues.
    /// These patch vanilla methods to log when impact events are created and
    /// when projectiles are cleaned up, allowing us to count and correlate.
    ///
    /// These patches can be removed once the piercing mechanic is stable.
    /// </summary>

    [HarmonyPatch(typeof(Projectile), "CreateImpactEvent")]
    public static class CreateImpactEventDiagnostic
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;

        [HarmonyPostfix]
        public static void Postfix(Projectile __instance, ProjectileEvent __result)
        {
            if (!IsInfoEnabled) return;

            var isHit = __result is ProjectileImpactReport;
            var isMiss = __result is ProjectileMissEvent;
            var entityId = __instance.ProjectileEntity?.ID ?? -1;
            var impactEntityId = __instance.ImpactEntity?.ID ?? -1;
            var impactAlive = __instance.ImpactEntity?.IsAlive() ?? false;
            var impactHasAddr = __instance.ImpactEntity?.HasAddress() ?? false;
            var hasPiercing = PiercingDataStore.TryGet(__instance, out _);

            Log.Info($"[PiercingProjectile][Lifecycle] CreateImpactEvent called: " +
                     $"projectileEntity={entityId}, shot#{__instance.IndexInBurst + 1}, " +
                     $"result={__instance.Result}, " +
                     $"impactEntity={impactEntityId} (alive={impactAlive}, hasAddr={impactHasAddr}), " +
                     $"eventType={(isHit ? "ImpactReport" : isMiss ? "MissEvent" : __result?.GetType().Name ?? "null")}, " +
                     $"hasPiercingData={hasPiercing}");
        }
    }

    [HarmonyPatch(typeof(Projectile), "CreateTween")]
    public static class CreateTweenStartDiagnostic
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private static readonly bool IsInfoEnabled = Log.IsInfoEnabled;

        [HarmonyPrefix]
        public static void Prefix(Projectile __instance)
        {
            if (!IsInfoEnabled) return;

            var entityId = __instance.ProjectileEntity?.ID ?? -1;
            Log.Info($"[PiercingProjectile][Lifecycle] CreateTween ENTER: " +
                     $"projectileEntity={entityId}, shot#{__instance.IndexInBurst + 1}, " +
                     $"type={__instance.GetType().Name}, " +
                     $"hasPiercingData={PiercingDataStore.TryGet(__instance, out _)}");
        }
    }
}
