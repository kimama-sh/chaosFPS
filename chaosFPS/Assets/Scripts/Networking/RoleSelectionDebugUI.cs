using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class RoleSelectionDebugUI : NetworkBehaviour
    {
        private NetworkPlayerRoleState roleState;

        private void Awake()
        {
            roleState = GetComponent<NetworkPlayerRoleState>();
        }

        private void OnGUI()
        {
            // 각 클라이언트의 자기 플레이어에서만 표시
            if (!isLocalPlayer || !NetworkClient.active)
                return;

            if (roleState == null)
                roleState = GetComponent<NetworkPlayerRoleState>();

            if (roleState == null)
                return;

            GUILayout.BeginArea(
                new Rect(16, 90, 250, 220),
                GUI.skin.box
            );

            GUILayout.Label("역할 선택 테스트");
            GUILayout.Label($"팀: {roleState.Team}");
            GUILayout.Label($"현재 역할: {roleState.Role}");

            if (roleState.Team == ChaosTeam.Unassigned)
            {
                GUILayout.Label("팀 배정을 기다리는 중...");
            }
            else
            {
                DrawRoleButton(PlayerRole.Head, "Head");
                DrawRoleButton(PlayerRole.Body, "Body");
                DrawRoleButton(PlayerRole.Legs, "Legs");

                if (GUILayout.Button("역할 선택 취소"))
                    roleState.RequestRole(PlayerRole.Unassigned);
            }

            GUILayout.EndArea();
        }

        private void DrawRoleButton(PlayerRole requestedRole, string label)
        {
            bool taken = IsTakenByTeammate(requestedRole);
            bool canSelect = !taken || roleState.Role == requestedRole;

            bool previousEnabled = GUI.enabled;
            GUI.enabled = canSelect;

            string buttonLabel = taken && roleState.Role != requestedRole
                ? $"{label} (선택됨)"
                : label;

            if (GUILayout.Button(buttonLabel))
                roleState.RequestRole(requestedRole);

            GUI.enabled = previousEnabled;
        }

        private bool IsTakenByTeammate(PlayerRole requestedRole)
        {
            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                NetworkPlayerRoleState other =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (other == null || other == roleState)
                    continue;

                if (other.Team == roleState.Team &&
                    other.Role == requestedRole)
                    return true;
            }

            return false;
        }
    }
}
