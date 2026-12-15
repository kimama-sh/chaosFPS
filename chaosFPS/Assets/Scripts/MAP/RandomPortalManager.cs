using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class RandomPortalManager : MonoBehaviour
{
    [Header("Map References")]
    [SerializeField] private MapZoneMapData mapData;
    [SerializeField] private MapZoneProgressionTest zoneProgression;

    [Header("Portal Settings")]
    [SerializeField] private bool allowBannedZone = true;
    [SerializeField, Min(0f)] private float portalCooldown = 15f;
    private Dictionary<LegMovement, float> nextPortalUse =
        new Dictionary<LegMovement, float>();

    private HashSet<LegMovement> previousTouching =
        new HashSet<LegMovement>();

    private void FixedUpdate()
    {
        // 현재는 오프라인에서 먼저 테스트
        if (NetworkServer.active || NetworkClient.active)
            return;

        if (mapData == null)
            return;

        if (!allowBannedZone && zoneProgression == null)
            return;

        Physics.SyncTransforms();

        // 현재 생성되어 있는 포탈 검색
        PortalMinimapMarker[] portals =
            mapData.GetComponentsInChildren<PortalMinimapMarker>();

        HashSet<LegMovement> currentTouching =
            new HashSet<LegMovement>();

        foreach (PortalMinimapMarker portal in portals)
        {
            if (portal.gameObject.name != "Room_portal")
                continue;

            BoxCollider trigger =
                portal.GetComponent<BoxCollider>();

            if (trigger == null || !trigger.enabled)
                continue;

            Vector3 center =
                trigger.transform.TransformPoint(trigger.center);

            Vector3 scale = trigger.transform.lossyScale;

            Vector3 halfSize = Vector3.Scale(
                trigger.size * 0.5f,
                new Vector3(
                    Mathf.Abs(scale.x),
                    Mathf.Abs(scale.y),
                    Mathf.Abs(scale.z)
                )
            );

            Collider[] hits = Physics.OverlapBox(
                center,
                halfSize,
                trigger.transform.rotation,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            foreach (Collider hit in hits)
            {
                if (!(hit is CharacterController))
                    continue;

                LegMovement player =
                    hit.GetComponent<LegMovement>();

                if (player == null || !player.isActiveAndEnabled)
                    continue;

                if (!currentTouching.Add(player))
                    continue;

                if (previousTouching.Contains(player))
                    continue;

                // 포탈 재사용 대기시간 확인
                if (nextPortalUse.TryGetValue(player, out float nextTime)
                    && Time.time < nextTime)
                {
                    continue;
                }

                Warp(player, portal, portals);
            }
        }

        previousTouching = currentTouching;
    }

    private void Warp(
        LegMovement player,
        PortalMinimapMarker currentPortal,
        PortalMinimapMarker[] portals)
    {
        List<Transform> destinations = new List<Transform>();

        foreach (PortalMinimapMarker portal in portals)
        {
            if (portal == currentPortal)
                continue;

            if (portal.gameObject.name != "Room_portal")
                continue;

            Transform arrival =
                portal.transform.Find("ArrivalPoint");

            if (arrival == null)
                continue;

            if (!mapData.TryGetZoneAtWorldPosition(
                arrival.position, out MapZoneId zone))
                continue;

            // 작은 방만 도착 가능
            if (!MapZoneDefinition.IsSpawnZone(zone))
                continue;

            // 금지구역 제외 옵션
            if (!allowBannedZone &&
                zoneProgression.IsZoneActive(zone))
            {
                continue;
            }

            destinations.Add(arrival);
        }

        // 갈 수 있는 포탈이 없다면 이동하지 않음
        if (destinations.Count == 0)
        {
            Debug.Log("[Portal] No available destination.");
            return;
        }

        int randomIndex =
            Random.Range(0, destinations.Count);

        Transform destination =
            destinations[randomIndex];

        // 현재 하체 방향을 유지하며 순간이동
        player.Teleport(
            destination.position,
            player.LegYaw
        );
        nextPortalUse[player] = Time.time + portalCooldown;

        Debug.Log("[Portal] Teleported successfully.");
    }
}