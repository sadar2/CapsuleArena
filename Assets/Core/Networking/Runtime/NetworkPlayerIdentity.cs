using Gameplay.Match;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    public sealed class NetworkPlayerIdentity : NetworkBehaviour
    {
        public NetworkVariable<int> TeamValue = new NetworkVariable<int>();
        public NetworkVariable<int> SlotValue = new NetworkVariable<int>();

        public override void OnNetworkSpawn()
        {
            Apply();
            TeamValue.OnValueChanged += (_, __) => Apply();
            SlotValue.OnValueChanged += (_, __) => Apply();
        }

        private void OnDestroy()
        {
            TeamValue.OnValueChanged -= (_, __) => Apply();
            SlotValue.OnValueChanged -= (_, __) => Apply();
        }

        private void Apply()
        {
            var playerTeam = GetComponentInChildren<PlayerTeam>(true);
            if (playerTeam == null) return;

            var team = (Team)TeamValue.Value;   // asumiendo enum Team.TeamA=0 Team.TeamB=1
            var slot = SlotValue.Value;

            playerTeam.Initialize(team, slot);
        }
    }
}