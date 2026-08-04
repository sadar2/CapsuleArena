using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    public class GoalTrigger : MonoBehaviour
    {
        [SerializeField] private Team goalForTeam;
        [SerializeField] private string ballLayerName = "Ball";

        private int ballLayer;

        private void Awake()
        {
            ballLayer = LayerMask.NameToLayer(ballLayerName);

            if (ballLayer == -1)
            {
                Debug.LogError(
                    $"[GoalTrigger] La layer '{ballLayerName}' no existe. Revisa Project Settings > Tags and Layers.",
                    this
                );
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer != ballLayer) return;

            Rigidbody ballRb = other.attachedRigidbody;
            if (ballRb == null) return;

            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;

            // En online solo el server registra el gol (evita dobles / desync).
            if (online && !nm.IsServer)
                return;

            if (GoalDetector.Instance == null) return;

            if (!GoalDetector.Instance.TryRegisterGoal(goalForTeam, ballRb))
                return;

            if (online && NetworkMatchBootstrapOnline.Instance != null)
                NetworkMatchBootstrapOnline.Instance.BroadcastGoal(goalForTeam);
        }
    }
}
