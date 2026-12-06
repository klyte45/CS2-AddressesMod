using Belzont.Interfaces;
using Belzont.Utils;
using Colossal.Entities;
using Colossal.Mathematics;
using Colossal.OdinSerializer.Utilities;
using Game;
using Game.Areas;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Companies;
using Game.Net;
using Game.Objects;
using Game.Prefabs;
using Game.SceneFlow;
using Game.UI;
using Game.UI.Localization;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Entities;
using Unity.Mathematics;
using static Game.UI.NameSystem;
using AreaType = Game.Zones.AreaType;
using CargoTransportStation = Game.Buildings.CargoTransportStation;

namespace BelzontAdr
{
    public class AdrNameSystemOverrides : Redirector, IRedirectable
    {
        public void DoPatches(World world)
        {
            prefabSystem = world.GetExistingSystemManaged<PrefabSystem>();
            adrMainSystem = world.GetOrCreateSystemManaged<AdrMainSystem>();
            m_nameSystem = world.GetOrCreateSystemManaged<NameSystem>();
            entityManager = world.EntityManager;
            entityExists = entityManager.UniversalQuery.GetEntityQueryMask();
            m_EndFrameBarrier = world.GetOrCreateSystemManaged<EndFrameBarrier>();
            m_adrHighwayRoutesSystem = world.GetOrCreateSystemManaged<AdrHighwayRoutesSystem>();
            var getCitizenName = typeof(NameSystem).GetMethod("GetCitizenName", RedirectorUtils.allFlags);
            AddRedirect(getCitizenName, GetType().GetMethod(nameof(GetCitizenName), RedirectorUtils.allFlags));

            var getName = typeof(NameSystem).GetMethod("GetName", RedirectorUtils.allFlags);
            AddReversePatch(getName, GetType().GetMethod(nameof(Original_GetName), RedirectorUtils.allFlags));
            AddRedirect(getName, GetType().GetMethod(nameof(GetName), RedirectorUtils.allFlags));

            var getRenderedLabelName = typeof(NameSystem).GetMethod("GetRenderedLabelName", RedirectorUtils.allFlags);
            AddRedirect(getRenderedLabelName, GetType().GetMethod(nameof(GetRenderedLabelName), RedirectorUtils.allFlags));

            var getSpawnableBuildingName = typeof(NameSystem).GetMethod("GetSpawnableBuildingName", RedirectorUtils.allFlags);
            AddRedirect(getSpawnableBuildingName, GetType().GetMethod(nameof(GetSpawnableBuildingName), RedirectorUtils.allFlags));

            var getMarkerTransportStopName = typeof(NameSystem).GetMethod("GetMarkerTransportStopName", RedirectorUtils.allFlags);
            AddRedirect(getMarkerTransportStopName, GetType().GetMethod(nameof(GetMarkerTransportStopName), RedirectorUtils.allFlags));

            var getStaticTransportStopName = typeof(NameSystem).GetMethod("GetStaticTransportStopName", RedirectorUtils.allFlags);
            AddRedirect(getStaticTransportStopName, GetType().GetMethod(nameof(GetStaticTransportStopName), RedirectorUtils.allFlags));

            var getFamilyName = typeof(NameSystem).GetMethod("GetFamilyName", RedirectorUtils.allFlags);
            AddRedirect(getFamilyName, GetType().GetMethod(nameof(GetFamilyName), RedirectorUtils.allFlags));

            var getResidentName = typeof(NameSystem).GetMethod("GetResidentName", RedirectorUtils.allFlags);
            AddRedirect(getResidentName, GetType().GetMethod(nameof(GetResidentName), RedirectorUtils.allFlags));
        }
        private static PrefabSystem prefabSystem;
        private static EntityManager entityManager;
        private static EndFrameBarrier m_EndFrameBarrier;
        private static AdrMainSystem adrMainSystem;
        private static EntityQueryMask entityExists;
        private static NameSystem m_nameSystem;
        private static AdrHighwayRoutesSystem m_adrHighwayRoutesSystem;
        private static readonly Regex RemoveBrandSegment =
            new(@"([^|}]|^)*\{brand\}([^{|]|$)*", RegexOptions.Compiled);
        private static readonly Regex RemoveDistrictSegment =
            new(@"([^|}]|^)*\{district\}([^{|]|$)*", RegexOptions.Compiled);
        private static bool s_loggedAddressFormatFailure;


        public static bool GetRenderedLabelName(ref string __result, ref NameSystem __instance, ref Entity entity)
        {
            if (TryFormatAdrHighwayLabel(entity, includeDirection: true, out __result))
            {
                return false;
            }

            Name n = default;
            if (GetName_Internal(ref n, ref __instance, entity))
            {
                return true;
            }
            __result = n.Translate();
            return false;
        }

