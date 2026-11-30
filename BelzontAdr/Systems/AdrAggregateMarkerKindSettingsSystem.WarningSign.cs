using BelzontAdr.Utils.AggregateMarker;
using Belzont.Utils;
using Colossal.Entities;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using BelzontAdr.Utils.WarningSigns;

namespace BelzontAdr
{
    public partial class AdrAggregateMarkerKindSettingsSystem
    {
        public TrafficSignReferenceSystem TrafficSignReferenceSystem => m_trafficSignReferenceSystem;

        public void MarkAllHighwaysDirtyForWarningSignCatalog()
        {
            var query = GetEntityQuery(
                ComponentType.ReadOnly<ADRNameAggregate>(),
                ComponentType.ReadOnly<ADRNameAggregateWarningSignBinding>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, entities[i]);
            }
        }

        private void RegisterWarningSignBinders(Action<string, Delegate> callBinder)
        {
            callBinder($"{PREFIX}getReferenceSystem", GetReferenceSystemUi);
            callBinder($"{PREFIX}setReferenceSystem", SetReferenceSystemUi);
            callBinder($"{PREFIX}setupWarningSignsWithFirst", SetupWarningSignsWithFirstUi);
            callBinder($"{PREFIX}removeAllWarningSignBindings", RemoveAllWarningSignBindingsUi);
            callBinder($"{PREFIX}listWarningSignBindingRows", ListWarningSignBindingRowsUi);
            callBinder($"{PREFIX}setWarningSignBinding", SetWarningSignBindingUi);
            callBinder($"{PREFIX}applySetupWithFirstOnAllHighways", ApplySetupWithFirstOnAllHighwaysUi);
            callBinder($"{PREFIX}removeAllWarningSignBindingsAllHighways", RemoveAllWarningSignBindingsAllHighwaysUi);
            callBinder($"{PREFIX}listWarningSignCatalogCodes", ListWarningSignCatalogCodesUi);
        }

        private int GetReferenceSystemUi() => (int)m_trafficSignReferenceSystem;

        private bool SetReferenceSystemUi(int systemByte)
        {
            if (!Enum.IsDefined(typeof(TrafficSignReferenceSystem), (byte)systemByte))
            {
                return false;
            }

            m_trafficSignReferenceSystem = (TrafficSignReferenceSystem)systemByte;
            return true;
        }

        public int SetupWarningSignsWithFirstForEntity(Entity aggregate)
            => SetupWarningSignsWithFirstUi(aggregate);

        public bool RemoveAllWarningSignBindingsForEntity(Entity aggregate)
            => RemoveAllWarningSignBindingsUi(aggregate);

        public bool SetWarningSignBindingForEntity(Entity aggregate, int signCode, string presetIdText)
            => SetWarningSignBindingUi(aggregate, signCode, presetIdText);

        private int SetupWarningSignsWithFirstUi(Entity aggregate)
        {
            if (!EntityManager.Exists(aggregate))
            {
                return 0;
            }

            EnsureWarningSignCatalogExists();
            int bound = AdrWarningSignBindingSetupUtil.SetupWithFirstOnAggregate(
                EntityManager,
                aggregate,
                GetCatalogList(AdrAggregateMarkerKind.WarningSign));
            if (bound > 0)
            {
                AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, aggregate);
            }

