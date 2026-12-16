using System.Collections.Generic;
using ChaosFPS.Networking;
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

    private int lastRoundNumber = -1;

    private void FixedUpdate()
    {
        // 클라이언트에서는 포탈 이동을 처리하지 않음
        if (NetworkClient.active && !NetworkServer.active)
            return;

        // 온라인에서는 서버가 라운드 상태를 확인
        if (NetworkServer.active)
        {
            MatchRoundController round =
                MatchRoundController.Instance;

            if (round == null ||
                round.State != MatchRoundFlowState.RoundActive)
                return;

            // 새로운 라운드마다 포탈 쿨타임 초기화
            if (lastRoundNumber != round.RoundNumber)
            {
                nextPortalUse.Clear();
                previousTouching.Clear();

                lastRoundNumber = round.RoundNumber;
            }
        }

        if (mapData == null)
            return;

        if (!allowBannedZone)
        {
            if (NetworkServer.active)
            {
                if (NetworkZoneProgression.Instance == null)
                    return;
            }
            else
            {
                if (zoneProgression == null)
                    return;
            }
        }

        Physics.SyncTransforms();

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

                // 온라인에서는 실제 팀 캐릭터만 처리
                if (NetworkServer.active)
                {
                    TeamCharacterNetworkController character =
                        player.GetComponent<TeamCharacterNetworkController>();

                    if (character == null || !character.isServer)
                        continue;
                }

                if (!currentTouching.Add(player))
                    continue;

                if (previousTouching.Contains(player))
                    continue;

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

    private bool IsDestinationBanned(MapZoneId zone)
    {
        if (allowBannedZone)
            return false;

        // 온라인 금지구역 확인
        if (NetworkServer.active)
        {
            NetworkZoneProgression progression =
                NetworkZoneProgression.Instance;

            return progression == null ||
                progression.IsZoneActive(zone);
        }

        // 오프라인 금지구역 확인
        return zoneProgression == null ||
            zoneProgression.IsZoneActive(zone);
    }

    private void Warp(
        LegMovement player,
        PortalMinimapMarker currentPortal,
        PortalMinimapMarker[] portals)
    {
        List<Transform> destinations =
            new List<Transform>();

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

            // 작은 방에만 도착 가능
            if (!MapZoneDefinition.IsSpawnZone(zone))
                continue;

            // 온라인 및 오프라인 금지구역 제외
            if (IsDestinationBanned(zone))
                continue;

            destinations.Add(arrival);
        }

        if (destinations.Count == 0)
        {
            Debug.Log("[Portal] No available destination.");
            return;
        }

        int randomIndex =
            Random.Range(0, destinations.Count);

        Transform destination =
            destinations[randomIndex];

        NetworkTransformBase networkTransform = null;

        if (NetworkServer.active)
        {
            networkTransform =
                player.GetComponent<NetworkTransformBase>();

            if (networkTransform == null)
            {
                Debug.LogWarning(
                    "[Portal] NetworkTransform is missing.",
                    player
                );
                return;
            }
        }

        // 기존 하체 방향 유지 및 이동 상태 초기화
        player.Teleport(
            destination.position,
            player.LegYaw
        );

        // Mirror를 이용해 모든 클라이언트에 순간이동 적용
        if (NetworkServer.active)
        {
            networkTransform.ServerTeleport(
                player.transform.position,
                player.transform.rotation
            );
        }

        nextPortalUse[player] =
            Time.time + portalCooldown;

        Debug.Log(
            $"[Portal] {player.name} Teleported successfully."
        );
    }
}