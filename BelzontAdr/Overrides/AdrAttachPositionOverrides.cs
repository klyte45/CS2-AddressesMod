using Belzont.Utils;
using Game.Common;
using Game.Objects;
using HarmonyLib;
using System.Reflection;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Owned aggregate markers keep <see cref="Attached"/> for WE sibling formulas, but must not be
    /// snapped by <see cref="AttachPositionSystem"/> (that rewrites Transform to placeable road rules).
    /// Rebuilds the system's Updated+Attached query to also exclude <see cref="ADRNameAggregateOwnedMarker"/>.
    /// </summary>
    public class AdrAttachPositionOverrides : Redirector, IRedirectable
    {
        private static readonly FieldInfo s_updateQueryField =
            AccessTools.Field(typeof(AttachPositionSystem), "m_UpdateQuery");

        private static readonly MethodInfo s_getEntityQuery = AccessTools.Method(
            typeof(ComponentSystemBase),
            "GetEntityQuery",
            new[] { typeof(ComponentType[]) });

        public void DoPatches(World world)
        {
            if (s_updateQueryField == null || s_getEntityQuery == null)
            {
                LogUtils.DoErrorLog("[AdrAttachPositionOverrides] AttachPositionSystem.m_UpdateQuery / GetEntityQuery not found — skip.");
                return;
            }

            var onCreate = typeof(AttachPositionSystem).GetMethod("OnCreate", RedirectorUtils.allFlags);
            if (onCreate == null)
            {
                LogUtils.DoErrorLog("[AdrAttachPositionOverrides] AttachPositionSystem.OnCreate not found — skip.");
                return;
            }

            AddRedirect(onCreate, null, GetType().GetMethod(nameof(OnCreate_Postfix), RedirectorUtils.allFlags));

            // World may already have created the system before this redirector ran.
            RebuildUpdateQuery(world.GetOrCreateSystemManaged<AttachPositionSystem>());
        }

        private static void OnCreate_Postfix(AttachPositionSystem __instance)
            => RebuildUpdateQuery(__instance);

        private static void RebuildUpdateQuery(AttachPositionSystem system)
        {
            if (system == null || s_updateQueryField == null || s_getEntityQuery == null)
            {
                return;
            }

            var query = (EntityQuery)s_getEntityQuery.Invoke(system, new object[]
            {
                new ComponentType[]
                {
                    ComponentType.ReadOnly<Updated>(),
                    ComponentType.ReadOnly<Attached>(),
                    ComponentType.Exclude<Deleted>(),
                    ComponentType.Exclude<ADRNameAggregateOwnedMarker>(),
                }
            });
            s_updateQueryField.SetValue(system, query);
        }
    }
}