            return bound;
        }

        private bool RemoveAllWarningSignBindingsUi(Entity aggregate)
        {
            if (!EntityManager.Exists(aggregate))
            {
                return false;
            }

            AdrWarningSignBindingSetupUtil.RemoveAllBindings(EntityManager, aggregate);
            AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, aggregate);
            return true;
        }

        private int ApplySetupWithFirstOnAllHighwaysUi()
        {
            EnsureWarningSignCatalogExists();
            return AdrWarningSignBindingSetupUtil.ApplySetupWithFirstOnAllHighways(
                EntityManager,
                GetCatalogList(AdrAggregateMarkerKind.WarningSign));
        }

        private int RemoveAllWarningSignBindingsAllHighwaysUi()
            => AdrWarningSignBindingSetupUtil.RemoveAllBindingsOnAllHighways(EntityManager);

        private bool SetWarningSignBindingUi(Entity aggregate, int signCode, string presetIdText)
        {
            if (!EntityManager.Exists(aggregate)
                || !MbstWarningSignRegistry.IsShippedV1Code(signCode)
                || !EntityManager.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
            {
                return false;
            }

            Colossal.Hash128 presetId = default;
            if (!string.IsNullOrWhiteSpace(presetIdText))
            {
                if (!Colossal.Hash128.TryParse(presetIdText, out presetId))
                {
                    return false;
                }

                if (presetId != default
                    && !TryGetPresetIndex(AdrAggregateMarkerKind.WarningSign, presetId, out _))
                {
                    return false;
                }
            }

            AdrWarningSignRulesUtil.SetBinding(ref bindings, signCode, presetId);
            AdrAggregateMarkerDirtyUtil.MarkMarkersDirty(EntityManager, aggregate);
            return true;
        }

        public WarningSignBindingRowUi[] ListWarningSignBindingRowsForEntity(Entity aggregate)
            => ListWarningSignBindingRowsUi(aggregate);

        private WarningSignBindingRowUi[] ListWarningSignBindingRowsUi(Entity aggregate)
        {
            EnsureWarningSignCatalogExists();
            var catalog = GetCatalogList(AdrAggregateMarkerKind.WarningSign);
            var rows = new List<WarningSignBindingRowUi>();

            DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings = default;
            bool hasBindings = EntityManager.Exists(aggregate)
                && EntityManager.TryGetBuffer(aggregate, true, out bindings);

            foreach (MbstWarningSignCode code in AdrWarningSignBindingSetupUtil.EnumerateShippedV1Codes())
            {
                int signCode = (int)code;
                Colossal.Hash128 presetId = default;
                if (hasBindings)
                {
                    for (int i = 0; i < bindings.Length; i++)
                    {
                        if (bindings[i].signCode == signCode)
                        {
                            presetId = bindings[i].presetId;
                            break;
                        }
                    }
                }

                var filtered = AdrWarningSignBindingSetupUtil.FilterPresetsForSignCode(catalog, signCode);
                var presetOptions = new AggregateMarkerModelPreset.PresetSummaryUi[filtered.Count];
                for (int p = 0; p < filtered.Count; p++)
                {
                    presetOptions[p] = ToPresetSummaryUi(filtered[p], AdrAggregateMarkerKind.WarningSign);
                }

                rows.Add(new WarningSignBindingRowUi
                {
                    signCode = signCode,
                    enumName = code.ToString(),
                    referenceLabel = AdrWarningSignReferenceUtil.FormatSignCodeLabel(signCode, m_trafficSignReferenceSystem),
                    glossaryKey = $"glossary.mbstWarning.{code}",
                    presetId = presetId.ToString(),
                    enabled = presetId != default,
                    presetOptions = presetOptions,
                });
            }

            return rows.ToArray();
        }

        private AggregateMarkerModelPreset.PresetSummaryUi ToPresetSummaryUi(
            AggregateMarkerModelPreset preset,
            AdrAggregateMarkerKind kind)
        {
            string formatted = null;
            if (kind == AdrAggregateMarkerKind.WarningSign)
            {
                formatted = AdrWarningSignReferenceUtil.FormatPresetLabel(preset.displayName, m_trafficSignReferenceSystem);
            }

            return preset.ToSummaryUi(formatted);
        }

        private void AfterWarningSignCatalogMutation()
        {
            m_dirty = true;
            MarkAllHighwaysDirtyForWarningSignCatalog();
        }

        private static string CreateWarningSignFactoryDisplayName()
            => AdrWarningSignPresetNaming.ComposeDisplayName(
                MbstWarningSignCode.A1a_CurvaAcentuadaEsquerda,
                string.Empty);

        private WarningSignCatalogCodeUi[] ListWarningSignCatalogCodesUi()
        {
            var rows = new List<WarningSignCatalogCodeUi>();
            foreach (MbstWarningSignCode code in AdrWarningSignBindingSetupUtil.EnumerateShippedV1Codes())
            {
                int signCode = (int)code;
                rows.Add(new WarningSignCatalogCodeUi
                {
                    signCode = signCode,
                    referenceLabel = AdrWarningSignReferenceUtil.FormatSignCodeLabel(signCode, m_trafficSignReferenceSystem),
                    glossaryKey = $"glossary.mbstWarning.{code}",
                });
            }

            return rows.ToArray();
        }

        public class WarningSignCatalogCodeUi
        {
            public int signCode;
            public string referenceLabel;
            public string glossaryKey;
        }

        public class WarningSignBindingRowUi
        {
            public int signCode;
            public string enumName;
            public string referenceLabel;
            public string glossaryKey;
            public string presetId;
            public bool enabled;
            public AggregateMarkerModelPreset.PresetSummaryUi[] presetOptions;
        }
    }
}