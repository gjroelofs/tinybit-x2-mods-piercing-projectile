using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Artitas;
using Artitas.Utils;
using Common.Content;
using Common.Modding;
using HarmonyLib;
using log4net;

namespace TinyBit.PiercingProjectile
{
    public class PiercingModLifecycle : IModLifecycle
    {
        private static readonly ILog Log = ArtitasLogger.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);

        public void Create(Mod mod, Harmony patcher)
        {
            Log.Info("[PiercingProjectile] Mod loaded — piercing projectile patches applied.");
        }

        public void Destroy()
        {
            Log.Info("[PiercingProjectile] Mod unloaded.");
        }

        public void OnWorldCreate(IModLifecycle.Section section, WeakReference<World> worldRef)
        {
            if (section != IModLifecycle.Section.GroundCombat) return;
            if (!worldRef.TryGetTarget(out var world)) return;

            world.RegisterSystem<PiercingProjectileSystem>();
            Log.Info("[PiercingProjectile] PiercingProjectileSystem registered in Ground Combat.");
        }

        public IEnumerable<Descriptor> GetRequiredAssets(IModLifecycle.Section section)
        {
            return Enumerable.Empty<Descriptor>();
        }

        public void OnWorldDispose(IModLifecycle.Section section, WeakReference<World> worldRef) { }
    }
}
