using Belzont.Interfaces;
using Belzont.Utils;
using Colossal;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game;
using Game.Areas;
using Game.Common;
using Game.Net;
using Game.Rendering;
using Game.SceneFlow;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Entities;
using Unity.Mathematics;

namespace BelzontAdr
{
    public partial class AdrMainSystem : GameSystemBase, IBelzontBindable, IDefaultSerializable
    {
        private Action<string, object[]> m_eventCaller;
        private AdrDistrictsSystem districtsSystem;
        private Queue<Action> actionsToGoOnUpdate;
        private AdrNamesetSystem namesetSystem;
        private AdrRoadNameLabelMeshSystem roadNameLabelMeshSystem;
        private AreaBufferSystem areaBufferSystem;
        /// <summary>District areas — same shape as <c>AreaBufferSystem</c> district <c>m_AreaQuery</c>.</summary>
        private EntityQuery m_DistrictAreaQuery;

        private static readonly FieldInfo s_AreaBufferLoadedField =
            typeof(AreaBufferSystem).GetField("m_Loaded", ReflectionUtils.allFlags);
        private static readonly FieldInfo s_AreaBufferCachedLabelsField =
            typeof(AreaBufferSystem).GetField("m_CachedLabels", ReflectionUtils.allFlags);

        public AdrCitywideSettings CurrentCitySettings { get; private set; } = new();

        private static string DefaultRoadPrefixFilename = Path.Combine(AddressesCs2Mod.ModSettingsRootFolder, "DefaultRoadPrefixRules.xml");

