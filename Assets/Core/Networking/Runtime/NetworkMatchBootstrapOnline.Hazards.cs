using Gameplay.Match;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    public sealed partial class NetworkMatchBootstrapOnline
    {
        public void BroadcastHazardState(
            byte unique,
            bool uniqueWarning,
            int activatable,
            int activatableWarning,
            byte ball,
            bool ballWarning,
            float windSign)
        {
            if (!IsServer)
                return;

            ApplyHazardStateClientRpc(
                unique, uniqueWarning,
                activatable, activatableWarning,
                ball, ballWarning,
                windSign);
        }

        public void EnsureHazardSystems()
        {
            if (GetComponent<ArenaHazardPresentation>() == null)
                gameObject.AddComponent<ArenaHazardPresentation>();

            if (GetComponent<MatchAtmosphere>() == null)
                gameObject.AddComponent<MatchAtmosphere>();

            if (IsServer && GetComponent<ArenaHazardDirector>() == null)
                gameObject.AddComponent<ArenaHazardDirector>();

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnHazardClientConnected;
                NetworkManager.OnClientConnectedCallback += OnHazardClientConnected;
            }
        }

        public void TeardownHazardSystems()
        {
            if (NetworkManager != null)
                NetworkManager.OnClientConnectedCallback -= OnHazardClientConnected;
        }

        private void OnHazardClientConnected(ulong clientId)
        {
            if (!IsServer)
                return;

            ApplyHazardStateClientRpc(
                (byte)ArenaHazardRuntime.Unique,
                ArenaHazardRuntime.UniqueWarning,
                (int)ArenaHazardRuntime.Activatable,
                (int)ArenaHazardRuntime.ActivatableWarning,
                (byte)ArenaHazardRuntime.Ball,
                ArenaHazardRuntime.BallWarning,
                ArenaHazardRuntime.WindSign);

            int musicIndex = CapsuleArena.Core.Audio.MusicService.EnsureInstance().MatchClipIndex;
            if (musicIndex < 0)
                musicIndex = 0;
            SyncMatchMusicClientRpc((byte)musicIndex, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            });
        }

        [ClientRpc]
        private void ApplyHazardStateClientRpc(
            byte unique,
            bool uniqueWarning,
            int activatable,
            int activatableWarning,
            byte ball,
            bool ballWarning,
            float windSign)
        {
            if (IsServer)
                return;

            ArenaHazardRuntime.ApplySnapshot(
                (UniqueScenarioHazard)unique,
                uniqueWarning,
                (ActivatableHazard)activatable,
                (ActivatableHazard)activatableWarning,
                (BallHazard)ball,
                ballWarning,
                windSign);
        }
    }
}
