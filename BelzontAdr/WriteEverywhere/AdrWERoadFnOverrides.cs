using Belzont.Utils;
using HarmonyLib;
using System.Reflection;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Soft-dep Harmony prefixes on Write Everywhere <c>WERoadFn</c> builtins.
    /// Vanilla defaults stay in WE; Addresses prefers ADR naming hosts when an edge is linked.
    /// </summary>
    internal static class AdrWERoadFnOverrides
    {
        public static void TryPatch(Assembly weAssembly, Harmony harmony)
        {
            var weRoadFn = weAssembly.GetType("BelzontWE.Builtin.WERoadFn");
            if (weRoadFn is null)
            {
                LogUtils.DoWarnLog("WERoadFn not found; skipping GetRoadNamingAggregate override.");
                return;
            }

            var target = weRoadFn.GetMethod(
                "GetRoadNamingAggregate",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(Entity) },
                null);
            if (target is null)
            {
                LogUtils.DoWarnLog("WERoadFn.GetRoadNamingAggregate not found (Write Everywhere too old?); skipping override.");
                return;
            }

            var prefix = typeof(AdrWERoadFnOverrides).GetMethod(nameof(GetRoadNamingAggregate_Prefix), RedirectorUtils.allFlags);
            harmony.Patch(target, prefix: new HarmonyMethod(prefix));
        }

        /// <summary>Prefer ADR name-aggregate when linked; otherwise leave WE vanilla (<see cref="Game.Net.Aggregated"/>).</summary>
        private static bool GetRoadNamingAggregate_Prefix(Entity reference, ref Entity __result)
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world is null || reference == Entity.Null)
                return true;

            var em = world.EntityManager;
            if (!em.Exists(reference))
                return true;

            if (AdrRoadAddressNumbering.TryGetAdrAggregate(em, reference, out var adrAggregate))
            {
                __result = adrAggregate;
                return false;
            }

            return true;
        }
    }
}
