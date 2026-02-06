using UnityEngine;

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
        [SerializeField] private float respawnDelay = 0f;
        [SerializeField] private bool avoidImmediateRepeat = true;

        private Transform[] spawns;
        private int lastIndex = -1;

        private void Start()
        {
            CacheSpawnsForMode(MatchRuntime.Mode);
            Subscribe();
        }

        private void Subscribe()
        {
            if (GoalDetector.Instance == null)
            {
                Debug.LogError("[BallRespawnManager] GoalDetector.Instance es null.", this);
                return;
            }

            GoalDetector.Instance.OnGoalScored += OnGoalScored;
        }

        private void OnDisable()
        {
            if (GoalDetector.Instance != null)
                GoalDetector.Instance.OnGoalScored -= OnGoalScored;
        }

        private void CacheSpawnsForMode(MatchMode mode)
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

        private void OnGoalScored(Team _)
        {
            if (respawnDelay > 0f) Invoke(nameof(DoRespawn), respawnDelay);
            else DoRespawn();
        }

        private void DoRespawn()
        {
            if (ballRb == null || spawns == null || spawns.Length == 0) return;

            int index = Random.Range(0, spawns.Length);

            if (avoidImmediateRepeat && spawns.Length > 1 && index == lastIndex)
                index = (index + 1) % spawns.Length;

            lastIndex = index;

            ballRb.linearVelocity = Vector3.zero;
            ballRb.angularVelocity = Vector3.zero;
            ballRb.position = spawns[index].position;

            GoalDetector.Instance.ResetLock();
        }
    }
}
