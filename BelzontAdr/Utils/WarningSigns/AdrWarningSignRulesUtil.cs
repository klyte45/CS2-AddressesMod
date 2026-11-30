using BelzontAdr;
using Colossal.Entities;
using Unity.Entities;

namespace BelzontAdr.Utils.WarningSigns
{
    public static class AdrWarningSignRulesUtil
    {
        public static bool TryGetBindingPresetId(
            EntityManager em,
            Entity aggregate,
            MbstWarningSignCode signCode,
            out Colossal.Hash128 presetId)
        {
            presetId = default;
            if (!em.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
            {
                return false;
            }

            int code = (int)signCode;
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].signCode != code)
                {
                    continue;
                }

                presetId = bindings[i].presetId;
                return bindings[i].IsEnabled;
            }

            return false;
        }

        public static bool HasAnyEnabledBinding(EntityManager em, Entity aggregate)
        {
            if (!em.TryGetBuffer(aggregate, true, out DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings))
            {
                return false;
            }

            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].IsEnabled)
                {
                    return true;
                }
            }

            return false;
        }

        public static void SetBinding(ref DynamicBuffer<ADRNameAggregateWarningSignBinding> bindings, int signCode, Colossal.Hash128 presetId)
        {
            for (int i = 0; i < bindings.Length; i++)
            {
                if (bindings[i].signCode != signCode)
                {
                    continue;
                }

                bindings[i] = new ADRNameAggregateWarningSignBinding(signCode, presetId);
                return;
            }

            bindings.Add(new ADRNameAggregateWarningSignBinding(signCode, presetId));
        }
    }
}