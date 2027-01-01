using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    /// <summary>
    /// LBL-03: Port of AggregateMeshSystem.UpdateLabelPositionsJob / AddLabels with dual membership.
    /// S1 = AggregateElement (skip ADR-associated edges); S2 = ADRNameAggregateElement.
    /// Re-diff baseline GUID d124bec16c0748da9ebf48366d9c1d68.
    /// </summary>
    public static class AdrRoadNameLabelPlacementJobs
    {
        private const float SpacingUnit = 100f;

#if BURST
        [BurstCompile]
#endif
        public struct UpdateS1LabelPositionsJob : IJobChunk
        {
            [ReadOnly] public ComponentTypeHandle<LabelExtents> m_LabelExtentsType;
            [ReadOnly] public BufferTypeHandle<AggregateElement> m_AggregateElementType;
            public BufferTypeHandle<LabelPosition> m_LabelPositionType;
            public BufferTypeHandle<ADRLabelOmitDirection> m_OmitDirectionType;
            [ReadOnly] public ComponentLookup<Edge> m_EdgeData;
            [ReadOnly] public ComponentLookup<Curve> m_CurveData;
            [ReadOnly] public ComponentLookup<Composition> m_CompositionData;
            [ReadOnly] public ComponentLookup<NetCompositionData> m_NetCompositionData;
            [ReadOnly] public BufferLookup<ConnectedEdge> m_ConnectedEdges;
            [ReadOnly] public ComponentLookup<ADRNameAggregated> m_AdrAggregated;
            [ReadOnly] public ComponentLookup<ADRJunctionRamp> m_Ramps;
            [ReadOnly] public ComponentLookup<Temp> m_TempEdges;
            [ReadOnly] public ComponentTypeHandle<Temp> m_TempType;
            public bool m_UseExtentsHalfHeight;
            public float m_RefHalfHeight;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                NativeArray<LabelExtents> extents = chunk.GetNativeArray(ref m_LabelExtentsType);
                BufferAccessor<AggregateElement> elements = chunk.GetBufferAccessor(ref m_AggregateElementType);
                BufferAccessor<LabelPosition> positions = chunk.GetBufferAccessor(ref m_LabelPositionType);
                bool hasOmit = chunk.Has(ref m_OmitDirectionType);
                BufferAccessor<ADRLabelOmitDirection> omitFlags = hasOmit
                    ? chunk.GetBufferAccessor(ref m_OmitDirectionType)
                    : default;
                NativeArray<Temp> temps = chunk.GetNativeArray(ref m_TempType);
                // Selection Temp Aggregate (GenerateAggregates) must place along its full membership,
                // including ADR-associated edges — otherwise S2 select hides original (Hidden) and Temp
                // gets zero labels (vanilla parity: labels live on the Temp Aggregate).
                bool includeAdrEdges = temps.Length != 0
                    && (temps[0].m_Flags & (TempFlags.Create | TempFlags.Delete | TempFlags.Select | TempFlags.Modify | TempFlags.Replace)) != 0;
                NativeList<Entity> edgeList = default;
                NativeList<float> redundancyBuffer = default;

                for (int i = 0; i < extents.Length; i++)
                {
                    DynamicBuffer<AggregateElement> aggregateElements = elements[i];
                    DynamicBuffer<LabelPosition> labelPositions = positions[i];
                    labelPositions.Clear();
                    if (hasOmit)
                    {
                        omitFlags[i].Clear();
                    }

                    if (aggregateElements.Length <= 0)
                    {
                        continue;
                    }

                    if (!edgeList.IsCreated)
                    {
                        edgeList = new NativeList<Entity>(aggregateElements.Length, Allocator.Temp);
                    }
                    else
                    {
                        edgeList.Clear();
                    }

                    for (int e = 0; e < aggregateElements.Length; e++)
                    {
                        Entity edge = aggregateElements[e].m_Edge;
                        // Skip only the marked edge, including selection previews
                        // that point back to it. Leave the vanilla name intact.
                        if (m_Ramps.HasComponent(edge)
                            || (m_TempEdges.TryGetComponent(edge, out Temp temp)
                                && m_Ramps.HasComponent(temp.m_Original))) continue;
                        if (includeAdrEdges || !m_AdrAggregated.HasComponent(edge))
                        {
                            edgeList.Add(edge);
                        }
                    }

                    if (edgeList.Length <= 0)
                    {
                        continue;
                    }

                    if (!redundancyBuffer.IsCreated)
                    {
                        redundancyBuffer = new NativeList<float>(32, Allocator.Temp);
                    }

                    DynamicBuffer<ADRLabelOmitDirection> omit = hasOmit ? omitFlags[i] : default;
                    PlaceAlongEdges(extents[i], edgeList, labelPositions, omit, ref redundancyBuffer);
                }

                if (edgeList.IsCreated)
                {
                    edgeList.Dispose();
                }
                if (redundancyBuffer.IsCreated)
                {
                    redundancyBuffer.Dispose();
                }
            }

            private void PlaceAlongEdges(
                LabelExtents labelExtents,
                NativeList<Entity> edges,
                DynamicBuffer<LabelPosition> labelPositions,
                DynamicBuffer<ADRLabelOmitDirection> omitFlags,
                ref NativeList<float> redundancyBuffer)
            {
                int startIndex = 0;
                int j = 1;
                Edge edge = m_EdgeData[edges[0]];
                for (; j < edges.Length; j++)
                {
                    Edge edge2 = m_EdgeData[edges[j]];
                    if (edge2.m_Start == edge.m_End || edge2.m_Start == edge.m_Start)
                    {
                        if (m_ConnectedEdges[edge2.m_Start].Length > 2)
                        {
                            AdrLabelPlacementMath.AddLabels(
                                startIndex, j, labelExtents, default, false, false, redundancyBuffer, edges, labelPositions, omitFlags,
                                m_UseExtentsHalfHeight, m_RefHalfHeight,
                                ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, default);
                            startIndex = j;
                        }
                    }
                    else if (edge2.m_End == edge.m_End || edge2.m_End == edge.m_Start)
                    {
                        if (m_ConnectedEdges[edge2.m_End].Length > 2)
                        {
                            AdrLabelPlacementMath.AddLabels(
                                startIndex, j, labelExtents, default, false, false, redundancyBuffer, edges, labelPositions, omitFlags,
                                m_UseExtentsHalfHeight, m_RefHalfHeight,
                                ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, default);
                            startIndex = j;
                        }
                    }
                    else
                    {
                        AdrLabelPlacementMath.AddLabels(
                            startIndex, j, labelExtents, default, false, false, redundancyBuffer, edges, labelPositions, omitFlags,
                            m_UseExtentsHalfHeight, m_RefHalfHeight,
                            ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, default);
                        startIndex = j;
                    }
                    edge = edge2;
                }

                AdrLabelPlacementMath.AddLabels(
                    startIndex, j, labelExtents, default, false, false, redundancyBuffer, edges, labelPositions, omitFlags,
                    m_UseExtentsHalfHeight, m_RefHalfHeight,
                    ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, default);
                AdrLabelPlacementMath.ApplyRedundancy(labelPositions, redundancyBuffer);
                redundancyBuffer.Clear();
            }
        }

