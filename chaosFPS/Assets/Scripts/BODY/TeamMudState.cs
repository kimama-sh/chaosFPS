using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [DisallowMultipleComponent]
    public sealed class TeamMudState : NetworkBehaviour
    {
        public const int Capacity = 2;
        [SerializeField] private MudBallProjectile mudBallPrefab;
        [SerializeField] private ThrownMudZone mudZonePrefab;
        [SerializeField, Min(0.1f)] private float blindSeconds = 3f;
        [SerializeField, Min(0.1f)] private float jamSeconds = 3f;
        [SyncVar] private int remaining = Capacity;
        [SyncVar] private double blindUntil;
        [SyncVar] private double jamUntil;
        private double nextThrowTime;
        public int Remaining => remaining;
        public bool IsJammed => NetworkTime.time < jamUntil;
        public MudBallProjectile BallPrefab => mudBallPrefab;
        public ThrownMudZone ZonePrefab => mudZonePrefab;
        public bool CanThrow => remaining > 0 && NetworkTime.time >= nextThrowTime;
        private GUIStyle visorStyle;

        public override void OnStartServer() => ServerResetMud();
        public override void OnStartClient()
        {
            Register(mudBallPrefab);
            Register(mudZonePrefab);
        }
        private static void Register(NetworkBehaviour prefab)
        {
            if (prefab == null) return;
            var identity = prefab.GetComponent<NetworkIdentity>();
            if (identity != null && identity.assetId != 0 && !NetworkClient.prefabs.ContainsKey(identity.assetId))
                NetworkClient.RegisterPrefab(prefab.gameObject);
        }
        [Server]
        public bool ServerConsume()
        {
            if (!CanThrow) return false;
            remaining--;
            nextThrowTime = NetworkTime.time + 0.35;
            return true;
        }
        [Server]
        public void ServerBlind() => blindUntil = System.Math.Max(blindUntil, NetworkTime.time + blindSeconds);
        [Server]
        public void ServerJam() => jamUntil = System.Math.Max(jamUntil, NetworkTime.time + jamSeconds);
        [Server]
        public void ServerResetMud()
        {
            remaining = Capacity;
            blindUntil = jamUntil = nextThrowTime = 0;
        }
        private void OnGUI()
        {
            if (NetworkTime.time >= blindUntil || !MatchRoundController.LocalRoundActive) return;
            var identity = NetworkClient.localPlayer;
            if (identity == null || !identity.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
                !TryGetComponent<TeamCharacterNetworkController>(out var character) ||
                player.Team != character.Team || player.Role != PlayerRole.Head ||
                !player.IsMatchStarted || character.Health == null || character.Health.IsDead) return;
            var view = FindObjectOfType<RoleCameraController>();
            if (view == null || view.CurrentView != RoleCameraController.ViewRole.Head ||
                view.headCamera == null || !view.headCamera.isActiveAndEnabled) return;
            Rect pixel = view.headCamera.pixelRect;
            Rect area = new Rect(pixel.x, Screen.height - pixel.yMax, pixel.width, pixel.height);
            int oldDepth = GUI.depth;
            Color old = GUI.color;
            GUI.depth = -10000;
            GUI.color = new Color(0.20f, 0.10f, 0.035f, 0.96f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (visorStyle == null)
                visorStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
            GUI.Label(area, $"MUD ON VISOR  {blindUntil - NetworkTime.time:F1}s", visorStyle);
            GUI.color = old;
            GUI.depth = oldDepth;
        }
    }
}
