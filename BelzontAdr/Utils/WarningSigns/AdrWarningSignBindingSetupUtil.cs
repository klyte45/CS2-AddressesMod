using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Collections;
using Unity.Entities;

namespace BelzontAdr.Utils.WarningSigns
{
    public static class AdrWarningSignBindingSetupUtil
    {
        private static readonly Regex s_prefixRegex = new(@"^\[(\d+)\]", RegexOptions.Compiled);

        public static IEnumerable<MbstWarningSignCode> EnumerateShippedV1Codes()
        {
            foreach (MbstWarningSignCode code in Enum.GetValues(typeof(MbstWarningSignCode)))
            {
                int intCode = (int)code;
                if (MbstWarningSignRegistry.IsShippedV1Code(intCode))
                {
                    yield return code;
                }
            }
        }

        public static bool TryGetFirstPresetForSignCode(
            IReadOnlyList<AggregateMarkerModelPreset> catalog,
            int signCode,
            out Colossal.Hash128 presetId)
        {
            presetId = default;
            for (int i = 0; i < catalog.Count; i++)
            {
                string name = catalog[i].displayName?.Trim() ?? string.Empty;
                var match = s_prefixRegex.Match(name);
                if (match.Success
                    && int.TryParse(match.Groups[1].Value, out int parsed)
                    && parsed == signCode)
                {
                    presetId = catalog[i].id;
                    return presetId != default;
                }
            }

            return false;
        }

        public static int SetupWithFirstOnAggregate(
            EntityManager entityManager,
            Entity aggregate,
            IReadOnlyList<AggregateMarkerModelPreset> catalog)
        {
            if (aggregate == Entity.Null
                || !entityManager.Exists(aggregate)
                || !entityManager.HasBuffer<ADRNameAggregateWarningSignBinding>(aggregate))
            {
                return 0;
            }

            var bindings = entityManager.GetBuffer<ADRNameAggregateWarningSignBinding>(aggregate, true);
            int bound = 0;
            foreach (MbstWarningSignCode code in EnumerateShippedV1Codes())
            {
                if (!TryGetFirstPresetForSignCode(catalog, (int)code, out Colossal.Hash128 presetId))
                {
                    continue;
                }

                AdrWarningSignRulesUtil.SetBinding(ref bindings, (int)code, presetId);
                bound++;
            }

            return bound;
        }

        public static void RemoveAllBindings(EntityManager entityManager, Entity aggregate)
        {
            if (aggregate == Entity.Null
                || !entityManager.Exists(aggregate)
                || !entityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
            {
                return;
            }

            for (int i = 0; i < bindings.Length; i++)
            {
                bindings[i] = new ADRNameAggregateWarningSignBinding(bindings[i].signCode, default);
            }
        }

        public static int ApplySetupWithFirstOnAllHighways(
            EntityManager entityManager,
            IReadOnlyList<AggregateMarkerModelPreset> catalog)
        {
            var query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ADRNameAggregate>(),
                ComponentType.ReadOnly<ADRNameAggregateHighwayData>());
            int total = 0;
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity aggregate = entities[i];
                if (!entityManager.HasBuffer<ADRNameAggregateWarningSignBinding>(aggregate))
                {
                    continue;
                }

                if (entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                    && highway.highwayDataId == default)
                {
                    continue;
                }

                total += SetupWithFirstOnAggregate(entityManager, aggregate, catalog);
                AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(entityManager, aggregate);
            }

            query.Dispose();
            return total;
        }

        public static int RemoveAllBindingsOnAllHighways(EntityManager entityManager)
        {
            var query = entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<ADRNameAggregate>(),
                ComponentType.ReadOnly<ADRNameAggregateHighwayData>());
            int count = 0;
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity aggregate = entities[i];
                if (!entityManager.HasBuffer<ADRNameAggregateWarningSignBinding>(aggregate))
                {
                    continue;
                }

                if (entityManager.TryGetComponent(aggregate, out ADRNameAggregateHighwayData highway)
                    && highway.highwayDataId == default)
                {
                    continue;
                }

                RemoveAllBindings(entityManager, aggregate);
                AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(entityManager, aggregate);
                count++;
            }

            query.Dispose();
            return count;
        }

        public static List<AggregateMarkerModelPreset> FilterPresetsForSignCode(
            IReadOnlyList<AggregateMarkerModelPreset> catalog,
            int signCode)
        {
            var result = new List<AggregateMarkerModelPreset>();
            for (int i = 0; i < catalog.Count; i++)
            {
                if (AdrWarningSignPresetNaming.TryParseSignCodeFromDisplayName(
                        catalog[i].displayName,
                        out MbstWarningSignCode parsed)
                    && (int)parsed == signCode)
                {
                    result.Add(catalog[i]);
                }
            }

            return result;
        }
    }
}