        public void SetupCallBinder(Action<string, Delegate> doBindLink)
        {
            doBindLink("main.getCurrentCitywideSettings", () => CurrentCitySettings);
            doBindLink("main.setMaxSurnames", (int x) => { CurrentCitySettings.MaximumGeneratedSurnames = x; NotifyChanges(); return CurrentCitySettings.MaximumGeneratedSurnames; });
            doBindLink("main.setMaxGivenNames", (int x) => { CurrentCitySettings.MaximumGeneratedGivenNames = x; NotifyChanges(); return CurrentCitySettings.MaximumGeneratedGivenNames; });
            doBindLink("main.setSurnameAtFirst", (bool x) => { CurrentCitySettings.surnameAtFirst = x; NotifyChanges(); });
            doBindLink("main.setCitizenMaleNameOverridesStr", (string x) => { CurrentCitySettings.CitizenMaleNameOverridesStr = x; NotifyChanges(); });
            doBindLink("main.setCitizenFemaleNameOverridesStr", (string x) => { CurrentCitySettings.CitizenFemaleNameOverridesStr = x; NotifyChanges(); });
            doBindLink("main.setCitizenSurnameOverridesStr", (string x) => { CurrentCitySettings.CitizenSurnameOverridesStr = x; NotifyChanges(); });
            doBindLink("main.setCitizenDogOverridesStr", (string x) => { CurrentCitySettings.CitizenDogOverridesStr = x; NotifyChanges(); });
            doBindLink("main.setDefaultRoadNameOverridesStr", (string x) => { CurrentCitySettings.DefaultRoadNameOverridesStr = x; MarkRoadsDirty(); NotifyChanges(); });
            doBindLink("main.setAdrRoadPrefixSetting", (AdrRoadPrefixSetting x) => { CurrentCitySettings.roadPrefixSetting = x; MarkRoadsDirty(); NotifyChanges(); });
            doBindLink("main.setDefaultDistrictNameOverridesStr", (string x) => { CurrentCitySettings.DefaultDistrictNameOverridesStr = x; NotifyChanges(); MarkDistrictsDirty(); districtsSystem.OnDistrictChanged(); });
            doBindLink("main.setRoadNameAsNameStation", (bool x) => { CurrentCitySettings.roadNameAsNameStation = x; NotifyChanges(); });
            doBindLink("main.setRoadNameAsNameCargoStation", (bool x) => { CurrentCitySettings.roadNameAsNameCargoStation = x; NotifyChanges(); });
            doBindLink("main.setAddressFormatPattern", (string x) => { CurrentCitySettings.AddressFormatPattern = x; MarkRoadsDirty(); NotifyChanges(); });
            doBindLink("main.convertAllToAdrAggregates", (int kindMask) =>
            {
                var membership = World.GetExistingSystemManaged<AdrNameAggregateMembershipSystem>();
                if (membership == null)
                {
                    return new AdrBulkConvertResult();
                }

                AdrBulkConvertResult result = membership.ConvertCitywideToAdrAggregates(kindMask);
                MarkRoadsDirty();
                NotifyChanges();
                return result;
            });
            doBindLink("main.revertAllFromAdrAggregates", (int kindMask, bool includeHighways) =>
            {
                var membership = World.GetExistingSystemManaged<AdrNameAggregateMembershipSystem>();
                if (membership == null)
                {
                    return new AdrBulkRevertResult();
                }

                AdrBulkRevertResult result = membership.RevertCitywideAdrAggregates(kindMask, includeHighways);
                MarkRoadsDirty();
                NotifyChanges();
                return result;
            });
            doBindLink("main.exploreToRoadPrefixRulesFileDefault", () => RemoteProcess.OpenFolder(DefaultRoadPrefixFilename));
            doBindLink("main.saveRoadPrefixRulesFileDefault", () => File.WriteAllText(DefaultRoadPrefixFilename, XmlUtils.DefaultXmlSerialize(CurrentCitySettings.roadPrefixSetting)));
            doBindLink("main.loadRoadPrefixRulesFileDefault", () =>
            {
                if (File.Exists(DefaultRoadPrefixFilename))
                {
                    try
                    {
                        CurrentCitySettings.roadPrefixSetting = XmlUtils.DefaultXmlDeserialize<AdrRoadPrefixSetting>(File.ReadAllText(DefaultRoadPrefixFilename));
                        NotifyChanges();
                        return 1;
                    }
                    catch (Exception e)
                    {
                        LogUtils.DoWarnLog($"Error loading defaults road rules file: {e}");
                        return -2;
                    }
                }
                return -1;
            });
            doBindLink("main.atob", (string x) => Encoding.UTF8.GetString(Convert.FromBase64String(x)));
            doBindLink("main.isCityOrEditorLoaded", () => GameManager.instance.gameMode.IsGameOrEditor());
        }

        public void SetupCaller(Action<string, object[]> eventCaller)
        {
            m_eventCaller = eventCaller;
        }

        public void SetupEventBinder(Action<string, Delegate> eventCaller)
        {
        }

        protected override void OnUpdate()
        {
            if (!GameManager.instance.isGameLoading)
            {
                while (actionsToGoOnUpdate.TryDequeue(out var action))
                {
                    if (BasicIMod.TraceMode) LogUtils.DoTraceLog($"Running action {action}");
                    action.Invoke();
                }
            }
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            districtsSystem = World.GetOrCreateSystemManaged<AdrDistrictsSystem>();
            actionsToGoOnUpdate = new Queue<Action>();
            namesetSystem = World.GetOrCreateSystemManaged<AdrNamesetSystem>();
            roadNameLabelMeshSystem = World.GetOrCreateSystemManaged<AdrRoadNameLabelMeshSystem>();
            areaBufferSystem = World.GetOrCreateSystemManaged<AreaBufferSystem>();
            // Mirrors AreaBufferSystem.InitializeAreaData<District>().m_AreaQuery used by OnDictionaryChanged.
            m_DistrictAreaQuery = GetEntityQuery(
                ComponentType.ReadOnly<Area>(),
                ComponentType.ReadOnly<District>(),
                ComponentType.ReadOnly<Game.Areas.Node>(),
                ComponentType.ReadOnly<Triangle>(),
                ComponentType.Exclude<Deleted>());
        }

