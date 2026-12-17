using Gameplay.Match;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÓSITO:
    /// Sincronización autoritativa (Server-Authoritative) de la identidad competitiva y visual de un jugador en red.
    /// Mantiene réplicas sincronizadas mediante <see cref="NetworkVariable{T}"/> del equipo asignado (<see cref="TeamValue"/>),
    /// el índice de slot competitivo (<see cref="SlotValue"/>) y el identificador cosmético de la cápsula (<see cref="ModelIdValue"/>).
    /// Aplica automáticamente estos valores sobre el componente local <see cref="PlayerTeam"/> cuando el servidor los actualiza.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject raíz de los prefabs de jugador sincronizados por red (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
    /// Coexiste junto a <see cref="NetworkObject"/> y <see cref="NetworkPlayerInputGate"/>.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="NetworkObject"/>: Requerido para la replicación de estados de red.
    /// - <see cref="PlayerTeam"/>: Localizado en los hijos del objeto para inicializar el color/equipo.
    /// </summary>
    public sealed class NetworkPlayerIdentity : NetworkBehaviour
    {
        /// <summary>Identificador del equipo asignado (0 = Red, 1 = Blue). Solo modificable por el servidor.</summary>
        public NetworkVariable<int> TeamValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>Índice del slot de posición competitiva del jugador. Solo modificable por el servidor.</summary>
        public NetworkVariable<int> SlotValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>Identificador del modelo cosmético activo (e.g. "capsule_default"). Solo modificable por el servidor.</summary>
        public NetworkVariable<FixedString64Bytes> ModelIdValue = new NetworkVariable<FixedString64Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>Cadena de texto legible con el identificador del modelo cosmético.</summary>
        public string ModelId => ModelIdValue.Value.ToString();

        /// <summary>
        /// Aplica la identidad inicial al spawnearse en red y suscribe escuchas a cambios de equipo o slot.
        /// </summary>
        public override void OnNetworkSpawn()
        {
            Apply();
            TeamValue.OnValueChanged += OnTeamOrSlotChanged;
            SlotValue.OnValueChanged += OnTeamOrSlotChanged;
        }

        /// <summary>
        /// Desvincula los callbacks de cambio de variable al despawnearse de la sesión.
        /// </summary>
        public override void OnNetworkDespawn()
        {
            TeamValue.OnValueChanged -= OnTeamOrSlotChanged;
            SlotValue.OnValueChanged -= OnTeamOrSlotChanged;
        }

        private void OnTeamOrSlotChanged(int previous, int current) => Apply();

        /// <summary>
        /// Resuelve el componente <see cref="PlayerTeam"/> en la jerarquía hija y lo inicializa con los valores de red.
        /// </summary>
        private void Apply()
        {
            var playerTeam = GetComponentInChildren<PlayerTeam>(true);
            if (playerTeam == null) return;

            playerTeam.Initialize((Team)TeamValue.Value, SlotValue.Value);
        }
    }
}