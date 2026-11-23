using Belzont.Utils;
using BridgeWE;
using System;
using System.Reflection;
using Unity.Entities;

namespace BelzontAdr.Psl
{
    public static class AdrPslRegistration
    {
        public static void Register()
        {
            try
            {
                var asm = typeof(AddressesCs2Mod).Assembly;
                if (!WEUpdateGroupBridge.RegisterUpdateGroupNamespace(asm, AdrUpdateGroups.Namespace))
                {
                    LogUtils.DoWarnLog($"PSL: failed to claim namespace 0x{AdrUpdateGroups.Namespace:X4}");
                    return;
                }

                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.RoadMarkerParams, AdrUpdateGroups.HexKey(AdrUpdateGroups.RoadMarkerParams));
                WEUpdateGroupBridge.RegisterUpdateGroup(asm, AdrUpdateGroups.HighwayRouteNaming, AdrUpdateGroups.HexKey(AdrUpdateGroups.HighwayRouteNaming));

                RegisterFormulas(asm);
            }
            catch (NotImplementedException)
            {
                LogUtils.DoWarnLog("PSL: UpdateGroupBridge not patched (Write Everywhere too old?); skipping registration.");
            }
            catch (Exception ex)
            {
                LogUtils.DoWarnLog($"PSL: registration failed: {ex.Message}");
            }
        }

        public static void Refresh(params uint[] groups)
        {
            try { WEUpdateGroupBridge.RefreshGroup(groups); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        public static void RefreshMarkerParams(Entity subject)
        {
            try { WEUpdateGroupBridge.RefreshGroup(subject, AdrUpdateGroups.RoadMarkerParams); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        public static void RefreshHighwayRouteNaming()
            => Refresh(AdrUpdateGroups.HighwayRouteNaming);

        public static void RefreshBuildingAddress()
            => Refresh(AdrUpdateGroups.BuildingAddress);

        public static void RefreshRoadAggregation(Entity edge)
        {
            try { WEUpdateGroupBridge.RefreshGroup(edge, AdrUpdateGroups.RoadAggregation); }
            catch (NotImplementedException) { /* WE too old */ }
        }

        private static void RegisterFormulas(Assembly assembly)
        {
            foreach (var type in assembly.GetTypes())
            {
                var cat = type.GetCustomAttribute<ModFormulaCategoryAttribute>();
                if (cat == null) continue;
                if (!WEUpdateGroupBridge.RegisterFormulaUtilityClass(type, cat.Category)) continue;

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    var formula = method.GetCustomAttribute<ModFormulaAttribute>();
                    if (formula == null) continue;
                    WEUpdateGroupBridge.RegisterFormulaRequiredUpdateGroups(method, formula.RequiredUpdateGroups ?? Array.Empty<uint>());
                }
            }
        }
    }
}