        private void EnqueueToRunOnUpdate(Action a)
        {
            if (BasicIMod.TraceMode) LogUtils.DoTraceLog($"Enqueue action {a}");
            actionsToGoOnUpdate.Enqueue(a);
            if (BasicIMod.VerboseMode) LogUtils.DoVerboseLog($"actions to go after add: {actionsToGoOnUpdate?.Count}!");
        }


        private void ResetRoadsCache()
        {
            // Vanilla AggregateMeshSystem.OnDictionaryChanged + ADR label takeover cache clear.
            if (BasicIMod.TraceMode) LogUtils.DoTraceLog("ResetRoadsCache: ForceRegenerateLabels (OnDictionaryChanged parity)");
            roadNameLabelMeshSystem.ForceRegenerateLabels();
            isDirtyRoads = false;
        }

        private void ResetDistrictsCache()
        {
            // Vanilla AreaBufferSystem.OnDictionaryChanged for District (m_AreaTypeData[1]),
            // plus m_Loaded + cache clear so a late Updated add still rebakes next update
            // (same frame-order fix as AdrRoadNameLabelMeshSystem.ForceRegenerateLabels).
            if (BasicIMod.TraceMode) LogUtils.DoTraceLog("ResetDistrictsCache: ForceRegenerateDistrictLabels");
            ForceRegenerateDistrictLabels();
            isDirtyDistricts = false;
        }

        private void ForceRegenerateDistrictLabels()
        {
            EntityManager.AddComponent<Updated>(m_DistrictAreaQuery);
            if (areaBufferSystem == null)
            {
                return;
            }

            s_AreaBufferLoadedField?.SetValue(areaBufferSystem, true);
            if (s_AreaBufferCachedLabelsField?.GetValue(areaBufferSystem) is Dictionary<Entity, string> cachedLabels)
            {
                cachedLabels.Clear();
            }
        }

        public void OnChangedRoadNameGenerationRules() => EnqueueToRunOnUpdate(ResetRoadsCache);

        public void OnChangedDistrictNameGenerationRules() => EnqueueToRunOnUpdate(ResetDistrictsCache);

        private bool isDirtyRoads;
        private bool isDirtyDistricts;

        internal void MarkRoadsDirty()
        {
            World.GetExistingSystemManaged<AdrJunctionSystem>()?.Invalidate();
            if (!isDirtyRoads)
            {
                isDirtyRoads = true;
                OnChangedRoadNameGenerationRules();
            }
            // Custom addressing / naming rules change GetAddress + generated names without WE observers.
            Psl.AdrPslRegistration.RefreshBuildingAddress();
            Psl.AdrPslRegistration.RefreshEntityDisplayName();
            Psl.AdrPslRegistration.RefreshAdrNameAggregateMembership();
        }
        internal void MarkDistrictsDirty()
        {
            if (!isDirtyDistricts)
            {
                isDirtyDistricts = true;
                OnChangedDistrictNameGenerationRules();
            }
        }


        private void NotifyChanges()
        {
            m_eventCaller?.Invoke("main.onCurrentCitywideSettingsLoaded", new object[0]);
        }

        #region Roads
        public bool FindReferenceRoad(Entity entity, out DynamicBuffer<AggregateElement> elements, out Entity refRoad)
        {
            refRoad = default;
            if (!EntityManager.TryGetBuffer(entity, true, out elements)) return false;
            if (!EntityManager.TryGetComponent<EdgeGeometry>(elements[0].m_Edge, out var geom0)) return false;
            if (!EntityManager.TryGetComponent<EdgeGeometry>(elements[^1].m_Edge, out var geomLast)) return false;
            refRoad = math.length(geom0.m_Bounds.min) < math.length(geomLast.m_Bounds.min) ? elements[0].m_Edge : elements[^1].m_Edge;
            return true;
        }

