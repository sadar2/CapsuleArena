using Gameplay.Match;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÓSITO:
    /// Extensión parcial de <see cref="NetworkMatchBootstrapOnline"/> especializada en la orquestación
    /// y sincronización autoritativa (Server-to-Client RPCs) de peligros ambientales en la arena.
    /// Sincroniza en tiempo real:
    /// 1. Peligros únicos de escenario (<see cref="UniqueScenarioHazard"/>) y fases de advertencia sísmica.
    /// 2. Peligros activables (<see cref="ActivatableHazard"/>).
    /// 3. Peligros físicos del balón (<see cref="BallHazard"/>, e.g. Iron Ball, Fire Ball).
    /// 4. Dirección del viento dinámico y pista musical de arena (<see cref="SyncMatchMusicClientRpc"/>).
    ///
    /// TOPOLOGÍA:
    /// Exclusivamente el Servidor/Host calcula y actualiza los peligros mediante <see cref="ArenaHazardDirector"/>.
    /// Los clientes reciben snapshots inmutables aplicados sobre <see cref="ArenaHazardRuntime"/>.
    /// </summary>
    public sealed partial class NetworkMatchBootstrapOnline
    {
        /// <summary>
        /// Difunde el estado autoritativo completo de peligros hacia todos los clientes conectados.
        /// </summary>
        public void BroadcastHazardState(
            byte unique,
            bool uniqueWarning,
            int activatable,
            int activatableWarning,
            byte ball,
            bool ballWarning,
            float windSign,
            bool windGust = true)
        {
            if (!IsServer)
                return;

            ApplyHazardStateClientRpc(
                unique, uniqueWarning,
                activatable, activatableWarning,
                ball, ballWarning,
                windSign,
                windGust);
        }

        /// <summary>
        /// Instancia e inicializa los componentes del sistema de peligros en tiempo de ejecución.
        /// Añade <see cref="ArenaHazardPresentation"/>, <see cref="MatchAtmosphere"/> y, en el Host, <see cref="ArenaHazardDirector"/>.
        /// </summary>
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

        /// <summary>
        /// Libera suscripciones a callbacks de conexión y limpia el estado de peligros al finalizar la partida o desmontar el bootstrap.
        /// </summary>
        public void TeardownHazardSystems()
        {
            if (NetworkManager != null)
                NetworkManager.OnClientConnectedCallback -= OnHazardClientConnected;
            ArenaHazardRuntime.Clear();
        }

        /// <summary>
        /// Sincroniza inmediatamente el estado de peligros y música hacia un cliente que acaba de unirse.
        /// </summary>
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
                ArenaHazardRuntime.WindSign,
                ArenaHazardRuntime.IsWindGustActive);

            int musicIndex = CapsuleArena.Core.Audio.MusicService.EnsureInstance().MatchClipIndex;
            if (musicIndex < 0)
                musicIndex = 0;
            SyncMatchMusicClientRpc((byte)musicIndex, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            });
        }

        /// <summary>
        /// RPC ejecutado en clientes remotos para actualizar el estado estático <see cref="ArenaHazardRuntime"/>.
        /// </summary>
        [ClientRpc]
        private void ApplyHazardStateClientRpc(
            byte unique,
            bool uniqueWarning,
            int activatable,
            int activatableWarning,
            byte ball,
            bool ballWarning,
            float windSign,
            bool windGust)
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
                windSign,
                windGust);
        }
    }
}