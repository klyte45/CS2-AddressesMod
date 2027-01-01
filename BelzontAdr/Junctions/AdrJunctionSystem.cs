using Belzont.Interfaces;
using Belzont.Utils;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Game.Rendering;
using Game.Tools;
using Game.SceneFlow;
using Game.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BelzontAdr
{
    // BatchesUpdated is consumed in ModificationEnd and cleared each frame.
    // UIUpdate is too late for the game's RequiredBatchesSystem, even on pause.
    public partial class AdrJunctionHighlightSystem : SystemBase
    {
        private AdrJunctionSystem junctions;

        protected override void OnUpdate()
        {
            if (GameManager.instance.isGameLoading) return;
            junctions ??= World.GetExistingSystemManaged<AdrJunctionSystem>();
            junctions?.UpdateHighlights();
        }
    }

    // Derived index for name placement. The city record is the sole owner.
    public struct ADRJunctionRamp : IComponentData
    {
        public int junctionId;
    }

    public sealed class JunctionView
    {
        public int id, ramps, nodes;
        public string name, note, error;
        public JunctionApproach[] approaches;
    }

    public sealed class JunctionCatalog
    {
        public JunctionView[] items = Array.Empty<JunctionView>();
        public string[] distanceRoutes = Array.Empty<string>();
        public bool miles;
    }

    public sealed class JunctionDraft
    {
        public bool active, pending, highwayOnly;
        public string message = "";
        public JunctionView item;
    }

    public struct JunctionLabel
    {
        public int id;
        public float x, y;
    }

    public partial class AdrJunctionSystem : SystemBase, IBelzontBindable, IDefaultSerializable
    {
        private sealed class Record
        {
            public int Id;
            public bool NeedsRepair;
            public string Name = "", Note = "";
            public float3 Anchor;
            public readonly List<JunctionRange> Ranges = new();
            // The confirmed automatic paths and the player's per-edge choices
            // survive independently. Only the resulting active set owns tags.
            public readonly HashSet<Entity> Ramps = new();
            public readonly JunctionOverrides<Entity> Edits = new();
            public bool Claims(Entity e) => Edits.Contains(e, Ramps.Contains(e));
            // A temporary disconnection must not destroy confirmed membership.
            public HashSet<Entity> Active = new();
        }

        private readonly List<Record> records = new();
        private readonly HashSet<string> distanceRoutes = new();
        private readonly List<JunctionLabel> visible = new();
        // Watch missing references too, so an undo can clear a repair state.
        private readonly Dictionary<Entity, bool> watchedNodes = new();
        private readonly Dictionary<Entity, bool> watchedRamps = new();
        private readonly Dictionary<Entity, (bool live, Colossal.Hash128 highway)> watchedGroups = new();
        private EntityQuery taggedRamps;
        private int nextId = 1;
        private bool dirty = true;
        private float nextCheck;
        private string locale;
        private bool resetUi;
        private Record draft;
        private Entity firstNode, firstGroup;
        private Entity requestedTarget;
        private int requestedId;
        private int hoveredId;
        private readonly HashSet<Entity> ownedHighlights = new();
        private EntityQuery temporaryRoads;
        private JunctionPreview preview = new();
        private AdrMainSystem main;
        private AdrHighwayRoutesSystem routes;
        private NameSystem names;
        private CameraUpdateSystem cameras;
        private ToolSystem tools;
        private AdrRoadGroupingTool tool;

        private const string Prefix = "junctions.";
        private Action<string, object[]> emit;
        private Action<string, Delegate> bind;
        // These values only have a subscriber in the game UI. MultiUIValueBinding
        // also sends a second, unprefixed event, logging a warning per camera frame.
        private sealed class GameBinding<T>
        {
            private readonly Action<string, object[]> publish;
            private readonly string key;
            private bool subscribed;
            private T current;

            public GameBinding(T initial, string key, Action<string, object[]> publish, Action<string, Delegate> bind)
            {
                this.key = key;
                this.publish = publish;
                current = initial;
                bind(key + "?", (Func<object>)Read);
            }

            private object Read()
            {
                subscribed = true;
                return current;
            }

            public T Value
            {
                get => current;
                set
                {
                    current = value;
                    if (subscribed) publish(key + "->", new object[] { value });
                }
            }
        }

        private GameBinding<JunctionCatalog> catalog;
        private GameBinding<JunctionDraft> editing;
        private GameBinding<JunctionLabel[]> labels;

        internal bool Picking => draft != null;
        internal void Invalidate()
        {
            if (records.Count != 0 || Picking) dirty = true;
        }

        // ModificationEnd already tracks the game's original -> successor edges.
        // Follow replacements of confirmed ramps only, never unrelated nearby roads.
        internal void OnRoadsChanged(bool groupsChanged, Dictionary<Entity, List<Entity>> replacements)
        {
            if (groupsChanged || Picking || records.Any(r => r.NeedsRepair)) Invalidate();
            if (replacements.Count == 0) return;
            foreach (var record in records) FollowReplacements(record);
            if (Picking) FollowReplacements(draft);

            void FollowReplacements(Record record)
            {
                foreach (var pair in replacements)
                {
                    bool automatic = record.Ramps.Remove(pair.Key);
                    bool added = record.Edits.Added.Remove(pair.Key);
                    bool removed = record.Edits.Removed.Remove(pair.Key);
                    if (!automatic && !added && !removed) continue;
                    dirty = true;
                    record.Edits.ClearHistory();
                    foreach (var successor in pair.Value)
                    {
                        if (EntityManager.HasComponent<ADRNameAggregated>(successor)
                            || EntityManager.HasComponent<Deleted>(successor)
                            || (!removed && OwnedByOther(record, successor))) continue;
                        if (automatic) record.Ramps.Add(successor);
                        if (added) record.Edits.Added.Add(successor);
                        if (removed) record.Edits.Removed.Add(successor);
                    }
                }
            }
        }
        internal JunctionPreview Preview => preview;
        internal Entity FirstNode => firstNode;
        private JunctionNetwork Network() => new(EntityManager, main, routes, names);

        protected override void OnCreate()
        {
            base.OnCreate();
            main = World.GetOrCreateSystemManaged<AdrMainSystem>();
            routes = World.GetOrCreateSystemManaged<AdrHighwayRoutesSystem>();
            names = World.GetOrCreateSystemManaged<NameSystem>();
            cameras = World.GetOrCreateSystemManaged<CameraUpdateSystem>();
            tools = World.GetOrCreateSystemManaged<ToolSystem>();
            tool = World.GetOrCreateSystemManaged<AdrRoadGroupingTool>();
            taggedRamps = GetEntityQuery(ComponentType.ReadOnly<ADRJunctionRamp>(), ComponentType.Exclude<Temp>());
            temporaryRoads = GetEntityQuery(ComponentType.ReadOnly<Temp>(), ComponentType.ReadOnly<AggregateElement>(),
                ComponentType.Exclude<Deleted>());
            GameManager.instance.userInterface.view.Listener.BindingsReleased += ReleaseBindings;
        }

        protected override void OnDestroy()
        {
            GameManager.instance.userInterface.view.Listener.BindingsReleased -= ReleaseBindings;
            base.OnDestroy();
        }

        private void ReleaseBindings()
        {
            hoveredId = 0;
            bind = null;
            emit = null;
            catalog = null;
            editing = null;
            labels = null;
        }

        public void SetupCaller(Action<string, object[]> caller)
        {
            emit = caller;
            BindValues();
        }

        public void SetupEventBinder(Action<string, Delegate> binder) { }

        public void SetupCallBinder(Action<string, Delegate> binder)
        {
            bind = binder;
            bind(Prefix + "begin", Begin);
            bind(Prefix + "selectionTarget", SelectionTarget);
            bind(Prefix + "hover", Hover);
            bind(Prefix + "cancel", Cancel);
            bind(Prefix + "undo", Undo);
            bind(Prefix + "removeRange", RemoveRange);
            bind(Prefix + "commit", Commit);
            bind(Prefix + "edit", Edit);
            bind(Prefix + "delete", Delete);
            bind(Prefix + "numberByDistance", NumberByDistance);
            BindValues();
        }

        private void BindValues()
        {
            if (bind == null || emit == null || catalog != null) return;
            catalog = new(new(), Prefix + "Catalog", emit, bind);
            editing = new(new(), Prefix + "Draft", emit, bind);
            labels = new(Array.Empty<JunctionLabel>(), Prefix + "Labels", emit, bind);
            dirty = true;
            PublishDraft();
        }

        private void Hover(int id, bool enter)
        {
            if (!enter)
            {
                // A delayed leave from another name must not clear a new hover.
                if (id == 0 || id == hoveredId) hoveredId = 0;
            }
            else if (!Picking && visible.Any(label => label.id == id)) hoveredId = id;
        }

        // Use the same per-edge tags as GenerateAggregatesSystem. The game's
        // outline pass follows the road meshes, including tapers and joins.
        internal void UpdateHighlights()
        {
            if (hoveredId == 0 && ownedHighlights.Count == 0) return;
            var ramps = hoveredId == 0 ? null : records.Find(r => r.Id == hoveredId)?.Active;
            using var remove = new NativeList<Entity>(Allocator.Temp);
            foreach (var edge in ownedHighlights)
                if (ramps == null || !ramps.Contains(edge) || !LiveRamp(edge))
                    remove.Add(edge);
            if (remove.Length > 0)
            {
                // If the pointer moved straight onto a vanilla road, leave its
                // live preview to ToolClearSystem. Never clear unrelated tags.
                using var temps = temporaryRoads.ToEntityArray(Allocator.Temp);
                var borrowed = new HashSet<Entity>();
                foreach (var temp in temps)
                    foreach (var member in EntityManager.GetBuffer<AggregateElement>(temp, true))
                        borrowed.Add(member.m_Edge);
                for (int i = remove.Length - 1; i >= 0; i--)
                {
                    var edge = remove[i];
                    ownedHighlights.Remove(edge);
                    if (borrowed.Contains(edge) || !EntityManager.HasComponent<Highlighted>(edge))
                        remove.RemoveAtSwapBack(i);
                }
                if (remove.Length > 0)
                {
                    EntityManager.RemoveComponent<Highlighted>(remove.AsArray());
                    EntityManager.AddComponent<BatchesUpdated>(remove.AsArray());
                }
            }
            if (ramps == null) return;
            // Vanilla may clear its own previous preview during this hover.
            // Reacquire just the missing edges, with no changes on stable frames.
            using var add = new NativeList<Entity>(Allocator.Temp);
            foreach (var edge in ramps)
                if (!EntityManager.HasComponent<Highlighted>(edge) && LiveRamp(edge))
                {
                    add.Add(edge);
                    ownedHighlights.Add(edge);
                }
            if (add.Length == 0) return;
            EntityManager.AddComponent<Highlighted>(add.AsArray());
            EntityManager.AddComponent<BatchesUpdated>(add.AsArray());
        }

        // Use a real road as the vanilla selection host. No fake district
        // or custom entity type is needed by SelectedInfoUISystem.
        private Entity SelectionTarget(int id)
        {
            hoveredId = 0;
            var record = records.Find(r => r.Id == id);
            if (record == null || Picking) return Entity.Null;
            if (tool.IsSelected) tool.RequestDisable();
            requestedTarget = record.Active.FirstOrDefault(LiveRamp);
            if (requestedTarget == Entity.Null)
                requestedTarget = record.Ranges.Select(r => r.Group)
                    .FirstOrDefault(e => EntityManager.HasComponent<ADRNameAggregate>(e));
            requestedId = id;
            return requestedTarget;
        }

        internal int ForSelection(Entity selected)
        {
            if (selected == Entity.Null) return 0;
            if (EntityManager.TryGetComponent(selected, out ADRJunctionRamp ramp)
                && records.Any(r => r.Id == ramp.junctionId && r.Active.Contains(selected))) return ramp.junctionId;
            if (requestedTarget != Entity.Null && (selected == requestedTarget
                || (EntityManager.TryGetComponent(requestedTarget, out Aggregated parent)
                    && parent.m_Aggregate == selected)) && HasRequestedTarget())
                return requestedId;
            return 0;
        }

        private bool HasRequestedTarget() => records.Any(r => r.Id == requestedId
            && (r.Active.Contains(requestedTarget) || r.Ranges.Any(range => range.Group == requestedTarget)));

        private void Begin(int id, string name, string note)
        {
            if (Picking) return;
            var existing = records.Find(r => r.Id == id);
            if (id != 0 && existing == null) return;
            hoveredId = 0;
            draft = new Record { Id = id };
            if (existing != null)
            {
                draft.Name = name ?? existing.Name;
                draft.Note = note ?? existing.Note;
                draft.Ranges.AddRange(existing.Ranges);
                draft.Edits.CopyFrom(existing.Edits);
            }
            tool.BeginJunctionSelection(this);
            PreviewRanges();
        }

        internal void Cancel()
        {
            ClearDraft();
            PublishDraft();
        }

        private void ClearDraft()
        {
            draft = null;
            firstGroup = firstNode = Entity.Null;
            preview = new();
        }

        internal void Undo()
        {
            if (!Picking) return;
            if (firstNode != Entity.Null)
            {
                firstNode = firstGroup = Entity.Null;
                PublishDraft();
            }
            else if (draft.Edits.Undo()) PreviewRanges();
            else if (draft.Ranges.Count > 0) RemoveRange(draft.Ranges.Count - 1);
            else Cancel();
        }

        private void RemoveRange(int index)
        {
            if (!Picking || index < 0 || index >= draft.Ranges.Count) return;
            draft.Ranges.RemoveAt(index);
            draft.Edits.ClearHistory();
            PreviewRanges();
        }

        internal void Pick(Entity node, Entity edge)
        {
            var network = Network();
            var options = network.IncidentGroups(node, edge, out var group);
            if (options.Count == 0)
            {
                PublishDraft("pick");
                return;
            }
            if (firstNode == Entity.Null)
            {
                firstGroup = group;
                firstNode = node;
                PublishDraft();
                return;
            }
            options.IntersectWith(network.IncidentGroups(firstNode, Entity.Null, out _));
            if (options.Count == 1) group = options.First();
            else if (options.Contains(firstGroup)) group = firstGroup;
            else if (!options.Contains(group))
            {
                PublishDraft("pick");
                return;
            }
            draft.Ranges.Add(new JunctionRange(group, firstNode, node));
            draft.Edits.ClearHistory();
            firstGroup = firstNode = Entity.Null;
            PreviewRanges();
        }

        private bool OwnedByOther(Record owner, Entity edge) =>
            records.Any(r => r.Id != owner.Id && r.Claims(edge));

        internal bool CanAddRamp(Entity e) => Picking && firstNode == Entity.Null && draft.Ranges.Count >= 2
            && LiveRamp(e) && AdrNetKindUtil.IsRoadEdge(EntityManager, e) && !OwnedByOther(draft, e);

        internal void EditRamp(Entity edge, bool add)
        {
            if (!Picking) return;
            if (firstNode != Entity.Null || draft.Ranges.Count < 2 || preview.Error == "groups"
                || preview.Error == "highway" || preview.Error == "overlap" || preview.Error == "broken")
            {
                PublishDraft("finishRanges");
                return;
            }
            if (preview.Error == "limit")
            {
                PublishDraft();
                return;
            }
            if (!Network().CanMark(edge))
            {
                PublishDraft("pickRamp");
                return;
            }
            if (add && OwnedByOther(draft, edge))
            {
                PublishDraft("owned");
                return;
            }
            if (draft.Edits.Set(edge, preview.Automatic.Contains(edge), add)) PreviewRanges();
            else PublishDraft();
        }

        private void PreviewRanges()
        {
            if (PendingPointLost())
                firstNode = firstGroup = Entity.Null;
            preview = Network().Analyze(draft.Ranges, edits: draft.Edits);
            WatchRanges(draft, preview);
            if (preview.Ramps.Any(e => OwnedByOther(draft, e)))
                preview.Error = "owned";
            PublishDraft();
        }

        private void PublishDraft(string message = "")
        {
            if (editing == null) return;
            editing.Value = new JunctionDraft
            {
                active = Picking,
                pending = firstNode != Entity.Null,
                highwayOnly = preview.HighwayOnly,
                message = message,
                item = Picking ? View(draft, preview) : null
            };
        }

        private static JunctionView View(Record r, JunctionPreview result)
        {
            bool miles = AdrRoadAddressNumbering.IsFreedomUnitSystem();
            var culture = AdrRoadAddressNumbering.GetUiCulture();
            string Format(float meters) => JunctionNumbering.Tenths(meters, miles ? 1609.344 : 1000)
                .ToString("0.0", culture);
            string unit = miles ? " mi" : " km";
            foreach (var a in result.Approaches)
            {
                a.distance = Format(a.meters) + unit;
                a.range = Format(a.low) + "–" + Format(a.high) + unit;
                if (a.adjacentFork && result.Error == "") a.range += " → " + a.distance;
            }
            return new JunctionView
            {
                id = r.Id, name = r.Name, note = r.Note, error = result.Error,
                approaches = result.Approaches.ToArray(), nodes = result.Nodes.Count,
                ramps = r.NeedsRepair ? 0 : result.Ramps.Count
            };
        }

        private static bool Valid(string name, string note) =>
            !string.IsNullOrWhiteSpace(name) && name.Length <= 100 && (note?.Length ?? 0) <= 300;

        private bool Commit(string name, string note)
        {
            if (!Picking || firstNode != Entity.Null || !Valid(name, note)) return false;
            var reviewed = preview;
            PreviewRanges();
            if (preview.Error != "") return false;
            if (reviewed.HighwayOnly != preview.HighwayOnly || !reviewed.Automatic.SetEquals(preview.Automatic)
                || !reviewed.Ramps.SetEquals(preview.Ramps) || !reviewed.Nodes.SetEquals(preview.Nodes)
                || !reviewed.Forks.SetEquals(preview.Forks))
            {
                PublishDraft("changed");
                return false;
            }
            draft.Name = name.Trim();
            draft.Note = note?.Trim() ?? "";
            draft.Anchor = preview.Anchor;
            // Replace the approved membership as one snapshot, including on a shrink.
            draft.Ramps.UnionWith(preview.Automatic);
            draft.Edits.ClearHistory();
            draft.Active = preview.Ramps;
            if (draft.Id == 0) draft.Id = nextId++;
            else records.RemoveAll(r => r.Id == draft.Id);
            records.Add(draft);
            dirty = true;
            // Publish the new catalog and update the tags before dismissing the picker.
            // ECS structural changes belong in OnUpdate, outside the UI callback.
            ClearDraft();
            resetUi = true;
            return true;
        }

        private bool Edit(int id, string name, string note)
        {
            var r = records.Find(item => item.Id == id);
            if (r == null || draft?.Id == id || !Valid(name, note)) return false;
            r.Name = name.Trim();
            r.Note = note?.Trim() ?? "";
            dirty = true;
            return true;
        }

        private void Delete(int id)
        {
            if (draft?.Id != id && records.RemoveAll(r => r.Id == id) > 0) dirty = true;
        }

        private void NumberByDistance(string route, bool useDistance)
        {
            if (!Colossal.Hash128.TryParse(route ?? "", out var hash) || !routes.TryGetHighwayData(hash, out _)) return;
            if (useDistance) distanceRoutes.Add(hash.ToString());
            else distanceRoutes.Remove(hash.ToString());
            dirty = true;
        }

        protected override void OnUpdate()
        {
            if (GameManager.instance.isGameLoading) return;
            if (Picking && !tool.IsSelected) Cancel();
            bool miles = AdrRoadAddressNumbering.IsFreedomUnitSystem();
            string currentLocale = GameManager.instance.localizationManager?.activeLocaleId;
            if (!dirty && (records.Count > 0 || Picking) && UnityEngine.Time.unscaledTime >= nextCheck)
            {
                nextCheck = UnityEngine.Time.unscaledTime + 1f;
                dirty = ReferencesChanged();
            }
            if (dirty || currentLocale != locale || (catalog != null && miles != catalog.Value.miles))
            {
                locale = currentLocale;
                dirty = false;
                Refresh(miles);
                if (Picking) PreviewRanges();
            }
            if (resetUi)
            {
                resetUi = false;
                PublishDraft();
            }
            if (labels != null) ProjectLabels();
        }

        private bool LiveNode(Entity node) => EntityManager.HasComponent<Node>(node)
            && !EntityManager.HasComponent<Deleted>(node) && !EntityManager.HasComponent<Temp>(node);

        private bool LiveRamp(Entity edge) => EntityManager.HasComponent<Edge>(edge)
            && !EntityManager.HasComponent<Deleted>(edge) && !EntityManager.HasComponent<Temp>(edge)
            && !EntityManager.HasComponent<ADRNameAggregated>(edge);

        private (bool live, Colossal.Hash128 highway) GroupState(Entity group)
        {
            if (!EntityManager.HasComponent<ADRNameAggregate>(group)
                || EntityManager.HasComponent<Deleted>(group) || EntityManager.HasComponent<Temp>(group))
                return default;
            if (EntityManager.TryGetComponent(group, out ADRNameAggregateHighwayData data)
                && data.HasHighwayRoute && routes.TryGetHighwayData(data.highwayDataId, out _))
                return (true, data.highwayDataId);
            return (true, default);
        }

        private void WatchRanges(Record record, JunctionPreview result)
        {
            foreach (var range in record.Ranges)
            {
                watchedGroups[range.Group] = GroupState(range.Group);
                watchedNodes[range.Start] = LiveNode(range.Start);
                watchedNodes[range.End] = LiveNode(range.End);
            }
            foreach (var node in result.Nodes) watchedNodes[node] = LiveNode(node);
            foreach (var node in result.Forks) watchedNodes[node] = LiveNode(node);
            foreach (var node in result.MissingNodes) watchedNodes[node] = false;
            foreach (var edge in record.Ramps) watchedRamps[edge] = LiveRamp(edge);
            foreach (var edge in record.Edits.Added) watchedRamps[edge] = LiveRamp(edge);
            if (record == draft)
                foreach (var edge in result.Ramps) watchedRamps[edge] = LiveRamp(edge);
        }

        private bool PendingPointLost() => firstNode != Entity.Null && (!LiveNode(firstNode)
            || (firstGroup != Entity.Null && !GroupState(firstGroup).live));

        private bool ReferencesChanged()
        {
            foreach (var node in watchedNodes)
                if (LiveNode(node.Key) != node.Value) return true;
            foreach (var group in watchedGroups)
                if (!GroupState(group.Key).Equals(group.Value)) return true;
            foreach (var ramp in watchedRamps)
                if (LiveRamp(ramp.Key) != ramp.Value) return true;
            if (Picking && PendingPointLost()) return true;
            foreach (var r in records)
            {
                foreach (var edge in r.Active)
                    if (!EntityManager.TryGetComponent(edge, out ADRJunctionRamp tag)
                        || tag.junctionId != r.Id) return true;
            }
            return false;
        }

        private void Refresh(bool miles)
        {
            watchedNodes.Clear();
            watchedRamps.Clear();
            watchedGroups.Clear();
            var network = Network();
            var items = new List<JunctionView>();
            var desired = new Dictionary<Entity, int>();
            foreach (var r in records)
            {
                // Only surviving paths between the selected groups are active. An
                // in-flight split must finish before dropping any of its successors.
                var checkedRamps = network.Analyze(r.Ranges, r.Ramps, r.Edits);
                WatchRanges(r, checkedRamps);
                if (r.Ramps.Any(e => EntityManager.HasComponent<Temp>(e))) checkedRamps.Error = "broken";
                r.NeedsRepair = checkedRamps.Error != "";
                items.Add(View(r, checkedRamps));
                r.Active = r.NeedsRepair ? new() : checkedRamps.Ramps;
                if (r.NeedsRepair) continue;
                r.Anchor = checkedRamps.Anchor;
                foreach (var edge in r.Active) desired[edge] = r.Id;
            }
            SyncRampTags(desired);
            if (requestedId != 0 && !HasRequestedTarget())
            {
                requestedId = 0;
                requestedTarget = Entity.Null;
            }
            if (catalog == null) return;

            var numbers = JunctionNumbering.Assign(items.Where(i => i.error == "")
                .SelectMany(i => i.approaches.Where(a => a.route != "").Select(a => (i.id, a.route, a.meters))),
                distanceRoutes, miles ? 1609.344 : 1000);
            foreach (var item in items)
                foreach (var a in item.approaches)
                    if (numbers.TryGetValue((item.id, a.route), out var number)) a.number = number;

            catalog.Value = new JunctionCatalog
            {
                items = items.ToArray(), distanceRoutes = distanceRoutes.ToArray(), miles = miles
            };
        }

        private void SyncRampTags(Dictionary<Entity, int> desired)
        {
            bool changed = false;
            using var tagged = taggedRamps.ToEntityArray(Allocator.Temp);
            foreach (var edge in tagged)
            {
                if (desired.ContainsKey(edge)) continue;
                EntityManager.RemoveComponent<ADRJunctionRamp>(edge);
                changed = true;
            }
            foreach (var pair in desired)
            {
                var next = new ADRJunctionRamp { junctionId = pair.Value };
                if (EntityManager.TryGetComponent(pair.Key, out ADRJunctionRamp tag))
                {
                    if (tag.junctionId == next.junctionId) continue;
                    EntityManager.SetComponentData(pair.Key, next);
                }
                else EntityManager.AddComponentData(pair.Key, next);
                changed = true;
            }
            if (changed) World.GetOrCreateSystemManaged<AdrRoadNameLabelMeshSystem>().ForceRegenerateLabels();
        }

        private void ProjectLabels()
        {
            if (records.Count == 0 && labels.Value.Length == 0) return;
            var camera = cameras.activeViewer?.camera ?? Camera.main;
            visible.Clear();
            if (camera != null && !Picking && (tools.activeTool is DefaultToolSystem || tool.IsSelected))
            {
                foreach (var record in records)
                {
                    Vector3 p = camera.WorldToViewportPoint((Vector3)record.Anchor);
                    if (p.z <= 0 || p.z >= 6000 || p.x <= 0 || p.x >= 1 || p.y <= 0 || p.y >= 1) continue;
                    visible.Add(new JunctionLabel { id = record.Id, x = p.x, y = 1f - p.y });
                }
            }
            if (hoveredId != 0 && !visible.Any(label => label.id == hoveredId)) hoveredId = 0;
            if (!visible.SequenceEqual(labels.Value)) labels.Value = visible.ToArray();
        }

        private const uint Version = 1;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(Version);
            writer.Write(nextId);
            writer.Write(distanceRoutes.Count);
            foreach (var route in distanceRoutes) writer.Write(route);
            writer.Write(records.Count);
            foreach (var r in records)
            {
                writer.Write(r.Id);
                writer.Write(r.Name);
                writer.Write(r.Note);
                writer.Write(r.Anchor);
                writer.Write(r.Ranges.Count);
                foreach (var range in r.Ranges)
                {
                    writer.Write(range.Group);
                    writer.Write(range.Start);
                    writer.Write(range.End);
                }
                writer.Write(r.Ramps.Count);
                foreach (var ramp in r.Ramps) writer.Write(ramp);
                writer.Write(r.Edits.Added.Count);
                foreach (var edge in r.Edits.Added) writer.Write(edge);
                writer.Write(r.Edits.Removed.Count);
                foreach (var edge in r.Edits.Removed) writer.Write(edge);
            }
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            SetDefaults(default);
            uint version = reader.CheckVersionK45(Version, GetType());
            reader.Read(out nextId);
            reader.Read(out int preferences);
            for (int i = 0; i < preferences; i++)
            {
                reader.Read(out string route);
                distanceRoutes.Add(route);
            }
            reader.Read(out int count);
            for (int i = 0; i < count; i++)
            {
                var r = new Record();
                reader.Read(out r.Id);
                reader.Read(out r.Name);
                reader.Read(out r.Note);
                reader.Read(out r.Anchor);
                reader.Read(out int ranges);
                for (int j = 0; j < ranges; j++)
                {
                    reader.Read(out Entity group);
                    reader.Read(out Entity start);
                    reader.Read(out Entity end);
                    r.Ranges.Add(new JunctionRange(group, start, end));
                }
                reader.Read(out int ramps);
                for (int j = 0; j < ramps; j++)
                {
                    reader.Read(out Entity edge);
                    r.Ramps.Add(edge);
                }
                records.Add(r);
                if (version < 1) continue;
                reader.Read(out int added);
                for (int j = 0; j < added; j++)
                {
                    reader.Read(out Entity edge);
                    if (edge != Entity.Null) r.Edits.Added.Add(edge);
                }
                reader.Read(out int removed);
                for (int j = 0; j < removed; j++)
                {
                    reader.Read(out Entity edge);
                    if (edge != Entity.Null) r.Edits.Removed.Add(edge);
                }
            }
        }

        public void SetDefaults(Context context)
        {
            nextId = 1;
            hoveredId = 0;
            ownedHighlights.Clear();
            visible.Clear();
            records.Clear();
            watchedNodes.Clear();
            watchedRamps.Clear();
            watchedGroups.Clear();
            requestedTarget = Entity.Null;
            requestedId = 0;
            resetUi = true;
            distanceRoutes.Clear();
            draft = null;
            firstNode = firstGroup = Entity.Null;
            preview = new();
            dirty = true;
        }
    }
}