        /// <summary>
        /// ADR highway world-label markup. When <paramref name="includeDirection"/> is false,
        /// the yellow route-code line is only <c>prefix-suffix</c> (used for two-way segment placements).
        /// </summary>
        public static bool TryFormatAdrHighwayLabel(Entity entity, bool includeDirection, out string result)
        {
            result = null;
            if (!TryGetAdrHighwayRegistryName(entity, out var hwData, out var aggData))
            {
                return false;
            }

            var hwDirectionSuffix = "";
            var hwDirectionPrefix = "";
            if (includeDirection
                && aggData.routeDirection != ADRNameAggregateHighwayData.RouteDirection.NONE)
            {
                if (AdrModData.Instance.DisplayDirectionBeforeNameLabel)
                {
                    hwDirectionPrefix = Name.LocalizedName($"K45::ADR.vuio[RouteDirectionShort.{aggData.routeDirection}]").Translate() + " ";
                }
                else
                {
                    hwDirectionSuffix = " " + Name.LocalizedName($"K45::ADR.vuio[RouteDirectionShort.{aggData.routeDirection}]").Translate();
                }
            }

            result = m_nameSystem.TryGetCustomName(entity, out var customName)
                ? $"<color=\"yellow\">{hwDirectionPrefix}{hwData.prefix}-{hwData.suffix}{hwDirectionSuffix}</color>\n{customName}"
                : $"<color=\"yellow\">{hwDirectionPrefix}{hwData.prefix}-{hwData.suffix}{hwDirectionSuffix}</color>\n{hwData.name}";
            return true;
        }
        private static bool GetMarkerTransportStopName(ref Name __result, ref NameSystem __instance, ref Entity stop)
        {
            Entity entity = stop;
            int num = 0;
            while (num < 8 && entityManager.TryGetComponent(entity, out Owner owner))
            {
                entity = owner.m_Owner;
                num++;
            }
            if (entity != stop)
            {
                __result = __instance.GetName(entity);
                return false;
            }
            return true;
        }
        private static bool GetStaticTransportStopName(ref Name __result, ref NameSystem __instance, ref Entity stop)
        {
            BuildingUtils.GetAddress(entityManager, stop, out Entity roadEntity, out int num);
            string roadName = GetAggregateName(out var pattern, out var genName, roadEntity)
               ? Original_GetName(m_nameSystem, roadEntity).Translate()
               : pattern.Replace("{name}", genName);
            string numberText = AdrRoadAddressNumbering.FormatHouseNumber(num);

            var customFmt = adrMainSystem?.CurrentCitySettings?.AddressFormatPattern;
            if (!string.IsNullOrEmpty(customFmt))
            {
                GetDistrictForEntity(stop, num, out string districtName, out var _);
                __result = Name.CustomName(ApplyCustomAddressFormat(customFmt, numberText, roadName, districtName, null));
                return false;

            }

            __result = NameSystem.Name.FormattedName("Assets.ADDRESS_NAME_FORMAT", new string[]
               {
                        "ROAD",
                        roadName,
                        "NUMBER",
                        numberText
               });
            return false;
        }

        private static void GetDistrictForEntity(Entity buildingEntity, int num, out string districtName, out bool found)
        {
            BorderDistrict border;
            districtName = null;
            found = false;
            if (entityManager.TryGetComponent<Building>(buildingEntity, out var building))
            {

                if (!entityManager.TryGetComponent(building.m_RoadEdge, out border))
                {
                    return;
                }
            }
            else if (entityManager.TryGetComponent<Attached>(buildingEntity, out var attached))
            {
                if (!entityManager.TryGetComponent(attached.m_Parent, out border))
                {
                    return;
                }
            }
            else
            {
                return;
            }

            Entity district;
            if (!entityManager.TryGetComponent<Curve>(building.m_RoadEdge, out var curve) ||
                     !entityManager.TryGetComponent<Game.Objects.Transform>(buildingEntity, out var transform))
            {
                district = border.m_Left;
            }
            else
            {
                float2 x2 = transform.m_Position.xz - MathUtils.Position(curve.m_Bezier, 0.5f).xz;
                float2 y2 = MathUtils.Right(MathUtils.Tangent(curve.m_Bezier, 0.5f).xz);
                district = math.dot(x2, y2) > 0f ? border.m_Right : border.m_Left;
            }

            districtName = district == Entity.Null ? null : m_nameSystem.GetName(district).Translate();
            found = true;
            return;
        }