        public bool FindReferenceRoad(Entity entity, out DynamicBuffer<ADRNameAggregateElement> elements, out Entity refRoad)
        {
            refRoad = default;
            if (!EntityManager.TryGetBuffer(entity, true, out elements) || elements.Length == 0) return false;
            if (!EntityManager.TryGetComponent<EdgeGeometry>(elements[0].m_Edge, out var geom0)) return false;
            if (!EntityManager.TryGetComponent<EdgeGeometry>(elements[^1].m_Edge, out var geomLast)) return false;
            refRoad = math.length(geom0.m_Bounds.min) < math.length(geomLast.m_Bounds.min) ? elements[0].m_Edge : elements[^1].m_Edge;
            return true;
        }
        public bool GetRoadNameList(Entity refRoad, out AdrNameFile roadsNamesList)
        {
            Entity refDistrict = EntityManager.TryGetComponent<BorderDistrict>(refRoad, out var refDistrictBorders) ? refDistrictBorders.m_Left == default ? refDistrictBorders.m_Right : refDistrictBorders.m_Left : default;
            return TryGetRoadNamesList(refDistrict, out roadsNamesList);
        }

        public float2 GetZeroMarkerPosition()
        {
            return default;
        }

        #endregion


        #region Citizen & Pet
        internal bool TryGetNameList(bool male, out AdrNameFile names) => namesetSystem.GetForGuid(male ? CurrentCitySettings.CitizenMaleNameOverrides : CurrentCitySettings.CitizenFemaleNameOverrides, out names);

        internal bool TryGetSurnameList(out AdrNameFile listForSurnames) => namesetSystem.GetForGuid(CurrentCitySettings.CitizenSurnameOverrides, out listForSurnames);

        internal string DoNameFormat(string name, string surname) => CurrentCitySettings.surnameAtFirst ? $"{surname} {name}" : $"{name} {surname}";
        internal bool TryGetDogsList(out AdrNameFile listForDogs) => namesetSystem.GetForGuid(CurrentCitySettings.CitizenDogOverrides, out listForDogs);
        internal bool TryGetRoadNamesList(Entity district, out AdrNameFile roadsNamesList)
            => (EntityManager.TryGetComponent<ADRDistrictData>(district, out var adrDistrict) && adrDistrict.m_roadsNamesId != Guid.Empty && namesetSystem.GetForGuid(adrDistrict.m_roadsNamesId, out roadsNamesList))
                || namesetSystem.GetForGuid(CurrentCitySettings.DefaultRoadNameOverrides, out roadsNamesList);

        internal bool TryGetDistrictNamesList(out AdrNameFile districtNamesList) => namesetSystem.GetForGuid(CurrentCitySettings.DefaultDistrictNameOverrides, out districtNamesList);
        #endregion


        #region Serialization

        public const int CURRENT_VERSION = 1;


        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out uint version);
            if (version > CURRENT_VERSION)
            {
                throw new Exception($"Invalid version of {GetType()}!");
            }
            if (version == 0)
            {

#pragma warning disable CS0618 // O tipo ou membro é obsoleto
#pragma warning disable CS0612 // O tipo ou membro é obsoleto
                reader.Read(out string autoColorData);
                try
                {
                    var settings = XmlUtils.DefaultXmlDeserialize<AdrCitywideSettingsLegacy>(new string(autoColorData)) ?? new();
                    CurrentCitySettings = AdrCitywideSettings.FromLegacy(settings);
                }
                catch (Exception e)
                {
                    LogUtils.DoWarnLog($"AdrMainSystem: Could not load settings from the City!!!\n{e}");
                }
#pragma warning restore CS0612 // O tipo ou membro é obsoleto
#pragma warning restore CS0618 // O tipo ou membro é obsoleto
            }
            else
            {
                CurrentCitySettings = new AdrCitywideSettings();
                reader.Read(CurrentCitySettings);
            }

        }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(CURRENT_VERSION);
            writer.Write(CurrentCitySettings);
        }

        public void SetDefaults(Context context)
        {
            CurrentCitySettings = new();
        }
        #endregion
    }
}
