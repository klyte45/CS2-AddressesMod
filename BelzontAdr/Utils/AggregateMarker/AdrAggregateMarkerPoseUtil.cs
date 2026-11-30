using BelzontAdr;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr.Utils.AggregateMarker
{
    public static class AdrAggregateMarkerPoseUtil
    {
        public const float FallbackHalfWidthPaddingMeters = 1f;

        private enum BuildableAreaKind : byte
        {
            ShoulderLeft,
            ShoulderRight,
            Median,
        }

        public readonly struct CrossSection
        {
            public readonly bool IsOneWay;
            public readonly bool HasMedian;
            public readonly bool RightSideIsDriven;

            public CrossSection(bool isOneWay, bool hasMedian, bool rightSideIsDriven)
            {
                IsOneWay = isOneWay;
                HasMedian = hasMedian;
                RightSideIsDriven = rightSideIsDriven;
            }
        }

        public static CrossSection AnalyzeCrossSection(EntityManager entityManager, Entity edge)
        {
            bool hasMedian = false;
            int forwardRoad = 0;
            int backwardRoad = 0;
            int leftRoad = 0;
            int rightRoad = 0;
            bool sawTwoway = false;

            if (entityManager.TryGetComponent(edge, out Composition composition)
                && entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData _))
            {
                if (entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionLane> lanes))
                {
                    for (int i = 0; i < lanes.Length; i++)
                    {
                        var lane = lanes[i];
                        if ((lane.m_Flags & LaneFlags.Road) == 0)
                        {
                            continue;
                        }

                        if ((lane.m_Flags & LaneFlags.Twoway) != 0)
                        {
                            sawTwoway = true;
                        }

                        if ((lane.m_Flags & LaneFlags.Invert) != 0)
                        {
                            backwardRoad++;
                        }
                        else
                        {
                            forwardRoad++;
                        }

                        // Composition X is stable across start/end reverse (Invert flags are not).
                        if (lane.m_Position.x < 0f)
                        {
                            leftRoad++;
                        }
                        else if (lane.m_Position.x > 0f)
                        {
                            rightRoad++;
                        }
                    }
                }

                // Same filter AttachPosition uses: Buildable + Median.
                if (entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionArea> areas))
                {
                    for (int i = 0; i < areas.Length; i++)
                    {
                        var flags = areas[i].m_Flags;
                        if ((flags & NetAreaFlags.Buildable) != 0
                            && (flags & NetAreaFlags.Median) != 0)
                        {
                            hasMedian = true;
                            break;
                        }
                    }
                }
            }

            bool isOneWay = !sawTwoway && (forwardRoad == 0 || backwardRoad == 0);
            // Lateral drive side from composition X — must not flip when the reverse tool
            // toggles LaneFlags.Invert (that cancel kept one-way Y facing world-fixed).
            bool rightSideDriven = rightRoad != leftRoad
                ? rightRoad > leftRoad
                : forwardRoad >= backwardRoad;
            return new CrossSection(isOneWay, hasMedian && !isOneWay, rightSideDriven);
        }

        /// <summary>
        /// Divided roadway for detectors and rules (A-42 transitions, road metadata, etc.).
        /// Uses <see cref="RoadComposition.m_Flags"/> on the net composition prefab entity
        /// (<c>Composition.m_Edge</c>) — not <see cref="CrossSection.HasMedian"/>, which is
        /// buildable median areas for shoulder/median marker snap.
        /// </summary>
        public static bool EdgeHasSeparatedCarriageways(EntityManager entityManager, Entity edge)
        {
            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out RoadComposition roadComposition))
            {
                return false;
            }

            return (roadComposition.m_Flags & Game.Prefabs.RoadFlags.SeparatedCarriageways) != 0;
        }

        /// <summary>
        /// Left/Right/Median: same buildable-area snap as <c>AttachPositionSystem.SnapSegmentAreas</c>
        /// (shoulders by extreme <c>m_Position.x</c>; median by <c>NetAreaFlags.Median</c> borders).
        /// One-way shoulders: drive-side +180° (composition X) and yaw follows Curve/start→end
        /// (no chain segmentReversed flip). Median faces carriageways from each strip quarter.
        /// </summary>
        public static void ComputeWorldPose(
            EntityManager entityManager,
            Entity edge,
            float curvePos,
            AdrAggregateMarkerLateralRole role,
            bool segmentReversed,
            in CrossSection section,
            out float3 worldPosition,
            out quaternion rotation)
        {
            worldPosition = float3.zero;
            rotation = quaternion.identity;
            if (!entityManager.TryGetComponent(edge, out Curve curve))
            {
                return;
            }

            float3 curvePosition = MathUtils.Position(curve.m_Bezier, curvePos);
            float3 curveTangent = math.normalizesafe(MathUtils.Tangent(curve.m_Bezier, curvePos), new float3(0f, 0f, 1f));

            BuildableAreaKind areaKind = role switch
            {
                AdrAggregateMarkerLateralRole.Left => BuildableAreaKind.ShoulderLeft,
                AdrAggregateMarkerLateralRole.Right => BuildableAreaKind.ShoulderRight,
                _ => BuildableAreaKind.Median,
            };

            if (TryPoseOnBuildableArea(
                    entityManager,
                    edge,
                    curvePosition,
                    curvePos,
                    areaKind,
                    role,
                    out worldPosition,
                    out float2 faceDir))
            {
                if (areaKind == BuildableAreaKind.Median)
                {
                    // Game median faces Right(tangent); MedianLeft faces the opposite carriageway.
                    if (role == AdrAggregateMarkerLateralRole.MedianLeft)
                    {
                        faceDir = -faceDir;
                    }
                }
                else if (ShouldFlipShoulderFacing(role, section))
                {
                    faceDir = -faceDir;
                }

                // One-way: snap facing already tracks Curve/start→end; applying chain
                // segmentReversed would cancel the reverse-tool yaw change.
                if (segmentReversed && !section.IsOneWay)
                {
                    faceDir = -faceDir;
                }

                rotation = ToolUtils.CalculateRotation(faceDir);
                return;
            }

            // Fallback when composition has no matching buildable area.
            if (areaKind == BuildableAreaKind.Median)
            {
                float2 roadRight = math.normalizesafe(MathUtils.Right(curveTangent.xz), new float2(1f, 0f));
                float medianQuarter = 0.5f;
                float lateral = (role == AdrAggregateMarkerLateralRole.MedianLeft ? -1f : 1f) * medianQuarter;
                worldPosition = curvePosition + new float3(roadRight.x, 0f, roadRight.y) * lateral;

                float2 medianDir = MathUtils.Right(math.normalizesafe(curveTangent.xz, new float2(0f, 1f)));
                if (role == AdrAggregateMarkerLateralRole.MedianLeft)
                {
                    medianDir = -medianDir;
                }

                if (segmentReversed && !section.IsOneWay)
                {
                    medianDir = -medianDir;
                }

                rotation = ToolUtils.CalculateRotation(medianDir);
                return;
            }

            bool wantLeft = role == AdrAggregateMarkerLateralRole.Left;
            float halfWidth = 4f;
            if (entityManager.TryGetComponent(edge, out Composition composition)
                && entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData compData))
            {
                halfWidth = compData.m_Width * 0.5f;
            }

            float shoulderLateral = (wantLeft ? -1f : 1f) * (halfWidth + FallbackHalfWidthPaddingMeters);
            float2 shoulderRight = math.normalizesafe(MathUtils.Right(curveTangent.xz), new float2(1f, 0f));
            worldPosition = curvePosition + new float3(shoulderRight.x, 0f, shoulderRight.y) * shoulderLateral;

            float2 fallbackDir = wantLeft
                ? MathUtils.Left(math.normalizesafe(curveTangent.xz, new float2(0f, 1f)))
                : MathUtils.Right(math.normalizesafe(curveTangent.xz, new float2(0f, 1f)));
            if (ShouldFlipShoulderFacing(role, section))
            {
                fallbackDir = -fallbackDir;
            }

            if (segmentReversed && !section.IsOneWay)
            {
                fallbackDir = -fallbackDir;
            }

            rotation = ToolUtils.CalculateRotation(fallbackDir);
        }

        /// <summary>
        /// Mirrors <c>AttachPositionSystem.SnapSegmentAreas</c> for one chosen buildable area.
        /// Radius 0 → land on the area snap line (no standing-leg inset).
        /// Median roles snap to the left/right border of the median strip (like shoulder borders).
        /// </summary>
        private static bool TryPoseOnBuildableArea(
            EntityManager entityManager,
            Entity edge,
            float3 curvePosition,
            float curvePos,
            BuildableAreaKind kind,
            AdrAggregateMarkerLateralRole role,
            out float3 worldPosition,
            out float2 faceDirection)
        {
            worldPosition = default;
            faceDirection = default;

            if (!entityManager.TryGetComponent(edge, out Composition composition)
                || !entityManager.TryGetComponent(composition.m_Edge, out NetCompositionData prefabCompositionData)
                || !entityManager.TryGetComponent(edge, out EdgeGeometry edgeGeometry)
                || !entityManager.TryGetBuffer(composition.m_Edge, true, out DynamicBuffer<NetCompositionArea> areas)
                || areas.Length == 0
                || prefabCompositionData.m_Width <= 0.0001f)
            {
                return false;
            }

            int bestIndex = -1;
            float bestX = kind == BuildableAreaKind.ShoulderLeft
                ? float.PositiveInfinity
                : float.NegativeInfinity;

            for (int i = 0; i < areas.Length; i++)
            {
                var area = areas[i];
                if ((area.m_Flags & NetAreaFlags.Buildable) == 0)
                {
                    continue;
                }

                bool isMedian = (area.m_Flags & NetAreaFlags.Median) != 0;
                if (kind == BuildableAreaKind.Median)
                {
                    if (!isMedian)
                    {
                        continue;
                    }

                    // First buildable median strip (composition usually has one).
                    bestIndex = i;
                    break;
                }

                if (isMedian)
                {
                    continue;
                }

                float x = area.m_Position.x;
                if (kind == BuildableAreaKind.ShoulderLeft ? x < bestX : x > bestX)
                {
                    bestX = x;
                    bestIndex = i;
                }
            }

            if (bestIndex < 0)
            {
                return false;
            }

            var netCompositionArea = areas[bestIndex];
            var segment = curvePos < 0.5f ? edgeGeometry.m_Start : edgeGeometry.m_End;
            const float radius = 0f;

            Bezier4x3 areaCurve = MathUtils.Lerp(
                segment.m_Left,
                segment.m_Right,
                netCompositionArea.m_Position.x / prefabCompositionData.m_Width + 0.5f);
            MathUtils.Distance(areaCurve, curvePosition, out float t);
            float3 position = MathUtils.Position(areaCurve, t);

            float2 forward = math.normalizesafe(MathUtils.Tangent(areaCurve, t).xz, new float2(0f, 1f));
            if ((netCompositionArea.m_Flags & NetAreaFlags.Median) != 0)
            {
                // AttachPositionSystem median branch (without prior transform preference).
                forward = MathUtils.Right(forward);
            }
            else
            {
                forward = (netCompositionArea.m_Flags & NetAreaFlags.Invert) == 0
                    ? MathUtils.Left(forward)
                    : MathUtils.Right(forward);
            }

            float snapX;
            float maxLength;
            if ((netCompositionArea.m_Flags & NetAreaFlags.Median) != 0)
            {
                // Halfway between strip center and left/right border (± Width/4).
                float borderSign = role == AdrAggregateMarkerLateralRole.MedianLeft ? 1f : -1f;
                snapX = netCompositionArea.m_Position.x
                    + borderSign * (netCompositionArea.m_Width * 0.25f);
                maxLength = math.max(0f, netCompositionArea.m_Width * 0.25f - radius);
            }
            else
            {
                snapX = netCompositionArea.m_SnapPosition.x;
                maxLength = math.max(
                    0f,
                    math.min(
                        netCompositionArea.m_Width * 0.5f,
                        math.abs(netCompositionArea.m_SnapPosition.x - netCompositionArea.m_Position.x)
                        + netCompositionArea.m_SnapWidth * 0.5f)
                    - radius);
            }

            float3 snapPos = MathUtils.Position(
                MathUtils.Lerp(
                    segment.m_Left,
                    segment.m_Right,
                    snapX / prefabCompositionData.m_Width + 0.5f),
                t);
            position.xz += MathUtils.ClampLength(snapPos.xz - position.xz, maxLength);
            position.y += netCompositionArea.m_Position.y;

            worldPosition = position;
            faceDirection = forward;
            return true;
        }

        /// <summary>
        /// One-way: +180° on the composition side without road lanes so markers face traffic.
        /// Uses lateral drive side (composition X), stable across start/end reverse.
        /// </summary>
        private static bool ShouldFlipShoulderFacing(AdrAggregateMarkerLateralRole role, in CrossSection section)
        {
            if (!section.IsOneWay
                || role is not (AdrAggregateMarkerLateralRole.Left or AdrAggregateMarkerLateralRole.Right))
            {
                return false;
            }

            return role switch
            {
                AdrAggregateMarkerLateralRole.Left => section.RightSideIsDriven,
                AdrAggregateMarkerLateralRole.Right => !section.RightSideIsDriven,
                _ => false
            };
        }

        /// <summary>Drive-side shoulder for road-entrance markers (RHT → Right, LHT → Left).</summary>
        public static AdrAggregateMarkerLateralRole GetDriveSideShoulderRole(in CrossSection section)
            => section.RightSideIsDriven
                ? AdrAggregateMarkerLateralRole.Right
                : AdrAggregateMarkerLateralRole.Left;

        /// <summary>Opposite shoulder — opposite carriageway on two-way (against-chain travel).</summary>
        public static AdrAggregateMarkerLateralRole GetOppositeDriveSideShoulderRole(in CrossSection section)
            => GetDriveSideShoulderRole(section) == AdrAggregateMarkerLateralRole.Right
                ? AdrAggregateMarkerLateralRole.Left
                : AdrAggregateMarkerLateralRole.Right;

        /// <summary>
        /// Drive-side shoulder for traffic at a chain placement: composition drive side follows edge start→end;
        /// flip when +chain walks end→start on this segment (<see cref="AdrRoadAddressNumbering.CheckSegmentReversion"/>).
        /// One-way always uses the driven shoulder.
        /// </summary>
        public static AdrAggregateMarkerLateralRole GetDriveSideShoulderForChainTravel(
            in CrossSection section,
            bool travelAlongPlusChain,
            bool plusChainIsEdgeStartToEnd)
        {
            if (section.IsOneWay)
            {
                return GetDriveSideShoulderRole(section);
            }

            bool travelIsStartToEnd = travelAlongPlusChain
                ? plusChainIsEdgeStartToEnd
                : !plusChainIsEdgeStartToEnd;
            return travelIsStartToEnd
                ? GetDriveSideShoulderRole(section)
                : GetOppositeDriveSideShoulderRole(section);
        }

        public static void AddLateralRoles(in CrossSection section, List<AdrAggregateMarkerLateralRole> roles)
        {
            roles.Add(AdrAggregateMarkerLateralRole.Left);
            roles.Add(AdrAggregateMarkerLateralRole.Right);
            if (section.HasMedian)
            {
                roles.Add(AdrAggregateMarkerLateralRole.MedianLeft);
                roles.Add(AdrAggregateMarkerLateralRole.MedianRight);
            }
        }
    }
}