        private static bool GetSpawnableBuildingName(ref Name __result, ref Entity building, ref Entity zone, ref bool omitBrand)
        {
            BuildingUtils.GetAddress(entityManager, building, out Entity aggregateEntity, out int num);
            string roadName = GetAggregateName(out var pattern, out var genName, aggregateEntity)
                ? Original_GetName(m_nameSystem, aggregateEntity).Translate()
                : pattern.Replace("{name}", genName);
            string numberText = AdrRoadAddressNumbering.FormatHouseNumber(num);
            bool hasBrandCapability = !omitBrand && entityManager.TryGetComponent<ZoneData>(zone, out var prefab) && prefab.m_AreaType != AreaType.Residential;
            string brandId = hasBrandCapability ? GetBrandId(building) : null;

            var customFmt = adrMainSystem?.CurrentCitySettings?.AddressFormatPattern;
            if (!string.IsNullOrEmpty(customFmt))
            {
                GetDistrictForEntity(building, num, out string districtName, out var _);
                __result = Name.CustomName(ApplyCustomAddressFormat(customFmt, numberText, roadName, districtName, Name.LocalizedName(brandId).Translate()));
                return false;
            }

            if (hasBrandCapability && brandId != null)
            {
                __result = NameSystem.Name.FormattedName("Assets.NAMED_ADDRESS_NAME_FORMAT", new string[]
                {
                    "NAME",
                    brandId,
                    "ROAD",
                    roadName,
                    "NUMBER",
                    numberText
                });
                return false;
            }
            __result = NameSystem.Name.FormattedName("Assets.ADDRESS_NAME_FORMAT", new string[]
            {
                "ROAD",
                roadName,
                "NUMBER",
                numberText
            });
            return false;
        }

        private static string ApplyCustomAddressFormat(string formatPattern, string number, string street, string district, string brand)
        {
            try
            {
                if (brand.IsNullOrWhitespace())
                {
                    formatPattern = RemoveBrandSegment.Replace(formatPattern, _ => string.Empty);
                }
                if (district.IsNullOrWhitespace())
                {
                    formatPattern = RemoveDistrictSegment.Replace(formatPattern, _ => string.Empty);
                }
                formatPattern = formatPattern.Replace("|", "");
                string result = formatPattern
                    .Replace("{number}", number ?? "")
                    .Replace("{street}", street ?? "")
                    .Replace("{district}", district ?? "")
                    .Replace("{brand}", brand ?? "");
                while (result.Contains("  "))
                    result = result.Replace("  ", " ");
                return result.Trim();
            }
            catch (Exception e)
            {
                if (!s_loggedAddressFormatFailure)
                {
                    s_loggedAddressFormatFailure = true;
                    LogUtils.DoErrorLog($"ApplyCustomAddressFormat failed; using fallback. Pattern='{formatPattern}' Exception={e}");
                }
                return $"{number ?? ""} {street ?? ""}".Trim();
            }
        }

        private static string GetBrandId(Entity building)
        {
            DynamicBuffer<Renter> buffer = entityManager.GetBuffer<Renter>(building, true);
            for (int i = 0; i < buffer.Length; i++)
            {
                if (entityManager.TryGetComponent(buffer[i].m_Renter, out CompanyData companyData))
                {
                    return GetId(companyData.m_Brand, true);
                }
            }
            return null;
        }

        private static Name Original_GetName(NameSystem __instance, Entity entity, bool omitBrand = false) => throw new NotImplementedException("It's a stub");

