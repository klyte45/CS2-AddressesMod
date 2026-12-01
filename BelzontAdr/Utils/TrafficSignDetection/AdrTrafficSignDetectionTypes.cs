using BelzontAdr.Utils.AggregateMarker;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>One oriented member edge span on the aggregate chain (RefsLibrary doc 17–20).</summary>
    public readonly struct AdrTrafficSignMemberSegment
    {
        public readonly Entity Edge;
        public readonly int BufferIndex;
        /// <summary>Aggregate-oriented chain origin (full walk, doc 17).</summary>
        public readonly float ChainStartMeters;
        /// <summary>Chain origin within <see cref="AdvisorySpanIndex"/> (edges between cap-reference nodes).</summary>
        public readonly float RunLocalChainStartMeters;
        public readonly float LengthMeters;
        public readonly bool IsReversedOnChain;
        /// <summary>Oriented-walk connectivity (resets at non-oriented joints).</summary>
        public readonly int ContiguousRunIndex;
        /// <summary>Edge sequence between cap-reference nodes (3+ legs / roundabout); resets after each.</summary>
        public readonly int AdvisorySpanIndex;

        public readonly bool StartIsCrossing;
        public readonly bool EndingIsCrossing;
        public float ChainEndMeters => ChainStartMeters + LengthMeters;

        public float RunLocalChainEndMeters => RunLocalChainStartMeters + LengthMeters;



        public AdrTrafficSignMemberSegment(
            Entity edge,
            int bufferIndex,
            float chainStartMeters,
            float runLocalChainStartMeters,
            float lengthMeters,
            bool isReversedOnChain,
            int contiguousRunIndex,
            int advisorySpanIndex,
            bool startIsCrossing,
            bool endingIsCrossing)
        {
            Edge = edge;
            BufferIndex = bufferIndex;
            ChainStartMeters = chainStartMeters;
            RunLocalChainStartMeters = runLocalChainStartMeters;
            LengthMeters = lengthMeters;
            IsReversedOnChain = isReversedOnChain;
            ContiguousRunIndex = contiguousRunIndex;
            AdvisorySpanIndex = advisorySpanIndex;
            StartIsCrossing = startIsCrossing;
            EndingIsCrossing = endingIsCrossing;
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
        public MbstWarningSignCode SignCode;
        public TrafficSignAnchorKind AnchorKind;
        public Entity ConditionAnchor;
        public float CurvePos;
        public float ConditionChainMeter;
        public float ConditionEndChainMeter;
        /// <summary>Post-process: do not place sign upstream of this chain meter (A-1 inside A-3).</summary>
        public float PlacementMinChainMeter;
        /// <summary>Member approach edge <c>E_in</c> for intersection-family advisory (doc 26).</summary>
        public Entity ApproachMemberEdge;
        public AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection TravelDirection;
        /// <summary>Oriented connectivity run (doc 26 approach gates).</summary>
        public int ContiguousRunIndex;
        /// <summary>Advisory window span between cap-reference nodes.</summary>
        public int AdvisorySpanIndex;

        public static AdrTrafficSignRawCandidate AtChainPoint(
            MbstWarningSignCode code,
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
            MbstWarningSignCode code,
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

    /// <summary>Doc 26 Case 2 result before mapping to <see cref="MbstWarningSignCode"/> (2a table plates + <see cref="A9_BifurcacaoY"/> for Case 2b).</summary>
    public enum AdrDoc26Case2PlateCode
    {
        None = 0,
        A10b_EntroncamentoObliquoDireita,
        A7b_ViaLateralDireita,
        A13b_ConfluenciaDireita,
        A13a_ConfluenciaEsquerda,
        A7a_ViaLateralEsquerda,
        A10a_EntroncamentoObliquoEsquerda,
        A8_IntersecaoT,
        A9_BifurcacaoY
    }

    /// <summary>Advisory / spacing defaults (doc 16, WS-03).</summary>
    public static class AdrTrafficSignPlacementTunables
    {
        public const float GlobalDefaultAdvisoryMeters = 150f;
        public const float MinSignSpacingMeters = 25f;
        /// <summary>Placements must be at least this far past the exit of a cap-reference node (not at the node chain meter).</summary>
        public const float MinMetersAfterCapReferenceExit = 25f;
        public const float SpeedScaleMin = 0.5f;
        public const float SpeedScaleMax = 1f;
        public const float SpeedDesignMaxMs = 27.777778f;
        public const int BackwardPushMaxIterations = 16;

        /// <summary>Bump when tunables / detector tables change (invalidates stamped markers — doc 21).</summary>
        public const byte DetectorRevision = 70;
    }

    /// <summary>Vanilla traffic-sign prop anchor from edge composition (doc 16 spacing windows).</summary>
    public readonly struct AdrTrafficSignFixedAnchor
    {
        public readonly int AdvisorySpanIndex;
        public readonly float GlobalChainMeter;
        public readonly AdrAggregateMarkerLateralRole LateralRole;
        public readonly AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection Travel;

        public AdrTrafficSignFixedAnchor(
            int advisorySpanIndex,
            float globalChainMeter,
            AdrAggregateMarkerLateralRole lateralRole,
            AdrAggregateMarkerJunctionTurnUtil.ChainTravelDirection travel)
        {
            AdvisorySpanIndex = advisorySpanIndex;
            GlobalChainMeter = globalChainMeter;
            LateralRole = lateralRole;
            Travel = travel;
        }
    }

    /// <summary>One sign after advisory / precedence / spacing (doc 15–16).</summary>
    public record struct AdrTrafficSignPlacementCandidate
    {
        public AdrTrafficSignRawCandidate Raw;
        public float IdealChainMeter;
        public float PlacedChainMeter;
        public float DistanceToConditionMeters;
        public float DistanceToConditionEndMeters;
    }
}