#if BURST
        [BurstCompile]
#endif
        public struct UpdateS2LabelPositionsJob : IJobChunk
        {
            [ReadOnly] public ComponentTypeHandle<LabelExtents> m_LabelExtentsType;
            [ReadOnly] public ComponentTypeHandle<ADRHighwayLabelBakeMeta> m_BakeMetaType;
            [ReadOnly] public BufferTypeHandle<ADRNameAggregateElement> m_AdrElementType;
            public BufferTypeHandle<LabelPosition> m_LabelPositionType;
            public BufferTypeHandle<ADRLabelOmitDirection> m_OmitDirectionType;
            [ReadOnly] public ComponentLookup<Edge> m_EdgeData;
            [ReadOnly] public ComponentLookup<Curve> m_CurveData;
            [ReadOnly] public ComponentLookup<Composition> m_CompositionData;
            [ReadOnly] public ComponentLookup<NetCompositionData> m_NetCompositionData;
            [ReadOnly] public BufferLookup<ConnectedEdge> m_ConnectedEdges;
            [ReadOnly] public BufferLookup<NetCompositionLane> m_NetCompositionLanes;
            public bool m_UseExtentsHalfHeight;
            public float m_RefHalfHeight;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
            {
                NativeArray<LabelExtents> extents = chunk.GetNativeArray(ref m_LabelExtentsType);
                bool hasBakeMeta = chunk.Has(ref m_BakeMetaType);
                NativeArray<ADRHighwayLabelBakeMeta> bakeMetas = hasBakeMeta
                    ? chunk.GetNativeArray(ref m_BakeMetaType)
                    : default;
                BufferAccessor<ADRNameAggregateElement> elements = chunk.GetBufferAccessor(ref m_AdrElementType);
                BufferAccessor<LabelPosition> positions = chunk.GetBufferAccessor(ref m_LabelPositionType);
                bool hasOmit = chunk.Has(ref m_OmitDirectionType);
                BufferAccessor<ADRLabelOmitDirection> omitFlags = hasOmit
                    ? chunk.GetBufferAccessor(ref m_OmitDirectionType)
                    : default;
                NativeList<Entity> edgeList = default;
                NativeList<float> redundancyBuffer = default;

                for (int i = 0; i < extents.Length; i++)
                {
                    DynamicBuffer<ADRNameAggregateElement> adrElements = elements[i];
                    DynamicBuffer<LabelPosition> labelPositions = positions[i];
                    labelPositions.Clear();
                    if (hasOmit)
                    {
                        omitFlags[i].Clear();
                    }

                    if (adrElements.Length <= 0)
                    {
                        continue;
                    }

                    if (!edgeList.IsCreated)
                    {
                        edgeList = new NativeList<Entity>(adrElements.Length, Allocator.Temp);
                    }
                    else
                    {
                        edgeList.Clear();
                    }

                    for (int e = 0; e < adrElements.Length; e++)
                    {
                        edgeList.Add(adrElements[e].m_Edge);
                    }

                    if (!redundancyBuffer.IsCreated)
                    {
                        redundancyBuffer = new NativeList<float>(32, Allocator.Temp);
                    }

                    ADRHighwayLabelBakeMeta bakeMeta = hasBakeMeta ? bakeMetas[i] : default;
                    DynamicBuffer<ADRLabelOmitDirection> omit = hasOmit ? omitFlags[i] : default;
                    PlaceAlongEdges(extents[i], bakeMeta, edgeList, labelPositions, omit, ref redundancyBuffer);
                }

                if (edgeList.IsCreated)
                {
                    edgeList.Dispose();
                }
                if (redundancyBuffer.IsCreated)
                {
                    redundancyBuffer.Dispose();
                }
            }

            private void PlaceAlongEdges(
                LabelExtents labelExtents,
                ADRHighwayLabelBakeMeta bakeMeta,
                NativeList<Entity> edges,
                DynamicBuffer<LabelPosition> labelPositions,
                DynamicBuffer<ADRLabelOmitDirection> omitFlags,
                ref NativeList<float> redundancyBuffer)
            {
                Bounds2 directionlessExtents = bakeMeta.DirectionlessExtents;
                bool hasDirectionless = bakeMeta.HasDirectionlessVariant;
                int startIndex = 0;
                int j = 1;
                Edge edge = m_EdgeData[edges[0]];
                for (; j < edges.Length; j++)
                {
                    Edge edge2 = m_EdgeData[edges[j]];
                    if (edge2.m_Start == edge.m_End || edge2.m_Start == edge.m_Start)
                    {
                        if (m_ConnectedEdges[edge2.m_Start].Length > 2)
                        {
                            AdrLabelPlacementMath.AddLabels(
                                startIndex, j, labelExtents, directionlessExtents, hasDirectionless, true,
                                redundancyBuffer, edges, labelPositions, omitFlags,
                                m_UseExtentsHalfHeight, m_RefHalfHeight,
                                ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, m_NetCompositionLanes);
                            startIndex = j;
                        }
                    }
                    else if (edge2.m_End == edge.m_End || edge2.m_End == edge.m_Start)
                    {
                        if (m_ConnectedEdges[edge2.m_End].Length > 2)
                        {
                            AdrLabelPlacementMath.AddLabels(
                                startIndex, j, labelExtents, directionlessExtents, hasDirectionless, true,
                                redundancyBuffer, edges, labelPositions, omitFlags,
                                m_UseExtentsHalfHeight, m_RefHalfHeight,
                                ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, m_NetCompositionLanes);
                            startIndex = j;
                        }
                    }
                    else
                    {
                        AdrLabelPlacementMath.AddLabels(
                            startIndex, j, labelExtents, directionlessExtents, hasDirectionless, true,
                            redundancyBuffer, edges, labelPositions, omitFlags,
                            m_UseExtentsHalfHeight, m_RefHalfHeight,
                            ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, m_NetCompositionLanes);
                        startIndex = j;
                    }
                    edge = edge2;
                }

                AdrLabelPlacementMath.AddLabels(
                    startIndex, j, labelExtents, directionlessExtents, hasDirectionless, true,
                    redundancyBuffer, edges, labelPositions, omitFlags,
                    m_UseExtentsHalfHeight, m_RefHalfHeight,
                    ref m_CurveData, ref m_CompositionData, ref m_NetCompositionData, m_NetCompositionLanes);
                AdrLabelPlacementMath.ApplyRedundancy(labelPositions, redundancyBuffer);
                redundancyBuffer.Clear();
            }
        }

        /// <summary>Shared AddLabels / redundancy math from vanilla AggregateMeshSystem.</summary>
        public static class AdrLabelPlacementMath
        {
            public static void AddLabels(
                int startIndex,
                int endIndex,
                LabelExtents labelExtents,
                Bounds2 directionlessExtents,
                bool hasDirectionlessVariant,
                bool classifyTwoWayEdges,
                NativeList<float> redundancyBuffer,
                NativeList<Entity> edges,
                DynamicBuffer<LabelPosition> labelPositions,
                DynamicBuffer<ADRLabelOmitDirection> omitFlags,
                bool useExtentsHalfHeight,
                float refHalfHeight,
                ref ComponentLookup<Curve> curveData,
                ref ComponentLookup<Composition> compositionData,
                ref ComponentLookup<NetCompositionData> netCompositionData,
                BufferLookup<NetCompositionLane> netCompositionLanes)
            {
                if (endIndex <= startIndex)
                {
                    return;
                }

                bool writeOmitFlags = omitFlags.IsCreated;
                float directedHalfHeight = useExtentsHalfHeight
                    ? math.max(1f, math.max(0f - labelExtents.m_Bounds.min.y, labelExtents.m_Bounds.max.y))
                    : refHalfHeight;
                float directionlessHalfHeight = useExtentsHalfHeight && hasDirectionlessVariant
                    ? math.max(1f, math.max(0f - directionlessExtents.min.y, directionlessExtents.max.y))
                    : directedHalfHeight;

                float num = 0f;
                for (int i = startIndex; i < endIndex; i++)
                {
                    Entity edge = edges[i];
                    Curve curve = curveData[edge];
                    Composition composition = compositionData[edge];
                    float num2 = math.sqrt(math.max(1f, netCompositionData[composition.m_Edge].m_Width));
                    num += curve.m_Length / num2;
                }

                float num3 = SpacingUnit;
                int num4 = math.clamp((int)math.round(num / num3), 1, endIndex - startIndex);
                num3 = num / num4;
                float value = num3 / SpacingUnit;
                float num5 = 0f;
                float num6 = 0f;
                int num7 = -1;
                LabelPosition elem = default;

                for (int j = startIndex; j < endIndex; j++)
                {
                    Entity edge2 = edges[j];
                    Curve curve2 = curveData[edge2];
                    Composition composition2 = compositionData[edge2];
                    float num8 = math.sqrt(math.max(1f, netCompositionData[composition2.m_Edge].m_Width));
                    float num9 = num5 + curve2.m_Length / num8;
                    if (num7 != -1 && num9 - num3 > num3 - num5)
                    {
                        Entity edge3 = edges[num7];
                        AppendLabel(edge3, num7, directedHalfHeight, directionlessHalfHeight, hasDirectionlessVariant,
                            classifyTwoWayEdges, writeOmitFlags,
                            labelPositions, omitFlags, ref curveData, ref compositionData, ref netCompositionData, netCompositionLanes, ref elem);
                        redundancyBuffer.Add(in value);
                        num5 -= num3;
                        num9 -= num3;
                        num6 = 0f;
                        num7 = -1;
                    }

                    float num10 = math.lerp(num5, num9, 0.5f);
                    float num11 = curve2.m_Length * num8 / math.max(1f, num3 + math.abs(num10 - num3 * 0.5f));
                    num5 = num9;
                    if (num11 > num6)
                    {
                        num6 = num11;
                        num7 = j;
                    }
                }

                if (num7 != -1)
                {
                    Entity edge4 = edges[num7];
                    AppendLabel(edge4, num7, directedHalfHeight, directionlessHalfHeight, hasDirectionlessVariant,
                        classifyTwoWayEdges, writeOmitFlags,
                        labelPositions, omitFlags, ref curveData, ref compositionData, ref netCompositionData, netCompositionLanes, ref elem);
                    redundancyBuffer.Add(in value);
                }
            }

            private static void AppendLabel(
                Entity edge,
                int elementIndex,
                float directedHalfHeight,
                float directionlessHalfHeight,
                bool hasDirectionlessVariant,
                bool classifyTwoWayEdges,
                bool writeOmitFlags,
                DynamicBuffer<LabelPosition> labelPositions,
                DynamicBuffer<ADRLabelOmitDirection> omitFlags,
                ref ComponentLookup<Curve> curveData,
                ref ComponentLookup<Composition> compositionData,
                ref ComponentLookup<NetCompositionData> netCompositionData,
                BufferLookup<NetCompositionLane> netCompositionLanes,
                ref LabelPosition elem)
            {
                Curve curve = curveData[edge];
                Composition composition = compositionData[edge];
                NetCompositionData netComposition = netCompositionData[composition.m_Edge];
                bool omitDirection = hasDirectionlessVariant
                    && classifyTwoWayEdges
                    && !EdgeIsOneWay(edge, ref compositionData, ref netCompositionLanes);
                float halfHeight = omitDirection ? directionlessHalfHeight : directedHalfHeight;

                elem = default;
                elem.m_Curve = curve.m_Bezier;
                elem.m_ElementIndex = elementIndex;
                elem.m_HalfLength = curve.m_Length * 0.5f;
                elem.m_MaxScale = netComposition.m_Width * 0.5f / halfHeight;
                elem.m_IsUnderground = (netComposition.m_Flags.m_General & CompositionFlags.General.Tunnel) != 0;
                labelPositions.Add(elem);
                if (writeOmitFlags)
                {
                    omitFlags.Add(new ADRLabelOmitDirection(omitDirection));
                }
            }

            /// <summary>
            /// Job-safe port of <see cref="AdrAggregateMarkerPoseUtil.AnalyzeCrossSection"/> one-way bit.
            /// Missing lane data defaults to one-way (keep direction).
            /// </summary>
            public static bool EdgeIsOneWay(
                Entity edge,
                ref ComponentLookup<Composition> compositionData,
                ref BufferLookup<NetCompositionLane> netCompositionLanes)
            {
                if (!compositionData.TryGetComponent(edge, out Composition composition)
                    || !netCompositionLanes.TryGetBuffer(composition.m_Edge, out DynamicBuffer<NetCompositionLane> lanes))
                {
                    return true;
                }

                int forwardRoad = 0;
                int backwardRoad = 0;
                bool sawTwoway = false;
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
                }

                return !sawTwoway && (forwardRoad == 0 || backwardRoad == 0);
            }

            public static void ApplyRedundancy(DynamicBuffer<LabelPosition> labelPositions, NativeList<float> redundancyBuffer)
            {
                float num = 0f;
                for (int k = 0; k < redundancyBuffer.Length; k++)
                {
                    num += redundancyBuffer[k];
                }

                float num2 = (math.max(1f, math.round(num)) - num) * 0.5f;
                float num3 = 0f;
                for (int l = 0; l < redundancyBuffer.Length; l++)
                {
                    float num4 = redundancyBuffer[l];
                    num2 += num4;
                    if (num2 < 0.5f)
                    {
                        LabelPosition value = labelPositions[l];
                        num3 += num4;
                        if (num3 < 0.25f)
                        {
                            value.m_MaxScale *= 0.25f;
                        }
                        else
                        {
                            value.m_MaxScale *= 0.5f;
                            num3 = num4 < 0.25f ? num3 - 0.5f : 0f;
                        }
                        labelPositions[l] = value;
                    }
                    else
                    {
                        num2 -= 1f;
                        num3 = 0f;
                    }
                }
            }
        }
    }
}
