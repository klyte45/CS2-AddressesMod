using BelzontAdr.Psl;
using Colossal.Entities;
using Unity.Entities;

namespace BelzontAdr
{
    [ModFormulaCategory("K45::ADR.formulaCategory[trafficSignMarker]")]
    public static class AdrTrafficSignMarkerWEFn
    {
        private static bool TryGetData(Entity marker, out ADRTrafficSignMarkerData data)
        {
            data = default;
            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            return em.Exists(marker) && em.TryGetComponent(marker, out data);
        }

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static int GetTrafficSignGroup(Entity marker)
            => TryGetData(marker, out var data) ? (int)data.group : (int)TrafficSignGroup.None;

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static int GetMbstWarningSignCode(Entity marker)
            => TryGetData(marker, out var data) ? (int)data.signCode : (int)MbstWarningSignCode.None;

        [ModFormula(typeof(float), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static float GetDistanceToConditionMeters(Entity marker)
            => TryGetData(marker, out var data) ? data.distanceToConditionMeters : 0f;

        [ModFormula(typeof(float), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static float GetDistanceToConditionEndMeters(Entity marker)
            => TryGetData(marker, out var data) ? data.distanceToConditionEndMeters : 0f;

        [ModFormula(typeof(float), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static float GetConditionExtentMeters(Entity marker)
            => TryGetData(marker, out var data) ? data.ConditionExtentMeters : 0f;

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.TrafficSignMarkerMetadata,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static int GetTrafficSignAnchorKind(Entity marker)
            => TryGetData(marker, out var data) ? (int)data.anchorKind : (int)TrafficSignAnchorKind.ChainMeter;
    }
}