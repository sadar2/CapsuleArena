using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    public class GoalTrigger : MonoBehaviour
    {
        [SerializeField] private Team goalForTeam;
        [SerializeField] private string ballLayerName = "Ball";

        public Team GoalForTeam => goalForTeam;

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

        private bool TryResolveBall(Collider other, out Rigidbody ballRb)
        {
            ballRb = other.attachedRigidbody;
            if (ballRb == null)
                ballRb = other.GetComponentInParent<Rigidbody>();
            if (ballRb == null)
                return false;

            if (other.gameObject.layer == ballLayer)
                return true;

            if (ballRb.GetComponent<BallController>() != null)
                return true;

            if (ballRb.GetComponentInChildren<BallController>(true) != null)
                return true;

            return false;
        }

        private static GoalDetector ResolveGoalDetector()
        {
            if (GoalDetector.Instance != null)
                return GoalDetector.Instance;

            return Object.FindFirstObjectByType<GoalDetector>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!TryResolveBall(other, out Rigidbody ballRb))
                return;

            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;

            // En online solo el server registra el gol (evita dobles / desync).
            if (online && !nm.IsServer)
                return;

            var detector = ResolveGoalDetector();
            if (detector == null)
            {
                Debug.LogWarning("[GoalTrigger] GoalDetector no encontrado al registrar gol.", this);
                return;
            }

            if (!detector.TryRegisterGoal(goalForTeam, ballRb))
                return;

            if (online && NetworkMatchBootstrapOnline.Instance != null)
                NetworkMatchBootstrapOnline.Instance.BroadcastGoal(goalForTeam);
            else if (online)
                Debug.LogError("[GoalTrigger] NetworkMatchBootstrapOnline.Instance null — el guest no recibirá kickoff.");
        }
    }
}
