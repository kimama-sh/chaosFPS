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
            // �� Ŭ���̾�Ʈ�� �ڱ� �÷��̾���� ǥ��
            if (!Application.isEditor ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MatchSceneNames.Lobby ||
                NetworkLobbyPanel.IsActive || !isLocalPlayer || !NetworkClient.active)
                return;

            if (roleState == null)
                roleState = GetComponent<NetworkPlayerRoleState>();

            if (roleState == null || roleState.IsMatchStarted)
                return;

            GUILayout.BeginArea(
                new Rect(16, 90, 250, 220),
                GUI.skin.box
            );

            GUILayout.Label("���� ���� �׽�Ʈ");
            GUILayout.Label($"��: {roleState.Team}");
            GUILayout.Label($"���� ����: {roleState.Role}");

            if (roleState.Team == ChaosTeam.Unassigned)
            {
                GUILayout.Label("�� ������ ��ٸ��� ��...");
            }
            else
            {
                DrawRoleButton(PlayerRole.Head, "Head");
                DrawRoleButton(PlayerRole.Body, "Body");
                DrawRoleButton(PlayerRole.Legs, "Legs");

                if (GUILayout.Button("���� ���� ���"))
                    roleState.RequestRole(PlayerRole.Unassigned);
            }

            GUILayout.EndArea();
        }

        private void DrawRoleButton(PlayerRole requestedRole, string label)
        {
            bool taken = roleState.IsRoleTakenByTeammate(requestedRole);
            bool canSelect = !taken || roleState.Role == requestedRole;

            bool previousEnabled = GUI.enabled;
            GUI.enabled = canSelect;

            string buttonLabel = taken && roleState.Role != requestedRole
                ? $"{label} (���õ�)"
                : label;

            if (GUILayout.Button(buttonLabel))
                roleState.RequestRole(requestedRole);

            GUI.enabled = previousEnabled;
        }
    }
}
