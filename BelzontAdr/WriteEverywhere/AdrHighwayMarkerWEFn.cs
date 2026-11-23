using Belzont.Utils;
using BelzontAdr.Psl;
using Colossal.Entities;
using Game.Common;
using Game.Objects;
using Game.Tools;
using System.Text;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// WE formulae entry points for highway markers.
    /// Resolve path: owned marker edge/curve (or manual <see cref="Attached"/>) → aggregate highway → registry.
    /// Markers stay visual-only; route/mileage/direction are not read from <see cref="ADRHighwayMarkerData"/>.
    /// </summary>
    [ModFormulaCategory("K45::ADR.formulaCategory[highwayMarker]")]
    public static class AdrHighwayMarkerWEFn
    {
        private static AdrHighwayRoutesSystem m_highwayRoutes;
        private static AdrMainSystem m_adrMain;

        private static AdrHighwayRoutesSystem HighwayRoutes =>
            m_highwayRoutes ??= World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<AdrHighwayRoutesSystem>();

        private static AdrMainSystem AdrMain =>
            m_adrMain ??= World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<AdrMainSystem>();

        /// <summary>
        /// Shared resolve used by WE formulae and <see cref="Bridge.RoadMarkerInfoBridge"/>.
        /// </summary>
        public static bool TryResolveAdrHighwayFromMarker(
            Entity marker,
            out Entity attachedEdge,
            out float curvePos,
            out Entity adrAggregate,
            out ADRNameAggregateHighwayData highway)
        {
            attachedEdge = Entity.Null;
            curvePos = 0f;
            adrAggregate = Entity.Null;
            highway = default;

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (!TryGetMarkerNetAttachment(em, marker, out attachedEdge, out curvePos, out var ownedAggregate))
            {
                return false;
            }

            if (ownedAggregate != Entity.Null && em.Exists(ownedAggregate))
            {
                adrAggregate = ownedAggregate;
                return em.TryGetComponent(adrAggregate, out highway);
            }

            if (!AdrRoadAddressNumbering.TryGetAdrAggregate(em, attachedEdge, out adrAggregate)
                || !em.TryGetComponent(adrAggregate, out highway))
            {
                return false;
            }

            return true;
        }

        [ModFormula(typeof(Colossal.Hash128), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static Colossal.Hash128 GetHighwayDataId(Entity marker)
            => TryResolveAdrHighwayFromMarker(marker, out _, out _, out _, out var highway)
                ? highway.highwayDataId
                : default;

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static int GetRouteDirection(Entity marker)
            => TryResolveAdrHighwayFromMarker(marker, out _, out _, out _, out var highway)
                ? (int)highway.routeDirection
                : (int)ADRNameAggregateHighwayData.RouteDirection.NONE;

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static string GetRoutePrefix(Entity marker)
        {
            var id = GetHighwayDataId(marker);
            return id == default
                ? string.Empty
                : HighwayRoutes.TryGetHighwayData(id, out var data) ? data.prefix ?? string.Empty : string.Empty;
        }

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static string GetRouteSuffix(Entity marker)
        {
            var id = GetHighwayDataId(marker);
            return id == default
                ? string.Empty
                : HighwayRoutes.TryGetHighwayData(id, out var data) ? data.suffix ?? string.Empty : string.Empty;
        }

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static string GetRouteFullName(Entity marker)
        {
            var id = GetHighwayDataId(marker);
            return id == default
                ? string.Empty
                : HighwayRoutes.TryGetHighwayData(id, out var data) ? data.name ?? string.Empty : string.Empty;
        }

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.GameLocale,
        })]
        public static string GetRouteDirectionLabel(Entity marker)
        {
            if (!TryResolveAdrHighwayFromMarker(marker, out _, out _, out _, out var highway)
                || highway.routeDirection == ADRNameAggregateHighwayData.RouteDirection.NONE)
            {
                return string.Empty;
            }

            return LocalizationExtensions.Translate($"K45::ADR.vuio[RouteDirection.{highway.routeDirection}]");
        }

        /// <summary>
        /// Formatted mileage at the marker attachment point (game unit system), or empty when not on an ADR highway.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
            AdrUpdateGroups.WeFormatCulture,
        })]
        public static string GetMileageLabel(Entity marker)
        {
            if (!TryResolveAdrHighwayFromMarker(marker, out var edge, out var curvePos, out _, out _))
            {
                return string.Empty;
            }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (!AdrRoadAddressNumbering.TryGetDistanceAlongAdr(
                    em, AdrMain, HighwayRoutes, edge, curvePos, out float distanceAlong, out var hwCtx))
            {
                return string.Empty;
            }

            bool freedom = AdrRoadAddressNumbering.IsFreedomUnitSystem();
            float metersPerMajor = freedom ? (AdrRoadAddressNumbering.HalfMileMeters * 2f) : 1000f;
            float major = AdrRoadAddressNumbering.ComputeMileageMajorUnits(distanceAlong, hwCtx, metersPerMajor);
            return AdrRoadAddressNumbering.FormatMileageLabel(freedom, major);
        }

        /// <summary>
        /// Compact multi-line summary for ORIGINAL display: route id, mileage, direction.
        /// Empty lines omitted when ADR highway context is missing.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
            AdrUpdateGroups.GameLocale,
            AdrUpdateGroups.WeFormatCulture,
        })]
        public static string GetHighwaySummary(Entity marker)
        {
            var sb = new StringBuilder(64);
            string prefix = GetRoutePrefix(marker);
            string suffix = GetRouteSuffix(marker);
            string routeLine = $"{prefix}{suffix}".Trim();
            if (string.IsNullOrEmpty(routeLine))
            {
                routeLine = GetRouteFullName(marker);
            }

            if (!string.IsNullOrEmpty(routeLine))
            {
                sb.Append(routeLine);
            }

            string mileage = GetMileageLabel(marker);
            if (!string.IsNullOrEmpty(mileage))
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(mileage);
            }

            string direction = GetRouteDirectionLabel(marker);
            if (!string.IsNullOrEmpty(direction))
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(direction);
            }

            return sb.Length > 0 ? sb.ToString() : string.Empty;
        }

        private static bool TryGetMarkerNetAttachment(
            EntityManager em,
            Entity marker,
            out Entity edge,
            out float curvePos,
            out Entity ownedAggregate)
        {
            edge = Entity.Null;
            curvePos = 0f;
            ownedAggregate = Entity.Null;

            if (em.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                && owned.m_Aggregate != Entity.Null
                && em.Exists(owned.m_Aggregate))
            {
                ownedAggregate = owned.m_Aggregate;
                edge = owned.m_Edge;
                curvePos = owned.m_CurvePosition;
                if (edge == Entity.Null && em.TryGetComponent(marker, out Owner owner))
                {
                    edge = owner.m_Owner;
                }

                if (edge != Entity.Null)
                {
                    if (em.TryGetComponent(edge, out Temp tempOwned) && tempOwned.m_Original != Entity.Null)
                    {
                        edge = tempOwned.m_Original;
                    }

                    if (em.Exists(edge))
                    {
                        return true;
                    }
                }
            }

            if (!em.TryGetComponent<Attached>(marker, out var attached) || attached.m_Parent == Entity.Null)
            {
                return false;
            }

            edge = attached.m_Parent;
            curvePos = attached.m_CurvePosition;
            if (em.TryGetComponent(edge, out Temp temp) && temp.m_Original != Entity.Null)
            {
                edge = temp.m_Original;
            }

            return em.Exists(edge);
        }
    }
}
