using BelzontAdr.Psl;
using Game;
using Game.Common;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace BelzontAdr
{
    /// <summary>
    /// Subject-scoped PSL refresh for <see cref="AdrUpdateGroups.RoadMarkerParams"/> when highway markers are created/updated.
    /// </summary>
    public partial class AdrHighwayMarkerPslObserver : GameSystemBase
    {
        private EntityQuery m_modifiedMarkers;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_modifiedMarkers = GetEntityQuery(new EntityQueryDesc
            {
                All =
                [
                    ComponentType.ReadOnly<ADRHighwayMarkerData>(),
                ],
                Any =
                [
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<Updated>(),
                ],
                None =
                [
                    ComponentType.ReadOnly<Temp>(),
                    ComponentType.ReadOnly<Deleted>(),
                ],
            });
            RequireForUpdate(m_modifiedMarkers);
        }

        protected override void OnUpdate()
        {
            if (m_modifiedMarkers.IsEmptyIgnoreFilter) return;

            using var entities = m_modifiedMarkers.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                Entity marker = entities[i];
                AdrPslRegistration.RefreshMarkerParams(marker);
                if (EntityManager.HasComponent<ADRTrafficSignMarkerData>(marker))
                {
                    AdrPslRegistration.RefreshTrafficSignMarkerMetadata(marker);
                }
            }
        }
    }
}
