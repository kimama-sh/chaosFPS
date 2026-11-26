using Mirror;
using UnityEngine;
using ChaosFPS.Body;

namespace ChaosFPS.Networking
{
    public sealed class TeamCharacterNetworkController : NetworkBehaviour
    {
        [Header("Server setup")]
        [SerializeField]
        private ChaosTeam configuredTeam = ChaosTeam.Unassigned;

        [SyncVar]
        private ChaosTeam synchronizedTeam = ChaosTeam.Unassigned;

        [Header("Character references")]
        [SerializeField]
        private PartRotationController partRotation;

        [SerializeField]
        private LegMovement legMovement;

        [SerializeField]
        private BodyAim bodyAim;

        [SerializeField]
        private BodyMapFireOrigin fireOrigin;

        [SerializeField]
        private CharacterHealth health;

        public ChaosTeam Team => synchronizedTeam;
        public PartRotationController PartRotation => partRotation;
        public LegMovement LegMovement => legMovement;
        public BodyAim BodyAim => bodyAim;
        public BodyMapFireOrigin FireOrigin => fireOrigin;
        public CharacterHealth Health => health;

        private void Awake()
        {
            if (partRotation == null)
                partRotation = GetComponent<PartRotationController>();

            if (legMovement == null)
                legMovement = GetComponent<LegMovement>();

            if (bodyAim == null)
                bodyAim = GetComponentInChildren<BodyAim>(true);

            if (fireOrigin == null)
                fireOrigin = GetComponent<BodyMapFireOrigin>();

            if (health == null)
                health = GetComponent<CharacterHealth>();
        }

        public override void OnStartServer()
        {
            if (configuredTeam != ChaosTeam.TeamA &&
                configuredTeam != ChaosTeam.TeamB)
            {
                Debug.LogError(
                    $"[{name}] Configured Team이 지정되지 않았습니다.",
                    this
                );
                return;
            }

            synchronizedTeam = configuredTeam;

            Debug.Log(
                $"[Server] {name} registered as {Team}",
                this
            );
        }

        public override void OnStartClient()
        {
            Debug.Log(
                $"[Client] {name} received team: {Team}",
                this
            );
        }

        public static TeamCharacterNetworkController FindServerTeam(
            ChaosTeam requestedTeam)
        {
            if (!NetworkServer.active)
                return null;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                TeamCharacterNetworkController character =
                    identity.GetComponent<TeamCharacterNetworkController>();

                if (character != null && character.Team == requestedTeam)
                    return character;
            }

            return null;
        }
    }
}
