using Game.Areas;
using Game.Prefabs;
using Game.Rendering;
using Game.SceneFlow;
using Game.Simulation;
using Game.Tools;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelzontAdr
{
    public partial class AdrJunctionSystem
    {
        // Districts and junctions share a shader, not ECS entities. No district
        // geometry, simulation data or expansion content is created or required.
        private RenderingSystem rendering;
        private OverlayRenderSystem overlay;
        private CitySystem city;
        private EntityQuery areaTypes, districtStyles;
        private Material districtMaterial;
        private Color32 districtColor;
        private Mesh nameMesh;
        private readonly List<Material> nameMaterials = new();
        private sealed class LabelRun
        {
            public int id, start, end;
            public float3 anchor;
            public float size, opacity;
            public Extents[] lines;
        }

        private readonly List<LabelRun> runs = new();
        private Vector3[] glyphs, scaledGlyphs;
        private Color32[] tints, fadedTints;
        private bool labelsDirty = true, drawNames;
        private float nameScale;

        private void InitializeLabels()
        {
            rendering = World.GetOrCreateSystemManaged<RenderingSystem>();
            overlay = World.GetOrCreateSystemManaged<OverlayRenderSystem>();
            city = World.GetOrCreateSystemManaged<CitySystem>();
            areaTypes = GetEntityQuery(ComponentType.ReadOnly<AreaTypeData>(), ComponentType.ReadOnly<PrefabData>());
            districtStyles = GetEntityQuery(ComponentType.ReadOnly<DistrictData>(), ComponentType.ReadOnly<AreaNameData>(),
                ComponentType.ReadOnly<AreaGeometryData>());
            RenderPipelineManager.beginContextRendering += RenderLabels;
            GameManager.instance.localizationManager.onActiveDictionaryChanged += InvalidateLabels;
        }

        private void InvalidateLabels() => labelsDirty = true;

        private void DisposeLabels()
        {
            RenderPipelineManager.beginContextRendering -= RenderLabels;
            GameManager.instance.localizationManager.onActiveDictionaryChanged -= InvalidateLabels;
            ClearLabelMesh();
        }

        private void ClearLabelMesh()
        {
            drawNames = false;
            labelsDirty = true;
            runs.Clear();
            glyphs = scaledGlyphs = null;
            tints = fadedTints = null;
            if (nameMesh != null) Object.Destroy(nameMesh);
            nameMesh = null;
            foreach (var material in nameMaterials) Object.Destroy(material);
            nameMaterials.Clear();
        }

        private bool GetDistrictStyle()
        {
            var prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
            using var types = areaTypes.ToComponentDataArray<PrefabData>(Allocator.Temp);
            foreach (var data in types)
            {
                if (prefabs.TryGetPrefab(data, out AreaTypePrefab type) && type.m_Type == AreaType.District)
                {
                    districtMaterial = type.m_NameMaterial;
                    break;
                }
            }
            if (districtMaterial == null) return false;
            districtColor = AreaNameData.GetDefaults().m_Color;
            using var styles = districtStyles.ToEntityArray(Allocator.Temp);
            foreach (var entity in styles)
            {
                if (EntityManager.GetComponentData<AreaGeometryData>(entity).m_Type != AreaType.District) continue;
                districtColor = EntityManager.GetComponentData<AreaNameData>(entity).m_Color;
                break;
            }
            return true;
        }

        private void UpdateLabels()
        {
            bool global = AdrModData.Instance.ShowJunctionNames;
            if (showNames != null && showNames.Value != global) showNames.Value = global;
            drawNames = false;
            visible.Clear();
            if (records.Count == 0)
            {
                if (nameMesh != null) ClearLabelMesh();
            }
            else if (!Picking && (global || tool.IsSelected) && !rendering.hideOverlay)
            {
                var hidden = DistrictVisibilityUtils.GetInfoviewHiddenAreaTypes(tools);
                DistrictVisibilityUtils.GetVisibilityMasks(EntityManager, city.City, hidden, out uint mask, out _, out _);
                const DistrictVisibilityType type = DistrictVisibilityType.CityDistrict;
                if ((mask & DistrictVisibilityUtils.GetTypeMask(type)) != 0)
                {
                    DistrictVisibilityUtils.GetScales(EntityManager, city.City, out var scales, out _);
                    float scale = scales[(int)type];
                    if (labelsDirty || scale != nameScale || districtMaterial == null) BuildLabelMesh(scale);
                    var camera = cameras.activeViewer?.camera ?? Camera.main;
                    if (nameMesh != null && scale > 0 && camera != null) UpdateZoom(camera);
                }
            }
            if (hoveredId != 0 && !visible.Any(label => label.id == hoveredId)) hoveredId = 0;
            if (labels != null && !visible.SequenceEqual(labels.Value)) labels.Value = visible.ToArray();
        }

        private void BuildLabelMesh(float scale)
        {
            ClearLabelMesh();
            if (districtMaterial == null && !GetDistrictStyle()) return;
            var text = overlay.GetTextMesh();
            if (text == null) return;
            // Same TMP layout as AreaBufferSystem. The district shader takes
            // local glyph vertices and a world-space center in UV channel 2.
            text.rectTransform.sizeDelta = new Vector2(250f, 100f);
            text.fontSize = 200f;
            text.alignment = TextAlignmentOptions.Center;
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var centers = new List<Vector3>();
            var triangles = new List<List<int>>();
            var bounds = new Bounds(records[0].Anchor, Vector3.zero);
            foreach (var record in records)
            {
                var geometry = new Geometry { m_SurfaceArea = record.Footprint };
                float size = scale * DistrictVisibilityUtils.GetLabelScale(geometry) * JunctionLabelStyle.Size;
                var info = text.GetTextInfo(record.Name);
                var run = new LabelRun { id = record.Id, anchor = record.Anchor, start = vertices.Count,
                    lines = new Extents[info.lineCount], size = 1f, opacity = 1f };
                for (int line = 0; line < info.lineCount; line++)
                {
                    var extents = info.lineInfo[line].lineExtents;
                    run.lines[line] = new Extents(extents.min * size, extents.max * size);
                }
                bounds.Encapsulate(record.Anchor);
                foreach (var part in info.meshInfo)
                {
                    if (part.vertexCount == 0) continue;
                    int index = nameMaterials.FindIndex(m => m.mainTexture == part.material.mainTexture);
                    if (index < 0)
                    {
                        var material = new Material(districtMaterial);
                        overlay.CopyFontAtlasParameters(part.material, material);
                        index = nameMaterials.Count;
                        nameMaterials.Add(material);
                        triangles.Add(new List<int>());
                    }
                    int offset = vertices.Count;
                    for (int i = 0; i < part.vertexCount; i++)
                    {
                        vertices.Add(part.vertices[i] * size);
                        var c = part.colors32[i];
                        colors.Add(new Color32((byte)(c.r * districtColor.r >> 8), (byte)(c.g * districtColor.g >> 8),
                            (byte)(c.b * districtColor.b >> 8), (byte)(c.a * districtColor.a >> 8)));
                        uv0.Add(part.uvs0[i]);
                        uv1.Add(part.uvs2[i]);
                        centers.Add(record.Anchor);
                    }
                    for (int i = 0; i < part.vertexCount / 4 * 6; i++)
                        triangles[index].Add(offset + part.triangles[i]);
                }
                run.end = vertices.Count;
                if (run.end > run.start) runs.Add(run);
            }
            glyphs = vertices.ToArray();
            tints = colors.ToArray();
            scaledGlyphs = (Vector3[])glyphs.Clone();
            fadedTints = (Color32[])tints.Clone();
            nameMesh = new Mesh { name = "A&N junction names", indexFormat = IndexFormat.UInt32 };
            nameMesh.SetVertices(vertices);
            nameMesh.SetColors(colors);
            nameMesh.SetUVs(0, uv0);
            nameMesh.SetUVs(1, uv1);
            nameMesh.SetUVs(2, centers);
            nameMesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) nameMesh.SetTriangles(triangles[i], i, false);
            // Glyph positions are local, so automatic bounds would cull the
            // entire batch whenever the world origin leaves the camera.
            bounds.Expand(2f * vertices.Select(v => v.magnitude).DefaultIfEmpty().Max()
                * AreaUtils.CalculateLabelScale(float3.zero, new float3(JunctionLabelStyle.ScaleLimit, 0, 0)));
            nameMesh.bounds = bounds;
            nameScale = scale;
            labelsDirty = false;
        }

        private void RenderLabels(ScriptableRenderContext context, List<Camera> views)
        {
            if (!drawNames || !Enabled || rendering.hideOverlay || GameManager.instance.isGameLoading) return;
            foreach (var camera in views)
            {
                if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) continue;
                for (int i = 0; i < nameMaterials.Count; i++)
                    Graphics.DrawMesh(nameMesh, Matrix4x4.identity, nameMaterials[i], 0, camera, i, null, false, false);
            }
        }

        private void UpdateZoom(Camera camera)
        {
            float3 eye = camera.transform.position;
            bool interactive = labels != null && (tools.activeTool is DefaultToolSystem || tool.IsSelected);
            bool resize = false, fade = false;
            var rotation = AreaUtils.CalculateLabelRotation(camera.transform.right);
            float cap = AreaUtils.CalculateLabelScale(float3.zero, new float3(JunctionLabelStyle.ScaleLimit, 0, 0));
            foreach (var run in runs)
            {
                float distance = math.distance(eye, run.anchor);
                float opacity = JunctionLabelStyle.Opacity(distance);
                if (run.opacity != opacity)
                {
                    run.opacity = opacity;
                    fade = true;
                    for (int i = run.start; i < run.end; i++) fadedTints[i].a = (byte)(tints[i].a * opacity);
                }
                if (opacity <= 0f) continue;
                drawNames = true;
                // The shader already applies the district scale. Only compensate
                // for the part above our earlier cap, never scale the anchor.
                float size = math.min(1f, cap / AreaUtils.CalculateLabelScale(eye, run.anchor));
                if (run.size != size)
                {
                    run.size = size;
                    resize = true;
                    for (int i = run.start; i < run.end; i++) scaledGlyphs[i] = glyphs[i] * size;
                }
                if (interactive && opacity > 0.1f)
                    ProjectHitAreas(camera, run, AreaUtils.CalculateLabelMatrix(eye, run.anchor, rotation));
            }
            if (resize) nameMesh.SetVertices(scaledGlyphs, 0, scaledGlyphs.Length, MeshUpdateFlags.DontRecalculateBounds);
            if (fade) nameMesh.SetColors(fadedTints);
        }

        // Only pointer targets go to Cohtml. Follow the ground-plane
        // transform and per-line extents used by the district raycast.
        private void ProjectHitAreas(Camera camera, LabelRun run, float4x4 matrix)
        {
            for (int index = 0; index < run.lines.Length; index++)
            {
                var line = run.lines[index];
                float2 min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    var corner = new float3((i & 1) == 0 ? line.min.x : line.max.x,
                        (i & 2) == 0 ? line.min.y : line.max.y, 0);
                    var p = camera.WorldToViewportPoint(math.transform(matrix, corner * run.size));
                    if (p.z <= camera.nearClipPlane) { max = float.MinValue; break; }
                    float2 point = new(p.x, 1f - p.y);
                    min = math.min(min, point);
                    max = math.max(max, point);
                }
                min = math.saturate(min);
                max = math.saturate(max);
                if (!math.all(max > min)) continue;
                visible.Add(new JunctionLabel { id = run.id, line = index, x = min.x, y = min.y,
                    width = max.x - min.x, height = max.y - min.y });
            }
        }
    }
}