        private static bool GetName(ref Name __result, ref NameSystem __instance, Entity entity)
        {
            return GetName_Internal(ref __result, ref __instance, entity);
        }
        private static bool GetName_Internal(ref Name __result, ref NameSystem __instance, Entity entity, bool omitAddressQualifier = false)
        {
            if (__instance.TryGetCustomName(entity, out string name))
            {
                __result = NameSystem.Name.CustomName(name);
                return false;
            }

            // ACT-04: edge with ADR link → name the ADR host (not vanilla Aggregated.m_Aggregate).
            if (AdrRoadAddressNumbering.TryGetAdrAggregate(entityManager, entity, out Entity adrFromEdge)
                && adrFromEdge != entity)
            {
                return GetName_Internal(ref __result, ref __instance, adrFromEdge, omitAddressQualifier);
            }

            if (entityManager.TryGetComponent<ADRRegionCityReference>(entity, out var cityRef) && entityManager.TryGetComponent<ADRRegionCity>(cityRef.cityEntity, out var cityData))
            {
                __result = Name.CustomName(cityData.name.ToString());
                return false;
            }

            if (entityManager.HasComponent<Household>(entity))
            {
                if (!adrMainSystem.TryGetSurnameList(out var surnames)) return true;
                DynamicBuffer<HouseholdCitizen> buffer = entityManager.GetBuffer<HouseholdCitizen>(entity, false);
                var hasMale = false;
                for (int i = 0; i < buffer.Length; i++)
                {
                    if (entityManager.TryGetComponent((Entity)buffer[i], out Citizen citizen) && (citizen.m_State & CitizenFlags.Male) != CitizenFlags.None)
                    {
                        hasMale = true;
                        break;
                    }
                }
                __result = NameSystem.Name.FormattedName("K45::ADR.main[localesFmt.household]", "surname", GenerateSurname(hasMale, surnames, entity));
                return false;
            }
            if (entityManager.HasComponent<HouseholdPet>(entity))
            {
                entityManager.TryGetComponent<PrefabRef>(entity, out var petPrefabRef);
                entityManager.TryGetComponent<HouseholdPetData>(petPrefabRef, out var petData);
                switch (petData.m_Type)
                {
                    case PetType.Dog:
                        if (!adrMainSystem.TryGetDogsList(out var dogs)) return true;
                        __result = NameSystem.Name.CustomName(GetFromList(dogs, entity));
                        return false;
                    default:
                        return true;
                }
            }
            // Vanilla Aggregate whose every member edge shares one ADR host → that ADR name
            // (VTO / callers that still resolve Aggregated.m_Aggregate after a full ADR association).
            // Mixed S1 remainder keeps the vanilla Aggregate path below (split naming).
            if (entityManager.HasComponent<Aggregate>(entity)
                && !entityManager.HasComponent<ADRNameAggregate>(entity)
                && TryGetSoleAdrHostForVanillaAggregate(entity, out Entity soleAdr)
                && soleAdr != entity)
            {
                return GetName_Internal(ref __result, ref __instance, soleAdr, omitAddressQualifier);
            }
            if (entityManager.HasComponent<Aggregate>(entity) || entityManager.HasComponent<ADRNameAggregate>(entity))
            {
                var shallRunOrignal = GetAggregateName(out var pattern, out var genName, entity);
                if (!shallRunOrignal)
                {
                    __result = Name.CustomName(entityManager.HasComponent<Building>(entity) || omitAddressQualifier ? genName : pattern.Replace("{name}", genName));
                }
                return shallRunOrignal;
            }
            if (entityManager.HasComponent<District>(entity))
            {
                return GetDistrictName(__instance, ref __result, entity);
            }
            if (entityManager.TryGetComponent<ADRVehicleData>(entity, out var vehicleData) && !vehicleData.calculatedConvoyPrefix.IsEmpty)
            {
                if (vehicleData.serialOwnerSource != Entity.Null && entityManager.TryGetComponent<ADRVehicleBuildingOrigin>(vehicleData.serialOwnerSource, out var spawnerData))
                {
                    __result = spawnerData.kind switch
                    {
                        ADRVehicleBuildingOrigin.VehicleSourceKind.PublicTransport_Bus
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.PublicTransport
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.PublicTransport_Taxi
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Hospital
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Police
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Deathcare
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.FireResponse
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Garbage
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Maintenance
                        or ADRVehicleBuildingOrigin.VehicleSourceKind.Post
                          => Name.CustomName($"{vehicleData.calculatedConvoyPrefix} ({Original_GetName(__instance, entity).Translate()})"),
                        _ => Name.CustomName($"{vehicleData.calculatedPlate} ({Original_GetName(__instance, entity).Translate()})")
                    };
                }
                else
                {
                    __result = Name.CustomName($"{vehicleData.calculatedPlate} ({Original_GetName(__instance, entity).Translate()})");
                }
                return false;
            }
            var original = entity;
            while (entityManager.TryGetComponent<Owner>(entity, out var owner))
            {
                entity = owner.m_Owner;
                if (__instance.TryGetCustomName(entity, out name))
                {
                    __result = NameSystem.Name.CustomName(name);
                    return false;
                }
            }
            if (entityManager.TryGetComponent<ADREntityManualBuildingRef>(entity, out var manualRef) && entityExists.MatchesIgnoreFilter(manualRef.m_refNamedEntity))
            {
                GetName_Internal(ref __result, ref __instance, manualRef.m_refNamedEntity, true);
                if (original != entity && !entityManager.HasComponent<Game.Routes.TransportStop>(original))
                {
                    __result = Name.CustomName($"{Original_GetName(__instance, original).Translate()} ({__result.Translate()})");
                }
                return false;
            }
            if (entityManager.TryGetComponent<Building>(entity, out var buildingData))
            {
                if (
                    ((adrMainSystem.CurrentCitySettings.roadNameAsNameStation && entityManager.HasComponent<PublicTransportStation>(entity))
                    || (adrMainSystem.CurrentCitySettings.roadNameAsNameCargoStation && entityManager.HasComponent<CargoTransportStation>(entity)))
                    && entityManager.HasComponent<Aggregated>(buildingData.m_RoadEdge))
                {
                    Entity refAggregate = GetMainReferenceAggregate(entity, buildingData);
                    if (refAggregate == Entity.Null)
                    {
                        return true;
                    }

                    __result = __instance.TryGetCustomName(refAggregate, out name) ? Name.CustomName(name)
                        : GetAggregateName(out _, out string roadName, refAggregate) ? __instance.GetName(refAggregate)
                        : Name.CustomName(roadName);

                    if (original != entity && !entityManager.HasComponent<Game.Routes.TransportStop>(original))
                    {
                        __result = Name.CustomName($"{Original_GetName(__instance, original).Translate()} ({__result.Translate()})");
                    }
                    return false;
                }
            }

            return true;
        }

