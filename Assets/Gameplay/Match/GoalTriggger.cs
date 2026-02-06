using UnityEngine;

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
            // Filtrado por layer (rápido y coherente con físicas)
            if (other.gameObject.layer != ballLayer) return;

            Rigidbody ballRb = other.attachedRigidbody;
            if (ballRb == null) return;

            GoalDetector.Instance.TryRegisterGoal(goalForTeam, ballRb);
        }
    }
}
