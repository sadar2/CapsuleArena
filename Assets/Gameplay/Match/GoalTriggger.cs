using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Volumen disparador (Trigger Collider) colocado en el interior de cada porterÃ­a.
    /// Detecta la entrada del balÃ³n fÃ­sico, valida que pertenezca a la capa correcta (<see cref="ballLayerName"/>)
    /// o contenga <see cref="BallController"/>, y tramita el gol a travÃ©s de <see cref="GoalDetector"/>.
    /// En partidas online, solo el Host autoritativo procesa el gol y lo difunde a los clientes
    /// vÃ­a <see cref="NetworkMatchBootstrapOnline.BroadcastGoal"/>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto a los GameObjects con Collider Trigger que delimitan las redes de cada porterÃ­a
    /// en los prefabs de las arenas temÃ¡ticas.
    /// </summary>
    public class GoalTrigger : MonoBehaviour
    {
        [Tooltip("Equipo que recibe el punto cuando el balÃ³n entra en esta porterÃ­a.")]
        [SerializeField] private Team goalForTeam;

        [Tooltip("Nombre de la capa fÃ­sica asignada al balÃ³n.")]
        [SerializeField] private string ballLayerName = "Ball";

        /// <summary>Equipo beneficiado por la anotaciÃ³n en este arco.</summary>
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

        /// <summary>
        /// Comprueba si el collider que ingresÃ³ corresponde a la pelota del partido.
        /// </summary>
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

        /// <summary>
        /// Al entrar un objeto en la porterÃ­a, evalÃºa autoritativamente si es gol.
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            if (!TryResolveBall(other, out Rigidbody ballRb))
                return;

            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;

            // En partidas online solo el servidor/host registra el gol para evitar discrepancias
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

            Vector3 scorePos = ballRb != null ? ballRb.position : transform.position;
            GoalLightningEffect.Trigger(scorePos);

            if (online && NetworkMatchBootstrapOnline.Instance != null)
                NetworkMatchBootstrapOnline.Instance.BroadcastGoal(goalForTeam);
            else if (online)
                Debug.LogError("[GoalTrigger] NetworkMatchBootstrapOnline.Instance null -> el guest no recibirÃ¡ kickoff.");
        }
    }
}