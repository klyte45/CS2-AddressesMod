using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Objects;
using Game.SceneFlow;
using System.Globalization;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BelzontAdr
{
    /// <summary>
    /// Shared ADR house-number math (same family as <see cref="BuildingUtilsOverrides"/> GetAddress override).
    /// Prefers ADR name-aggregate membership when the edge is linked.
    /// </summary>
    public static class AdrRoadAddressNumbering
    {
        public const int DenseSegmentCardThreshold = 10;
        public const float HalfKilometerMeters = 500f;
        public const float HalfMileMeters = 804.672f; // 0.5 * 1609.344
        public const float MetersPerMile = 1609.344f;
        public const float MetersPerKilometer = 1000f;
        /// <summary>UI mileage-interval presets (must match HighwayAggregateSettings dropdown meters).</summary>
        public const int MileageIntervalPresetHalfKmMeters = 500;
        public const int MileageIntervalPresetOneKmMeters = 1000;
        public const int MileageIntervalPresetHalfMiMeters = 805;
        public const int MileageIntervalPresetOneMiMeters = 1609;
        /// <summary>Freedom address counting unit: 1 milli-mile = mi÷1000.</summary>
        public const float MetersPerMilliMile = MetersPerMile / 1000f;
        /// <summary>Meters → milli-miles (Freedom house numbers); Metric stays 1 (meters).</summary>
        public const float FreedomAddressUnitMultiplier = 1f / MetersPerMilliMile;

        /// <summary>
        /// Authored ADR highway numbering context (no marker scan / no Aggregate cache).
        /// <list type="bullet">
        /// <item><see cref="ChainStartBaselineMeters"/> — when override active, former cache <c>startDistanceOverrideKm</c>×1000 at chain start (not marker curve position).</item>
        /// <item><see cref="ReverseCounting"/> — flips half-distance sign in house numbers / mileage growth (independent of override active).</item>
        /// <item><see cref="OrientationRef"/> — highway registry <c>refStartPoint</c> when linked; else city zero marker. Chooses which chain end is distance 0 (<c>isInverseAggregate</c>). Distinct from <see cref="ReverseCounting"/>.</item>
        /// </list>
        /// </summary>
        public readonly struct HighwayNumberingContext
        {
            public readonly float2 OrientationRef;
            public readonly float ChainStartBaselineMeters;
            public readonly bool ReverseCounting;

            public HighwayNumberingContext(float2 orientationRef, float chainStartBaselineMeters, bool reverseCounting)
            {
                OrientationRef = orientationRef;
                ChainStartBaselineMeters = chainStartBaselineMeters;
                ReverseCounting = reverseCounting;
            }

            public static HighwayNumberingContext ForCityZero(AdrMainSystem adrMainSystem)
                => new(adrMainSystem.GetZeroMarkerPosition(), 0f, false);

            /// <summary>
            /// Reads <see cref="ADRNameAggregateHighwayData"/> on an ADR aggregate; resolves registry
            /// <c>refStartPoint</c> when <c>highwayDataId</c> is set. Defaults match post-ACT-01 non-highway ADR numbering.
            /// </summary>
            public static HighwayNumberingContext FromAdrAggregate(
                EntityManager entityManager,
                AdrMainSystem adrMainSystem,
                AdrHighwayRoutesSystem highwayRoutesSystem,
                Entity adrAggregate)
            {
                float2 orientation = adrMainSystem.GetZeroMarkerPosition();
                float baselineMeters = 0f;
                bool reverse = false;

                if (entityManager.TryGetComponent(adrAggregate, out ADRNameAggregateHighwayData highway))
                {
                    if (highway.mileageOverrideActive)
                    {
                        baselineMeters = highway.mileageOverrideMeters;
                    }

                    reverse = highway.reverseCounting;

                    if (highway.HasHighwayRoute
                        && highwayRoutesSystem != null
                        && highwayRoutesSystem.TryGetHighwayData(highway.highwayDataId, out var hwData))
                    {
                        orientation = hwData.refStartPoint;
                    }
                }

                return new HighwayNumberingContext(orientation, baselineMeters, reverse);
            }
        }

        public static bool TryGetAdrAggregate(EntityManager entityManager, Entity edge, out Entity adrAggregate)
        {
            adrAggregate = Entity.Null;
            if (!entityManager.TryGetComponent(edge, out ADRNameAggregated link)
                || link.m_Aggregate == Entity.Null
                || !entityManager.Exists(link.m_Aggregate)
                || !entityManager.HasComponent<ADRNameAggregate>(link.m_Aggregate))
            {
                return false;
            }
            adrAggregate = link.m_Aggregate;
            return true;
        }

        public static bool TryResolveInverseAggregate(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            DynamicBuffer<AggregateElement> aggregationBuffer,
            out bool isInverseAggregate)
        {
            return TryResolveInverseAggregate(
                entityManager, aggregationBuffer, adrMainSystem.GetZeroMarkerPosition(), out isInverseAggregate);
        }

        public static bool TryResolveInverseAggregate(
            EntityManager entityManager,
            DynamicBuffer<AggregateElement> aggregationBuffer,
            float2 orientationRef,
            out bool isInverseAggregate)
        {
            isInverseAggregate = false;
            if (aggregationBuffer.Length == 0
                || !entityManager.TryGetComponent(aggregationBuffer[0].m_Edge, out Curve e0)
                || !entityManager.TryGetComponent(aggregationBuffer[^1].m_Edge, out Curve e1))
            {
                return false;
            }

            var refE0 = CheckSegmentReversion(entityManager, aggregationBuffer, false, 0, aggregationBuffer[0])
                ? e0.m_Bezier.d.xz
                : e0.m_Bezier.a.xz;
            var refE1 = CheckSegmentReversion(entityManager, aggregationBuffer, false, aggregationBuffer.Length - 1, aggregationBuffer[^1])
                ? e1.m_Bezier.a.xz
                : e1.m_Bezier.d.xz;

            isInverseAggregate = math.distancesq(refE0, orientationRef) > math.distancesq(refE1, orientationRef);
            return true;
        }

        public static bool TryResolveInverseAggregate(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            DynamicBuffer<ADRNameAggregateElement> aggregationBuffer,
            out bool isInverseAggregate)
        {
            return TryResolveInverseAggregate(
                entityManager, aggregationBuffer, adrMainSystem.GetZeroMarkerPosition(), out isInverseAggregate);
        }

        public static bool TryResolveInverseAggregate(
            EntityManager entityManager,
            DynamicBuffer<ADRNameAggregateElement> aggregationBuffer,
            float2 orientationRef,
            out bool isInverseAggregate)
        {
            isInverseAggregate = false;
            if (aggregationBuffer.Length == 0
                || !entityManager.TryGetComponent(aggregationBuffer[0].m_Edge, out Curve e0)
                || !entityManager.TryGetComponent(aggregationBuffer[^1].m_Edge, out Curve e1))
            {
                return false;
            }

            var refE0 = CheckSegmentReversion(entityManager, aggregationBuffer, false, 0, aggregationBuffer[0])
                ? e0.m_Bezier.d.xz
                : e0.m_Bezier.a.xz;
            var refE1 = CheckSegmentReversion(entityManager, aggregationBuffer, false, aggregationBuffer.Length - 1, aggregationBuffer[^1])
                ? e1.m_Bezier.a.xz
                : e1.m_Bezier.d.xz;

            isInverseAggregate = math.distancesq(refE0, orientationRef) > math.distancesq(refE1, orientationRef);
            return true;
        }

        /// <summary>
        /// Pre-ACT-01 Aggregate cache house-number formula with chain-start baseline in meters
        /// (<c>startDistanceOverrideKm * 500</c> ≡ <c>baselineMeters * 0.5</c>) and optional reverse sign.
        /// No marker-position rebake — baseline is always at chain distance 0.
        /// </summary>
        public static int ComputeHouseNumberAtDistance(float distanceAlongMeters, in HighwayNumberingContext ctx)
        {
            var unitMultiplier = IsFreedomUnitSystem() ? FreedomAddressUnitMultiplier : 1f;
            float halfFactor = ctx.ReverseCounting ? -0.5f : 0.5f;
            float baselineHalf = ctx.ChainStartBaselineMeters * 0.5f;
            return (Mathf.RoundToInt((baselineHalf + halfFactor * distanceAlongMeters) * unitMultiplier) * 2) + 1;
        }

        /// <summary>
        /// Chain distance in meters including authored starting-mileage baseline and reverse sign
        /// (geometric <paramref name="distanceAlongMeters"/> from <see cref="TryGetDistanceAlongAdr"/>).
        /// </summary>
        public static float ComputeMileageChainMeters(float distanceAlongMeters, in HighwayNumberingContext ctx)
        {
            float signed = ctx.ReverseCounting ? -distanceAlongMeters : distanceAlongMeters;
            return ctx.ChainStartBaselineMeters + signed;
        }

        /// <summary>
        /// Mileage major-units (km or mi) at chain distance, applying authored baseline + reverseCounting.
        /// </summary>
        public static float ComputeMileageMajorUnits(float distanceAlongMeters, in HighwayNumberingContext ctx, float metersPerMajor)
        {
            return ComputeMileageChainMeters(distanceAlongMeters, ctx) / math.max(1f, metersPerMajor);
        }

        public static bool IsFreedomUnitSystem() =>
            GameManager.instance.settings.userInterface.unitSystem
            == Game.Settings.InterfaceSettings.UnitSystem.Freedom;

        public static CultureInfo GetUiCulture()
        {
            try
            {
                var locale = GameManager.instance?.localizationManager?.activeLocaleId;
                if (!string.IsNullOrEmpty(locale))
                {
                    return CultureInfo.GetCultureInfo(locale);
                }
            }
            catch
            {
                // fall through
            }

            return CultureInfo.CurrentUICulture;
        }

        public static string FormatMileageLabel(bool freedom, float majorUnits, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            string prefix = freedom ? "mi" : "km";
            bool negative = majorUnits < 0f;
            float absUnits = math.abs(majorUnits);
            float roundedHalf = math.round(absUnits * 2f) / 2f;
            string body;
            if (math.abs(roundedHalf - math.round(roundedHalf)) < 0.01f)
            {
                body = ((int)math.round(roundedHalf)).ToString(culture);
            }
            else
            {
                body = roundedHalf.ToString("0.0", culture);
            }

            // Negative mileage zone: absolute value + "-N" (never show a leading minus).
            return negative ? $"{prefix} {body}-N" : $"{prefix} {body}";
        }

        /// <summary>
        /// Infer highway mileage display unit from authored interval meters vs UI presets
        /// (500/1000 → km, 805/1609 → mi). Never reads game Freedom settings.
        /// </summary>
        public static bool InferMileageUsesMiles(int intervalMeters)
        {
            int meters = math.max(1, intervalMeters);
            int distKm = math.min(
                math.abs(meters - MileageIntervalPresetHalfKmMeters),
                math.abs(meters - MileageIntervalPresetOneKmMeters));
            int distMi = math.min(
                math.abs(meters - MileageIntervalPresetHalfMiMeters),
                math.abs(meters - MileageIntervalPresetOneMiMeters));
            return distMi < distKm;
        }

        public static float GetMileageMetersPerMajor(bool useMiles)
            => useMiles ? MetersPerMile : MetersPerKilometer;

        public static string GetMileageUnitShort(bool useMiles) => useMiles ? "mi" : "km";

        /// <summary>
        /// Fractional digits for mileage display from interval size relative to major unit
        /// (whole km/mi → 0; half-unit intervals → 1).
        /// </summary>
        public static int GetMileageDecimalDigits(int intervalMeters, bool useMiles)
        {
            float metersPerMajor = GetMileageMetersPerMajor(useMiles);
            float steps = math.max(1, intervalMeters) / math.max(1f, metersPerMajor);
            return math.abs(steps - math.round(steps)) < 0.05f ? 0 : 1;
        }

        /// <summary>
        /// Round major-units for display: integer steps when <paramref name="decimalDigits"/> is 0,
        /// else nearest half-unit (one decimal place).
        /// </summary>
        public static float RoundMileageMajorUnits(float majorUnits, int decimalDigits)
        {
            float absUnits = math.abs(majorUnits);
            float rounded = decimalDigits <= 0
                ? math.round(absUnits)
                : math.round(absUnits * 2f) / 2f;
            return majorUnits < 0f ? -rounded : rounded;
        }

        /// <summary>
        /// Formatted mileage number only (locale decimal / <c>-N</c> for negatives). No unit prefix.
        /// </summary>
        public static string FormatMileageNumber(float majorUnits, int decimalDigits, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            float rounded = RoundMileageMajorUnits(majorUnits, decimalDigits);
            bool negative = rounded < 0f;
            float absUnits = math.abs(rounded);
            string body = decimalDigits <= 0
                || math.abs(absUnits - math.round(absUnits)) < 0.01f
                ? ((int)math.round(absUnits)).ToString(culture)
                : absUnits.ToString("0.0", culture);
            return negative ? $"{body}-N" : body;
        }

        /// <summary>Digit count of the absolute whole part after rounding (minimum 1 for zero).</summary>
        public static int GetMileageWholeDigits(float majorUnits, int decimalDigits)
        {
            float rounded = RoundMileageMajorUnits(majorUnits, decimalDigits);
            int whole = (int)math.round(math.abs(rounded));
            if (whole == 0)
            {
                return 1;
            }

            int digits = 0;
            while (whole > 0)
            {
                digits++;
                whole /= 10;
            }

            return digits;
        }

        /// <summary>Highway-interval unit label: short unit + formatted number.</summary>
        public static string FormatHighwayMileageLabel(
            bool useMiles,
            float majorUnits,
            int decimalDigits,
            CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            string prefix = GetMileageUnitShort(useMiles);
            string body = FormatMileageNumber(majorUnits, decimalDigits, culture);
            return $"{prefix} {body}";
        }

        /// <summary>
        /// Display house number. Negative computed values render as absolute + "-N"
        /// (e.g. -42 → "42-N"); zero and positive stay as-is.
        /// </summary>
        public static string FormatHouseNumber(int number, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            if (number < 0)
            {
                return $"{(-number).ToString(culture)}-N";
            }

            return number.ToString(culture);
        }

        public static string FormatHouseNumberRange(int low, int high, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            if (low == high)
            {
                return FormatHouseNumber(low, culture);
            }

            return $"{FormatHouseNumber(low, culture)}–{FormatHouseNumber(high, culture)}";
        }

        /// <summary>Road Grouping close view (Freedom): chain span in miles with 3 decimal places.</summary>
        public static string FormatChainMileDistance(float meters, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            double miles = meters / MetersPerMile;
            return $"{miles.ToString("N3", culture)} mi";
        }

        public static string FormatChainMileRange(float loMeters, float hiMeters, CultureInfo culture = null)
        {
            string a = FormatChainMileDistance(loMeters, culture);
            string b = FormatChainMileDistance(hiMeters, culture);
            return a == b ? a : $"{a}–{b}";
        }

        /// <summary>Road Grouping dense mileage cards (Freedom): always one decimal mi.</summary>
        public static string FormatRoadGroupingMileageLabel(float majorUnits, CultureInfo culture = null)
        {
            culture ??= GetUiCulture();
            if (!IsFreedomUnitSystem())
            {
                return FormatMileageLabel(false, majorUnits, culture);
            }

            bool negative = majorUnits < 0f;
            float absUnits = math.abs(majorUnits);
            string body = absUnits.ToString("0.0", culture);
            return negative ? $"mi {body}-N" : $"mi {body}";
        }

        /// <summary>
        /// Resolves road naming entity + house number. Prefers ADR membership when linked.
        /// </summary>
        public static bool TryGetAddress(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            Entity sideEntity,
            Entity edge,
            float curvePos,
            out Entity road,
            out int number)
            => TryGetAddress(entityManager, adrMainSystem, null, sideEntity, edge, curvePos, out road, out number);

        /// <summary>
        /// Resolves road naming entity + house number. Prefers ADR membership when linked.
        /// Pass <paramref name="highwayRoutesSystem"/> so ADR highway <c>refStartPoint</c> / mileage fields apply.
        /// </summary>
        public static bool TryGetAddress(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity sideEntity,
            Entity edge,
            float curvePos,
            out Entity road,
            out int number)
        {
            road = Entity.Null;
            number = 0;

            if (TryGetAdrAggregate(entityManager, edge, out Entity adrAggregate)
                && entityManager.TryGetBuffer(adrAggregate, true, out DynamicBuffer<ADRNameAggregateElement> adrBuffer)
                && adrBuffer.Length > 0)
            {
                return TryGetAddressAlongAdr(
                    entityManager, adrMainSystem, highwayRoutesSystem, sideEntity, edge, curvePos, adrAggregate, adrBuffer,
                    out road, out number);
            }

            if (entityManager.TryGetComponent(edge, out Aggregated aggregated)
                && entityManager.TryGetBuffer(aggregated.m_Aggregate, true, out DynamicBuffer<AggregateElement> aggregationBuffer)
                && aggregationBuffer.Length > 0)
            {
                return TryGetAddressAlongVanilla(
                    entityManager, adrMainSystem, sideEntity, edge, curvePos, aggregated.m_Aggregate, aggregationBuffer,
                    out road, out number);
            }

            return false;
        }

        public static bool TryGetOddNumberAtCurvePos(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            Entity edge,
            float curvePos,
            out int number)
            => TryGetOddNumberAtCurvePos(entityManager, adrMainSystem, null, edge, curvePos, out number);

        public static bool TryGetOddNumberAtCurvePos(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity edge,
            float curvePos,
            out int number)
        {
            return TryGetAddress(entityManager, adrMainSystem, highwayRoutesSystem, Entity.Null, edge, curvePos, out _, out number);
        }

        /// <summary>
        /// Chain distance (meters) along an ADR aggregate at <paramref name="curvePos"/> on <paramref name="edge"/>,
        /// using authored highway orientation / reverse / baseline context.
        /// </summary>
        public static bool TryGetDistanceAlongAdr(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity edge,
            float curvePos,
            out float distanceAlongMeters,
            out HighwayNumberingContext hwCtx)
        {
            distanceAlongMeters = 0f;
            hwCtx = default;

            if (!TryGetAdrAggregate(entityManager, edge, out Entity adrAggregate)
                || !entityManager.TryGetBuffer(adrAggregate, true, out DynamicBuffer<ADRNameAggregateElement> aggregationBuffer)
                || aggregationBuffer.Length == 0)
            {
                return false;
            }

            hwCtx = HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, adrAggregate);

            if (!TryResolveInverseAggregate(entityManager, aggregationBuffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? aggregationBuffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < aggregationBuffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                ADRNameAggregateElement aggregateElement = aggregationBuffer[i];
                float newDistance = currentDistance;
                bool hasCurve = entityManager.TryGetComponent(aggregateElement.m_Edge, out Curve curve);
                if (hasCurve)
                {
                    newDistance += curve.m_Length;
                }

                if (aggregateElement.m_Edge != edge)
                {
                    currentDistance = newDistance;
                    continue;
                }

                if (!hasCurve)
                {
                    return false;
                }

                bool isReversedSegment = CheckSegmentReversion(entityManager, aggregationBuffer, isInverseAggregate, i, aggregateElement);
                var t = new Bounds1(isReversedSegment ? curvePos : 0f, isReversedSegment ? 1f : curvePos);
                float s = math.saturate(MathUtils.Length(curve.m_Bezier, t) / math.max(1f, curve.m_Length));
                distanceAlongMeters = math.lerp(currentDistance, newDistance, s);
                return true;
            }

            return false;
        }

        private static bool TryGetAddressAlongAdr(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            AdrHighwayRoutesSystem highwayRoutesSystem,
            Entity sideEntity,
            Entity edge,
            float curvePos,
            Entity adrAggregate,
            DynamicBuffer<ADRNameAggregateElement> aggregationBuffer,
            out Entity road,
            out int number)
        {
            road = Entity.Null;
            number = 0;

            var hwCtx = HighwayNumberingContext.FromAdrAggregate(
                entityManager, adrMainSystem, highwayRoutesSystem, adrAggregate);

            if (!TryResolveInverseAggregate(entityManager, aggregationBuffer, hwCtx.OrientationRef, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? aggregationBuffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < aggregationBuffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                ADRNameAggregateElement aggregateElement = aggregationBuffer[i];
                float newDistance = currentDistance;
                bool hasCurve = entityManager.TryGetComponent(aggregateElement.m_Edge, out Curve curve);
                if (hasCurve)
                {
                    newDistance += curve.m_Length;
                }

                if (aggregateElement.m_Edge != edge)
                {
                    currentDistance = newDistance;
                    continue;
                }

                road = adrAggregate;
                bool isReversedSegment = CheckSegmentReversion(entityManager, aggregationBuffer, isInverseAggregate, i, aggregateElement);

                // Per-edge house-number override stays separate from highway km baseline.
                if (aggregateElement.numberOverrideActive)
                {
                    number = aggregateElement.numberOverride;
                }
                else if (hasCurve)
                {
                    var t = new Bounds1(isReversedSegment ? curvePos : 0f, isReversedSegment ? 1f : curvePos);
                    float s = math.saturate(MathUtils.Length(curve.m_Bezier, t) / math.max(1f, curve.m_Length));
                    float distanceAlong = math.lerp(currentDistance, newDistance, s);
                    number = ComputeHouseNumberAtDistance(distanceAlong, hwCtx);
                }
                else
                {
                    return false;
                }

                if (hasCurve)
                {
                    ApplyBuildingSideParity(entityManager, sideEntity, curve, curvePos, isReversedSegment, ref number);
                }
                return true;
            }

            return false;
        }

        private static bool TryGetAddressAlongVanilla(
            EntityManager entityManager,
            AdrMainSystem adrMainSystem,
            Entity sideEntity,
            Entity edge,
            float curvePos,
            Entity vanillaAggregate,
            DynamicBuffer<AggregateElement> aggregationBuffer,
            out Entity road,
            out int number)
        {
            road = Entity.Null;
            number = 0;
            if (!TryResolveInverseAggregate(entityManager, adrMainSystem, aggregationBuffer, out bool isInverseAggregate))
            {
                return false;
            }

            float currentDistance = 0f;
            for (int i = isInverseAggregate ? aggregationBuffer.Length - 1 : 0;
                 isInverseAggregate ? i >= 0 : i < aggregationBuffer.Length;
                 i += isInverseAggregate ? -1 : 1)
            {
                AggregateElement aggregateElement = aggregationBuffer[i];
                float newDistance = currentDistance;

                if (entityManager.TryGetComponent(aggregateElement.m_Edge, out Curve curve))
                {
                    newDistance += curve.m_Length;
                }

                if (aggregateElement.m_Edge != edge)
                {
                    currentDistance = newDistance;
                    continue;
                }

                bool isReversedSegment = CheckSegmentReversion(entityManager, aggregationBuffer, isInverseAggregate, i, aggregateElement);
                var t = new Bounds1(isReversedSegment ? curvePos : 0f, isReversedSegment ? 1f : curvePos);
                float s = math.saturate(MathUtils.Length(curve.m_Bezier, t) / math.max(1f, curve.m_Length));
                road = vanillaAggregate;
                var unitMultiplier = IsFreedomUnitSystem() ? FreedomAddressUnitMultiplier : 1f;
                number = (Mathf.RoundToInt((.5f * math.lerp(currentDistance, newDistance, s)) * unitMultiplier) * 2) + 1;
                ApplyBuildingSideParity(entityManager, sideEntity, curve, curvePos, isReversedSegment, ref number);
                return true;
            }

            return false;
        }

        private static void ApplyBuildingSideParity(
            EntityManager entityManager,
            Entity sideEntity,
            Curve curve,
            float curvePos,
            bool isReversedSegment,
            ref int number)
        {
            if (sideEntity == Entity.Null
                || !entityManager.TryGetComponent(sideEntity, out Game.Objects.Transform transform))
            {
                return;
            }

            float2 x2 = transform.m_Position.xz - MathUtils.Position(curve.m_Bezier, curvePos).xz;
            float2 y2 = MathUtils.Right(MathUtils.Tangent(curve.m_Bezier, curvePos).xz);
            if ((math.dot(x2, y2) > 0f) != isReversedSegment)
            {
                number++;
            }
        }

        public static bool CheckSegmentReversion(
            EntityManager entityManager,
            DynamicBuffer<AggregateElement> dynamicBuffer,
            bool isInverseAggregate,
            int i,
            AggregateElement aggregateElement)
        {
            bool isReversedSegment = false;
            if (i > 0)
            {
                if (entityManager.TryGetComponent(aggregateElement.m_Edge, out Edge edge2)
                    && entityManager.TryGetComponent(dynamicBuffer[i - 1].m_Edge, out Edge edge3)
                    && (edge2.m_End == edge3.m_Start || edge2.m_End == edge3.m_End))
                {
                    isReversedSegment = true;
                }
            }
            else if (i < dynamicBuffer.Length - 1
                     && entityManager.TryGetComponent(aggregateElement.m_Edge, out Edge edge4)
                     && entityManager.TryGetComponent(dynamicBuffer[i + 1].m_Edge, out Edge edge5)
                     && (edge4.m_Start == edge5.m_Start || edge4.m_Start == edge5.m_End))
            {
                isReversedSegment = true;
            }

            if (isInverseAggregate)
            {
                isReversedSegment = !isReversedSegment;
            }

            return isReversedSegment;
        }

        public static bool CheckSegmentReversion(
            EntityManager entityManager,
            DynamicBuffer<ADRNameAggregateElement> dynamicBuffer,
            bool isInverseAggregate,
            int i,
            ADRNameAggregateElement aggregateElement)
        {
            bool isReversedSegment = false;
            if (i > 0)
            {
                if (entityManager.TryGetComponent(aggregateElement.m_Edge, out Edge edge2)
                    && entityManager.TryGetComponent(dynamicBuffer[i - 1].m_Edge, out Edge edge3)
                    && (edge2.m_End == edge3.m_Start || edge2.m_End == edge3.m_End))
                {
                    isReversedSegment = true;
                }
            }
            else if (i < dynamicBuffer.Length - 1
                     && entityManager.TryGetComponent(aggregateElement.m_Edge, out Edge edge4)
                     && entityManager.TryGetComponent(dynamicBuffer[i + 1].m_Edge, out Edge edge5)
                     && (edge4.m_Start == edge5.m_Start || edge4.m_Start == edge5.m_End))
            {
                isReversedSegment = true;
            }

            if (isInverseAggregate)
            {
                isReversedSegment = !isReversedSegment;
            }

            return isReversedSegment;
        }
    }
}
