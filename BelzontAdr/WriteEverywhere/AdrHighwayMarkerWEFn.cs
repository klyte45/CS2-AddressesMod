using Belzont.Utils;
using BelzontAdr.Psl;
using BelzontAdr.Utils.AggregateMarker;
using Colossal.Entities;
using Game.Common;
using Game.Objects;
using Game.Tools;
using Game.UI;
using System;
using System.Collections.Generic;
using System.Text;
using Unity.Entities;
using Unity.Mathematics;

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
        private static NameSystem m_nameSystem;

        private static AdrHighwayRoutesSystem HighwayRoutes =>
            m_highwayRoutes ??= World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<AdrHighwayRoutesSystem>();

        private static AdrMainSystem AdrMain =>
            m_adrMain ??= World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<AdrMainSystem>();

        private static NameSystem Names =>
            m_nameSystem ??= World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<NameSystem>();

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
            => (int)GetEffectiveRouteDirection(marker);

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

        /// <summary>
        /// Registry route code as <c>prefix-suffix</c> when both parts exist; otherwise the non-empty part alone.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
        })]
        public static string GetRouteCode(Entity marker)
        {
            string prefix = GetRoutePrefix(marker);
            string suffix = GetRouteSuffix(marker);
            if (string.IsNullOrEmpty(prefix))
            {
                return suffix;
            }

            if (string.IsNullOrEmpty(suffix))
            {
                return prefix;
            }

            return $"{prefix}-{suffix}";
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
            var direction = GetEffectiveRouteDirection(marker);
            if (direction == ADRNameAggregateHighwayData.RouteDirection.NONE)
            {
                return string.Empty;
            }

            return LocalizationExtensions.Translate($"K45::ADR.vuio[RouteDirection.{direction}]");
        }

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
        })]
        public static string GetMileageUnitShort(Entity marker)
            => TryGetMileageDisplayContext(marker, out var ctx)
                ? AdrRoadAddressNumbering.GetMileageUnitShort(ctx.UseMiles)
                : string.Empty;

        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
            AdrUpdateGroups.GameLocale,
        })]
        public static string GetMileageUnitLong(Entity marker)
        {
            if (!TryGetMileageDisplayContext(marker, out var ctx))
            {
                return string.Empty;
            }

            string key = ctx.UseMiles
                ? "K45::ADR.vuio[MileageUnit.Mile]"
                : "K45::ADR.vuio[MileageUnit.Kilometer]";
            return LocalizationExtensions.Translate(key);
        }

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
        })]
        public static int GetMileageDecimalDigits(Entity marker)
            => TryGetMileageDisplayContext(marker, out var ctx) ? ctx.DecimalDigits : 0;

        [ModFormula(typeof(int), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
        })]
        public static int GetMileageWholeDigits(Entity marker)
            => TryGetMileageDisplayContext(marker, out var ctx)
                ? AdrRoadAddressNumbering.GetMileageWholeDigits(ctx.MajorUnits, ctx.DecimalDigits)
                : 0;

        /// <summary>
        /// Mileage number at the marker (locale decimal / <c>-N</c>), without unit prefix.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.BuildingAddress,
            AdrUpdateGroups.WeFormatCulture,
        })]
        public static string GetMileageFormatted(Entity marker)
            => TryGetMileageDisplayContext(marker, out var ctx)
                ? AdrRoadAddressNumbering.FormatMileageNumber(ctx.MajorUnits, ctx.DecimalDigits)
                : string.Empty;

        /// <summary>
        /// Formatted mileage at the marker (highway interval unit), or empty when not on an ADR highway.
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
            => TryGetMileageDisplayContext(marker, out var ctx)
                ? AdrRoadAddressNumbering.FormatHighwayMileageLabel(ctx.UseMiles, ctx.MajorUnits, ctx.DecimalDigits)
                : string.Empty;

        /// <summary>
        /// Section custom name when set, otherwise registry highway name.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.EntityDisplayName,
        })]
        public static string GetSectionNameOneLine(Entity marker)
            => GetSectionOrRegistryName(marker);

        /// <summary>
        /// Line at <c>idx</c> (0-based) after wrapping the section/registry name into up to 2 lines.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.EntityDisplayName,
        })]
        public static string GetSectionNameTwoLines(Entity marker, Dictionary<string, string> vars)
            => GetWrappedNameLine(GetSectionOrRegistryName(marker), 2, ParseLineIndex(vars));

        /// <summary>
        /// Line at <c>idx</c> (0-based) after wrapping the section/registry name into up to 3 lines.
        /// </summary>
        [ModFormula(typeof(string), RequiredUpdateGroups = new uint[]
        {
            AdrUpdateGroups.HighwayRouteNaming,
            AdrUpdateGroups.AdrNameAggregateMembership,
            AdrUpdateGroups.AttachedParentNet,
            AdrUpdateGroups.EntityDisplayName,
        })]
        public static string GetSectionNameThreeLines(Entity marker, Dictionary<string, string> vars)
            => GetWrappedNameLine(GetSectionOrRegistryName(marker), 3, ParseLineIndex(vars));

        private readonly struct MileageDisplayContext
        {
            public readonly bool UseMiles;
            public readonly int DecimalDigits;
            public readonly float MajorUnits;

            public MileageDisplayContext(bool useMiles, int decimalDigits, float majorUnits)
            {
                UseMiles = useMiles;
                DecimalDigits = decimalDigits;
                MajorUnits = majorUnits;
            }
        }

        private static bool TryGetMileageDisplayContext(Entity marker, out MileageDisplayContext context)
        {
            context = default;
            if (!TryResolveAdrHighwayFromMarker(marker, out var edge, out var curvePos, out var aggregate, out _))
            {
                return false;
            }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (!AdrRoadAddressNumbering.TryGetDistanceAlongAdr(
                    em, AdrMain, HighwayRoutes, edge, curvePos, out float distanceAlong, out var hwCtx))
            {
                return false;
            }

            int intervalMeters = 1000;
            if (aggregate != Entity.Null
                && em.TryGetComponent(aggregate, out ADRNameAggregateMarkerRules rules))
            {
                intervalMeters = math.max(1, rules.mileageIntervalMeters);
            }

            bool useMiles = AdrRoadAddressNumbering.InferMileageUsesMiles(intervalMeters);
            int decimalDigits = AdrRoadAddressNumbering.GetMileageDecimalDigits(intervalMeters, useMiles);
            float metersPerMajor = AdrRoadAddressNumbering.GetMileageMetersPerMajor(useMiles);
            float major = AdrRoadAddressNumbering.ComputeMileageMajorUnits(distanceAlong, hwCtx, metersPerMajor);
            context = new MileageDisplayContext(useMiles, decimalDigits, major);
            return true;
        }

        private static string GetSectionOrRegistryName(Entity marker)
        {
            if (!TryResolveAdrHighwayFromMarker(marker, out _, out _, out var aggregate, out var highway))
            {
                return string.Empty;
            }

            if (aggregate != Entity.Null && Names.TryGetCustomName(aggregate, out string customName)
                && !string.IsNullOrWhiteSpace(customName))
            {
                return customName.Trim();
            }

            if (!highway.HasHighwayRoute)
            {
                return string.Empty;
            }

            return HighwayRoutes.TryGetHighwayData(highway.highwayDataId, out var data)
                ? data.name?.Trim() ?? string.Empty
                : string.Empty;
        }

        private static int ParseLineIndex(Dictionary<string, string> vars)
        {
            if (vars == null)
            {
                return 0;
            }

            if ((!vars.TryGetValue("idx", out string raw) && !vars.TryGetValue("$idx", out raw))
                || string.IsNullOrWhiteSpace(raw)
                || !int.TryParse(raw.Trim(), out int index)
                || index < 0)
            {
                return 0;
            }

            return index;
        }

        /// <summary>
        /// Balanced whitespace wrap into up to <paramref name="maxLines"/> lines; returns line at
        /// <paramref name="lineIndex"/> (0-based), or empty when out of range.
        /// </summary>
        internal static string GetWrappedNameLine(string text, int maxLines, int lineIndex)
        {
            if (lineIndex < 0 || string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            text = text.Trim();
            if (maxLines <= 1)
            {
                return lineIndex == 0 ? text : string.Empty;
            }

            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return string.Empty;
            }

            if (words.Length == 1)
            {
                return lineIndex == 0 ? words[0] : string.Empty;
            }

            int lines = math.min(maxLines, words.Length);
            if (lineIndex >= lines)
            {
                return string.Empty;
            }

            var result = new List<string>(lines);
            int wordIdx = 0;
            for (int line = 0; line < lines; line++)
            {
                int linesRemaining = lines - line;
                int wordsRemaining = words.Length - wordIdx;
                if (line == lines - 1)
                {
                    result.Add(string.Join(" ", words, wordIdx, wordsRemaining));
                    break;
                }

                int charsRemaining = 0;
                for (int j = wordIdx; j < words.Length; j++)
                {
                    charsRemaining += words[j].Length;
                }

                charsRemaining += wordsRemaining - 1;
                int target = math.max(1, charsRemaining / linesRemaining);

                var sb = new StringBuilder();
                int lineLen = 0;
                while (wordIdx < words.Length)
                {
                    int wordsLeftAfter = words.Length - wordIdx - 1;
                    int linesLeftAfter = linesRemaining - 1;
                    if (wordsLeftAfter < linesLeftAfter)
                    {
                        break;
                    }

                    string word = words[wordIdx];
                    int add = (sb.Length == 0 ? 0 : 1) + word.Length;
                    if (sb.Length > 0 && lineLen + add > target)
                    {
                        break;
                    }

                    if (sb.Length > 0)
                    {
                        sb.Append(' ');
                    }

                    sb.Append(word);
                    lineLen += add;
                    wordIdx++;
                }

                if (sb.Length > 0)
                {
                    result.Add(sb.ToString());
                }
            }

            return lineIndex < result.Count ? result[lineIndex] : string.Empty;
        }

        private static ADRNameAggregateHighwayData.RouteDirection GetEffectiveRouteDirection(Entity marker)
        {
            if (!TryResolveAdrHighwayFromMarker(marker, out var edge, out _, out _, out var highway))
            {
                return ADRNameAggregateHighwayData.RouteDirection.NONE;
            }

            var direction = highway.routeDirection;
            if (direction == ADRNameAggregateHighwayData.RouteDirection.NONE)
            {
                return direction;
            }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            return IsAgainstChainFacing(em, marker, edge)
                ? InvertRouteDirection(direction)
                : direction;
        }

        /// <summary>
        /// Two-way opposite carriageway: opposite drive-side shoulder or median-left.
        /// Manual markers (no owned slot) never invert.
        /// </summary>
        private static bool IsAgainstChainFacing(EntityManager em, Entity marker, Entity edge)
        {
            if (!em.TryGetComponent(marker, out ADRNameAggregateOwnedMarker owned)
                || edge == Entity.Null
                || !em.Exists(edge))
            {
                return false;
            }

            var section = AdrAggregateMarkerPoseUtil.AnalyzeCrossSection(em, edge);
            if (section.IsOneWay)
            {
                return false;
            }

            var role = owned.slot.lateralRole;
            if (role == AdrAggregateMarkerLateralRole.MedianLeft)
            {
                return true;
            }

            return role == AdrAggregateMarkerPoseUtil.GetOppositeDriveSideShoulderRole(section);
        }

        private static ADRNameAggregateHighwayData.RouteDirection InvertRouteDirection(
            ADRNameAggregateHighwayData.RouteDirection direction)
            => direction switch
            {
                ADRNameAggregateHighwayData.RouteDirection.NORTH => ADRNameAggregateHighwayData.RouteDirection.SOUTH,
                ADRNameAggregateHighwayData.RouteDirection.NORTHEAST => ADRNameAggregateHighwayData.RouteDirection.SOUTHWEST,
                ADRNameAggregateHighwayData.RouteDirection.EAST => ADRNameAggregateHighwayData.RouteDirection.WEST,
                ADRNameAggregateHighwayData.RouteDirection.SOUTHEAST => ADRNameAggregateHighwayData.RouteDirection.NORTHWEST,
                ADRNameAggregateHighwayData.RouteDirection.SOUTH => ADRNameAggregateHighwayData.RouteDirection.NORTH,
                ADRNameAggregateHighwayData.RouteDirection.SOUTHWEST => ADRNameAggregateHighwayData.RouteDirection.NORTHEAST,
                ADRNameAggregateHighwayData.RouteDirection.WEST => ADRNameAggregateHighwayData.RouteDirection.EAST,
                ADRNameAggregateHighwayData.RouteDirection.NORTHWEST => ADRNameAggregateHighwayData.RouteDirection.SOUTHEAST,
                ADRNameAggregateHighwayData.RouteDirection.INTERNAL => ADRNameAggregateHighwayData.RouteDirection.EXTERNAL,
                ADRNameAggregateHighwayData.RouteDirection.EXTERNAL => ADRNameAggregateHighwayData.RouteDirection.INTERNAL,
                _ => direction,
            };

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
