using UnityEngine;
using Unity.Netcode;

namespace Gameplay.Match
{
    public class BallRespawnManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody ballRb;

        [Header("Spawn Roots")]
        [SerializeField] private Transform spawns1v1Root;
        [SerializeField] private Transform spawns2v2Root;

        [Header("Settings")]
        [SerializeField] private bool avoidImmediateRepeat = true;
        [SerializeField] private float maxHeight = 10f;
        [SerializeField] private float minHeight = -4f;
        [SerializeField] private float outOfBoundsCooldown = 0.6f;

        private Transform[] spawns;
        private int lastIndex = -1;
        private float _nextBoundsCheck;

        private bool _initialSpawnDone;

        private void Start()
        {
            CacheSpawnsForMode(MatchRuntime.Mode);
            TryInitialSpawnLocal();
        }

        /// <summary>
        /// Coloca la pelota en un spawn del tema al empezar partida local (la escena suele dejarla en otra posición).
        /// </summary>
        public void TryInitialSpawnLocal()
        {
            if (_initialSpawnDone)
                return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                return;

            if (ballRb == null || spawns == null || spawns.Length == 0)
                return;

            RespawnNow();
            _initialSpawnDone = true;
            Debug.Log($"[BallRespawnManager] Pelota colocada en spawn inicial: {ballRb.position}", this);
        }

        public void CacheSpawnsForMode(MatchMode mode)
        {
            Transform root = (mode == MatchMode.TwoVsTwo) ? spawns2v2Root : spawns1v1Root;

            if (root == null)
            {
                Debug.LogError($"[BallRespawnManager] Root de spawns no asignado para modo {mode}.", this);
                return;
            }

            int count = root.childCount;
            spawns = new Transform[count];

            for (int i = 0; i < count; i++)
                spawns[i] = root.GetChild(i);

            Debug.Log($"[BallRespawnManager] Spawns cacheados ({mode}): {count}", this);
        }

        private void Update()
        {
            if (ballRb == null)
                return;
            if (Time.time < _nextBoundsCheck)
                return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening && !nm.IsServer)
                return;

            var ball = ballRb.GetComponent<BallController>();
            if (ball != null && ball.IsCarried)
                return;

            float y = ballRb.position.y;
            if (y <= maxHeight && y >= minHeight)
                return;

            _nextBoundsCheck = Time.time + outOfBoundsCooldown;
            RespawnNow();
        }

        public void BindBall(Rigidbody rb)
        {
            if (rb != null)
                ballRb = rb;
        }

        public Rigidbody BoundBall => ballRb;

        public void RespawnNow()
        {
            var nm = NetworkManager.Singleton;
            // En online solo el server mueve la pelota real; clientes la reciben por sync.
            if (nm != null && nm.IsListening && !nm.IsServer)
                return;

            DoRespawn();
        }

        private void DoRespawn()
        {
            if (ballRb == null || spawns == null || spawns.Length == 0) return;

            int index = Random.Range(0, spawns.Length);

            if (avoidImmediateRepeat && spawns.Length > 1 && index == lastIndex)
                index = (index + 1) % spawns.Length;

            lastIndex = index;

            var ball = ballRb.GetComponent<BallController>();
            if (ball != null)
                ball.ResetMatchState();

            if (!ballRb.isKinematic)
            {
                ballRb.linearVelocity = Vector3.zero;
                ballRb.angularVelocity = Vector3.zero;
            }

            ballRb.position = spawns[index].position;
            ballRb.rotation = spawns[index].rotation;

            if (CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance != null)
                CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline.Instance.ForcePublishBallState();
        }
    }
}
