using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>One oriented member edge span on the aggregate chain (RefsLibrary doc 17–20).</summary>
    public readonly struct AdrTrafficSignMemberSegment
    {
        public readonly Entity Edge;
        public readonly int BufferIndex;
        public readonly float ChainStartMeters;
        public readonly float LengthMeters;
        public readonly bool IsReversedOnChain;

        public float ChainEndMeters => ChainStartMeters + LengthMeters;

        public AdrTrafficSignMemberSegment(
            Entity edge,
            int bufferIndex,
            float chainStartMeters,
            float lengthMeters,
            bool isReversedOnChain)
        {
            Edge = edge;
            BufferIndex = bufferIndex;
            ChainStartMeters = chainStartMeters;
            LengthMeters = lengthMeters;
            IsReversedOnChain = isReversedOnChain;
        }
    }

    /// <summary>Pre-built chain walk for detector utils (no generator coupling).</summary>
    public readonly struct AdrTrafficSignWalkContext
    {
        public readonly Entity Aggregate;
        public readonly DynamicBuffer<ADRNameAggregateElement> Elements;
        public readonly bool IsInverseAggregate;
        public readonly float ChainLengthMeters;

        public AdrTrafficSignWalkContext(
            Entity aggregate,
            DynamicBuffer<ADRNameAggregateElement> elements,
            bool isInverseAggregate,
            float chainLengthMeters)
        {
            Aggregate = aggregate;
            Elements = elements;
            IsInverseAggregate = isInverseAggregate;
            ChainLengthMeters = chainLengthMeters;
        }
    }

    /// <summary>
    /// Raw detector emission before precedence / advisory / spacing (doc 15, WS-02).
    /// </summary>
    public struct AdrTrafficSignRawCandidate
    {
        public CtbWarningSignCode SignCode;
        public TrafficSignAnchorKind AnchorKind;
        public Entity ConditionAnchor;
        public float CurvePos;
        public float ConditionChainMeter;
        public float ConditionEndChainMeter;
        public AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection TravelDirection;

        public static AdrTrafficSignRawCandidate AtChainPoint(
            CtbWarningSignCode code,
            TrafficSignAnchorKind anchorKind,
            Entity anchor,
            float curvePos,
            float chainMeter,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
            => new()
            {
                SignCode = code,
                AnchorKind = anchorKind,
                ConditionAnchor = anchor,
                CurvePos = curvePos,
                ConditionChainMeter = chainMeter,
                ConditionEndChainMeter = chainMeter,
                TravelDirection = travel,
            };

        public static AdrTrafficSignRawCandidate AtChainSpan(
            CtbWarningSignCode code,
            TrafficSignAnchorKind anchorKind,
            Entity anchor,
            float curvePos,
            float chainStart,
            float chainEnd,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
            => new()
            {
                SignCode = code,
                AnchorKind = anchorKind,
                ConditionAnchor = anchor,
                CurvePos = curvePos,
                ConditionChainMeter = chainStart,
                ConditionEndChainMeter = chainEnd,
                TravelDirection = travel,
            };
    }

    /// <summary>Tunable detector constants (RefsLibrary docs 17–20).</summary>
    public static class AdrTrafficSignDetectorTunables
    {
        // Curve (doc 17)
        public const float SampleStepMeters = 15f;
        public const float MinCurveLengthMeters = 25f;
        public const float ThetaSharpDeg = 45f;
        public const float ThetaGentleDeg = 15f;
        public const float RadiusSharpMeters = 120f;
        public const float KappaWind = 0.02f;
        public const int WindingPeaksMin = 3;
        public const float WindingTangentMaxMeters = 120f;
        public const float WindWindowMeters = 200f;
        public const float SCurvePeakSeparationMaxMeters = 150f;

        // Junction (doc 18)
        public const float AngleCrossToleranceDeg = 25f;
        public const float AngleTvsYDeg = 120f;
        public const int MinRoadLegsForCross = 4;

        // Profile (doc 19)
        public const float GradeSteepPercent = 8f;
        public const int LaneDropMin = 1;
        public const float WidthDropMinMeters = 1.5f;
        public const int ElevationBridgeMin = 6;
        public const float BridgeNarrowWidthMeters = 6f;

        // Proximity (doc 20)
        public const float ProximityScanMarginMeters = 500f;
        public const float SpeedSignalWarnMinMs = 19.444f;
        public const float CrosswalkLateralMaxMeters = 30f;
    }

    /// <summary>Advisory / spacing defaults (doc 16, WS-03).</summary>
    public static class AdrTrafficSignPlacementTunables
    {
        public const float GlobalDefaultAdvisoryMeters = 150f;
        public const float MinSignSpacingMeters = 100f;
        public const float SpeedScaleMin = 0.5f;
        public const float SpeedScaleMax = 1f;
        public const float SpeedDesignMaxMs = 27.777778f;
        public const int BackwardPushMaxIterations = 16;
    }

    /// <summary>One sign after advisory / precedence / spacing (doc 15–16).</summary>
    public struct AdrTrafficSignPlacementCandidate
    {
        public AdrTrafficSignRawCandidate Raw;
        public float IdealChainMeter;
        public float PlacedChainMeter;
        public float DistanceToConditionMeters;
        public float DistanceToConditionEndMeters;
    }
}