using Gameplay.Match;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    public sealed class NetworkPlayerIdentity : NetworkBehaviour
    {
        public NetworkVariable<int> TeamValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> SlotValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<FixedString64Bytes> ModelIdValue = new NetworkVariable<FixedString64Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public string ModelId => ModelIdValue.Value.ToString();

        public override void OnNetworkSpawn()
        {
            Apply();
            TeamValue.OnValueChanged += OnTeamOrSlotChanged;
            SlotValue.OnValueChanged += OnTeamOrSlotChanged;
        }

        public override void OnNetworkDespawn()
        {
            TeamValue.OnValueChanged -= OnTeamOrSlotChanged;
            SlotValue.OnValueChanged -= OnTeamOrSlotChanged;
        }

        private void OnTeamOrSlotChanged(int previous, int current) => Apply();

        private void Apply()
        {
            var playerTeam = GetComponentInChildren<PlayerTeam>(true);
            if (playerTeam == null) return;

            playerTeam.Initialize((Team)TeamValue.Value, SlotValue.Value);
        }
    }
}