        private static bool GetDistrictName(NameSystem __instance, ref Name __result, Entity entity)
        {
            var shallRunOrignal = GetDistrictName(out var pattern, out var genName, entity);
            __result = shallRunOrignal ? Original_GetName(__instance, entity) : Name.CustomName(pattern.Replace("{name}", genName));
            return false;
        }

        internal static Entity GetMainReferenceAggregate(Entity entity, Building buildingData)
        {
            Queue<Entity> roadsToMap = new Queue<Entity>();
            HashSet<Entity> roadsMapped = new();
            roadsToMap.Enqueue(buildingData.m_RoadEdge);
            Entity refAggregate = Entity.Null;
            int maxIterations = 30;
            while (roadsToMap.TryDequeue(out Entity nextItem))
            {
                if (maxIterations-- == 0) break;
                if (!entityManager.TryGetComponent<Aggregated>(nextItem, out var aggNextItem)) continue;
                var hasAggRef = entityManager.TryGetComponent<ADREntityStationRef>(aggNextItem.m_Aggregate, out var aggregationStationRef);
                if (!AdrNetKindUtil.IsRoadEdge(entityManager, nextItem) || (hasAggRef && aggregationStationRef.m_refStationBuilding != Entity.Null && aggregationStationRef.m_refStationBuilding != entity))
                {
                    if (roadsMapped.Add(nextItem) && entityManager.TryGetComponent(nextItem, out Edge edge))
                    {
                        if (entityManager.TryGetBuffer(edge.m_Start, true, out DynamicBuffer<ConnectedEdge> connectedStart))
                        {
                            for (int k = 0; k < connectedStart.Length; k++)
                            {
                                if (!roadsMapped.Contains(connectedStart[k].m_Edge))
                                {
                                    roadsToMap.Enqueue(connectedStart[k].m_Edge);
                                }
                            }
                        }
                        if (entityManager.TryGetBuffer(edge.m_End, true, out DynamicBuffer<ConnectedEdge> connectedEnd))
                        {
                            for (int k = 0; k < connectedEnd.Length; k++)
                            {
                                if (!roadsMapped.Contains(connectedEnd[k].m_Edge))
                                {
                                    roadsToMap.Enqueue(connectedEnd[k].m_Edge);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (hasAggRef)
                    {
                        if (aggregationStationRef.m_refStationBuilding != entity)
                        {
                            EntityCommandBuffer entityCommandBuffer = m_EndFrameBarrier.CreateCommandBuffer();
                            aggregationStationRef.m_refStationBuilding = entity;
                            entityCommandBuffer.SetComponent(aggNextItem.m_Aggregate, aggregationStationRef);
                        }
                    }
                    else
                    {
                        EntityCommandBuffer entityCommandBuffer = m_EndFrameBarrier.CreateCommandBuffer();
                        aggregationStationRef = new()
                        {
                            m_refStationBuilding = entity
                        };
                        entityCommandBuffer.AddComponent(aggNextItem.m_Aggregate, aggregationStationRef);
                    }
                    refAggregate = AdrRoadAddressNumbering.TryGetAdrAggregate(entityManager, nextItem, out var adrAggregate)
                        ? adrAggregate
                        : aggNextItem.m_Aggregate;
                    break;
                }
            }

            return refAggregate;
        }


        /// <summary>
        /// When every edge on a vanilla <see cref="Aggregate"/> is linked to the same ADR name-aggregate, that host owns the display name.
        /// Returns false when any edge is unlinked (S1 remainder) or ADR hosts differ.
        /// </summary>
        private static bool TryGetSoleAdrHostForVanillaAggregate(Entity vanillaAggregate, out Entity adrAggregate)
        {
            adrAggregate = Entity.Null;
            if (!entityManager.TryGetBuffer(vanillaAggregate, true, out DynamicBuffer<AggregateElement> elements)
                || elements.Length == 0)
            {
                return false;
            }

            Entity sole = Entity.Null;
            for (int i = 0; i < elements.Length; i++)
            {
                if (!AdrRoadAddressNumbering.TryGetAdrAggregate(entityManager, elements[i].m_Edge, out Entity linked))
                {
                    return false;
                }
                if (sole == Entity.Null)
                {
                    sole = linked;
                }
                else if (sole != linked)
                {
                    return false;
                }
            }

            adrAggregate = sole;
            return sole != Entity.Null;
        }

        /// <summary>
        /// Name priority for ADR aggregates (same as pre-ACT-01 Aggregate highway rules, ADR host only):
        /// 1. Custom name (SIP/tool) — wins over highway and nameset
        /// 2. Road kind + non-default <see cref="ADRNameAggregateHighwayData.highwayDataId"/> → registry highway name
        /// 3. Road kind → nameset + road-prefix rules (prefab <see cref="RoadData"/> only; no TrackData fake)
        /// 4. Non-road kinds → ADR locale default name per kind (<c>K45::ADR.main[netKind.*]</c>; vanilla AggregateNet has no usable translation)
        /// Vanilla Aggregate-only roads never enter the highway branch.
        /// </summary>
        private static bool GetAggregateName(out string format, out string name, Entity entity)
        {
            name = format = null;
            // Custom name: defer to NameSystem original path (callers use Original_GetName / GetName).
            if (m_nameSystem.TryGetCustomName(entity, out _)) return true;

            Entity refRoad;
            bool fullBridge = true;
            bool anyElevated = false;

            if (entityManager.HasComponent<ADRNameAggregate>(entity))
            {
                if (!adrMainSystem.FindReferenceRoad(entity, out DynamicBuffer<ADRNameAggregateElement> adrElements, out refRoad)) return true;
                for (int i = 0; i < adrElements.Length; i++)
                {
                    if (entityManager.TryGetComponent<Game.Net.Elevation>(adrElements[i].m_Edge, out var elevData) && elevData.m_Elevation[0] >= 6)
                    {
                        anyElevated = true;
                    }
                    else
                    {
                        fullBridge = false;
                    }
                }
            }
            else
            {
                if (!adrMainSystem.FindReferenceRoad(entity, out DynamicBuffer<AggregateElement> elements, out refRoad)) return true;
                for (int i = 0; i < elements.Length; i++)
                {
                    if (entityManager.TryGetComponent<Game.Net.Elevation>(elements[i].m_Edge, out var elevData) && elevData.m_Elevation[0] >= 6)
                    {
                        anyElevated = true;
                    }
                    else
                    {
                        fullBridge = false;
                    }
                }
            }

            if (!AdrNetKindUtil.TryResolveOwnerKind(entityManager, entity, refRoad, out AdrNetKind kind)
                || kind == AdrNetKind.None)
            {
                return true;
            }

            if (kind != AdrNetKind.Road)
            {
                // Vanilla AggregateNet assets have no player-facing localization — use ADR kind defaults.
                string localeId = AdrNetKindUtil.GetDefaultNameLocaleId(kind);
                if (localeId == null)
                {
                    return true;
                }

                format = "{name}";
                name = Name.LocalizedName(localeId).Translate();
                return false;
            }

            // Highway registry: format keeps the long registry name (labels / address pattern);
            // name is the route code (yellow label line) so station/omit-qualifier callers get a usable string.
            if (TryGetAdrHighwayRegistryName(entity, out var hwData, out _))
            {
                format = hwData.name;
                name = $"{hwData.prefix}-{hwData.suffix}";
                return false;
            }

            if (!adrMainSystem.GetRoadNameList(refRoad, out var roadsNamesList)) return true;
            if (!entityManager.TryGetComponent<PrefabRef>(refRoad, out var roadPrefab)) return true;
            // Prefab RoadData only — do not fake TrackData into RoadData for road naming.
            if (!entityManager.TryGetComponent<RoadData>(roadPrefab, out var roadData)) return true;

            var forwardCarLanes = 0;
            var roadWidthM = 0f;
            if (entityManager.TryGetComponent<Composition>(refRoad, out var refRoadComposition))
            {
                if (entityManager.HasBuffer<NetCompositionLane>(refRoadComposition.m_Edge))
                {
                    var compLanes = entityManager.GetBuffer<NetCompositionLane>(refRoadComposition.m_Edge, true);
                    for (int i = 0; i < compLanes.Length; i++)
                    {
                        if ((compLanes[i].m_Flags & LaneFlags.Road) != 0 && (compLanes[i].m_Flags & LaneFlags.Invert) == 0)
                            forwardCarLanes++;
                    }
                }
                if (entityManager.TryGetComponent<NetCompositionData>(refRoadComposition.m_Edge, out var compData))
                    roadWidthM = compData.m_Width;
            }

            var prefixCtx = new AdrRoadPrefixContext
            {
                RoadData = roadData,
                FullBridge = fullBridge,
                AnyElevated = anyElevated,
                ForwardCarLanes = forwardCarLanes,
                RoadWidthM = roadWidthM
            };
            format = adrMainSystem.CurrentCitySettings.roadPrefixSetting.GetFirstApplicable(prefixCtx).FormatPattern;

            name = GetFromList(roadsNamesList, entity, allowNull: true);
            return false;
        }

        /// <summary>
        /// Resolves highway registry data from an ADR name-aggregate only.
        /// Does not read vanilla Aggregate or former Aggregate-hosted highway components.
        /// </summary>
        private static bool TryGetAdrHighwayRegistryName(Entity entity, out HighwayData hwData, out ADRNameAggregateHighwayData highwayData)
        {
            hwData = null;
            highwayData = default;
            return entityManager.HasComponent<ADRNameAggregate>(entity)
                && entityManager.TryGetComponent(entity, out highwayData)
                && highwayData.HasHighwayRoute
                && m_adrHighwayRoutesSystem != null
                && m_adrHighwayRoutesSystem.TryGetHighwayData(highwayData.highwayDataId, out hwData);
        }


        private static bool GetDistrictName(out string format, out string name, Entity entity)
        {
            name = format = null;
            if (!adrMainSystem.TryGetDistrictNamesList(out var districtNamesList)) return true;

            format = "{name}";// adrMainSystem.CurrentCitySettings.RoadPrefixSetting.GetFirstApplicable(roadData).FormatPattern;

            name = GetFromList(districtNamesList, entity, allowNull: true);
            return false;
        }

        private static bool GetCitizenName(ref Name __result, ref Entity entity)
        {
            var isCitizen = entityManager.TryGetComponent(entity, out Citizen citizen);
            if (!isCitizen) return true;
            return CommonGetCitizenName(ref __result, entity, citizen);
        }

        private static bool GetResidentName(ref Name __result, Entity entity)
        {
            return !entityManager.TryGetComponent(entity, out Game.Creatures.Resident resident)
                || !entityManager.TryGetComponent(resident.m_Citizen, out Citizen citizen)
                || CommonGetCitizenName(ref __result, entity, citizen);
        }

        private static bool CommonGetCitizenName(ref Name __result, Entity entity, Citizen citizen)
        {
            bool male = (citizen.m_State & CitizenFlags.Male) != CitizenFlags.None;
            var hasListForNames = adrMainSystem.TryGetNameList(male, out var listForNames);
            var hasListForSurnames = adrMainSystem.TryGetSurnameList(out var listForSurnames);
            if (!hasListForNames && !hasListForSurnames)
            {
                return true;
            }
            string name, surname;
            if (hasListForNames)
            {
                name = GetFromList(listForNames, entity, namesToExtract: adrMainSystem.CurrentCitySettings.MaximumGeneratedGivenNames);
            }
            else
            {
                var id = GetId(entity, true);
                if (id is null) return true;
                GameManager.instance.localizationManager.activeDictionary.TryGetValue(id, out name);
            }
            HouseholdMember householdMemberData = entityManager.GetComponentData<HouseholdMember>(entity);
            surname = GenerateSurname(male, listForSurnames, householdMemberData.m_Household);
            __result = Name.CustomName(adrMainSystem.DoNameFormat(name, surname));
            return false;
        }

        private static string GenerateSurname(bool male, AdrNameFile listForSurnames, Entity household)
            => listForSurnames != null ? GetFromList(listForSurnames, household, namesToExtract: adrMainSystem.CurrentCitySettings.MaximumGeneratedSurnames, isAlternative: male)
                            : GameManager.instance.localizationManager.activeDictionary.TryGetValue(GetGenderedLastNameId(household, male), out var surname) ? surname
                            : "???";

        private static ADRRandomizationData? GetAdrLocData(Entity entity, bool allowNull)
        {
            if (!entityManager.TryGetComponent(entity, out ADRRandomizationData data))
            {
                if (allowNull)
                {
                    return null;
                }
            }

            if (data.SeedIdentifier == 0)
            {
                data.Redraw();
                entityManager.SetComponentData(entity, data);
            }

            return data;
        }

        private static string GetFromList(AdrNameFile namesFile, Entity entityRef, int namesToExtract = 1, bool isAlternative = false, bool allowNull = false)
        {
            var adrLoc = GetAdrLocData(entityRef, allowNull);
            if (adrLoc == null) return null;
            var adrLocEnsured = adrLoc ?? throw new System.Exception("IMPUSSIBRU");
            var name = new HashSet<string>();
            var currentValue = adrLocEnsured.SeedIdentifier;
            var refList = isAlternative ? namesFile.ValuesAlternative : namesFile.Values;

            var countNames = (uint)refList.Count;
            for (int i = 0; i < namesToExtract; i++)
            {
                var idx = currentValue % (countNames + 1);
                if (idx < countNames || currentValue == 0)
                {
                    name.Add(refList[(int)(currentValue % countNames)]);
                }
                else if (i == 0)
                {
                    i--;
                }
                currentValue /= countNames + 1;
            }
            var result = string.Join(" ", name);
            if (BasicIMod.VerboseMode) LogUtils.DoVerboseLog($"Generated name for Entity {entityRef}: '{result}' ({adrLocEnsured.SeedIdentifier} x{namesToExtract} - ALT = {isAlternative})");
            return result;
        }

        private static string GetGenderedLastNameId(Entity household, bool male)
        {
            if (household == Entity.Null)
            {
                return null;
            }
            if (!entityManager.TryGetComponent(household, out PrefabRef refData) || !prefabSystem.GetPrefab<PrefabBase>(refData).TryGet(out RandomGenderedLocalization randomGenderedLocalization))
            {
                return GetId(household, true);
            }
            string text = male ? randomGenderedLocalization.m_MaleID : randomGenderedLocalization.m_FemaleID;
            return entityManager.TryGetBuffer(household, true, out DynamicBuffer<RandomLocalizationIndex> dynamicBuffer) && dynamicBuffer.Length > 0
                ? LocalizationUtils.AppendIndex(text, dynamicBuffer[0])
                : text;
        }

        private static string GetId(Entity entity, bool useRandomLocalization = true)
        {
            if (entity == Entity.Null)
            {
                return null;
            }
            Entity entity2 = Entity.Null;
            if (entityManager.TryGetComponent(entity, out PrefabRef prefabRef))
            {
                entity2 = prefabRef.m_Prefab;
            }
            SpawnableBuildingData spawnableBuildingData;
            if (!entityManager.HasComponent<SignatureBuildingData>(entity2) && entityManager.TryGetComponent(entity2, out spawnableBuildingData))
            {
                entity2 = spawnableBuildingData.m_ZonePrefab;
            }
            if (entityManager.HasComponent<ChirperAccountData>(entity) || entityManager.HasComponent<BrandData>(entity))
            {
                entity2 = entity;
            }
            if (!(entity2 != Entity.Null))
            {
                return string.Empty;
            }
            if (!prefabSystem.TryGetPrefab(entity2, out PrefabBase prefabBase))
            {
                return "Assets.NAME[" + prefabSystem.GetObsoleteID(entity2).GetName() + "]";
            }
            if (!prefabBase.TryGet(out Localization localization))
            {
                return "Assets.NAME[" + prefabBase.name + "]";
            }
            DynamicBuffer<RandomLocalizationIndex> dynamicBuffer;
            if (useRandomLocalization && localization is RandomLocalization && entityManager.TryGetBuffer(entity, true, out dynamicBuffer) && dynamicBuffer.Length > 0)
            {
                return LocalizationUtils.AppendIndex(localization.m_LocalizationID, dynamicBuffer[0]);
            }
            return localization.m_LocalizationID;
        }
        private static bool GetFamilyName(ref NameSystem __instance, ref Entity household, ref Name __result)
        {
            if (!adrMainSystem.TryGetSurnameList(out var listForSurnames))
            {
                return true;
            }
            if (__instance.TryGetCustomName(household, out var customName))
            {
                __result = Name.CustomName(customName);
                return false;
            }
            DynamicBuffer<HouseholdCitizen> buffer = entityManager.GetBuffer<HouseholdCitizen>(household, false);
            var hasMale = false;
            for (int i = 0; i < buffer.Length; i++)
            {
                if (entityManager.TryGetComponent((Entity)buffer[i], out Citizen citizen) && (citizen.m_State & CitizenFlags.Male) != CitizenFlags.None)
                {
                    hasMale = true;
                    break;
                }
            }
            __result = Name.CustomName(GenerateSurname(hasMale, listForSurnames, household));
            return false;
        }
    }

}