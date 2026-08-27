using UnityEngine;

namespace Gameplay.Match
{
    public class ArenaConfigurator : MonoBehaviour
    {
        [Header("Scenario (Walls)")]
        [SerializeField] private GameObject scenario1v1;
        [SerializeField] private GameObject scenario2v2;

        [Header("Goals")]
        [SerializeField] private GameObject goals1v1;
        [SerializeField] private GameObject goals2v2;

        [Header("Play Area")]
        [SerializeField] private GameObject outerRing; // opcional

        public void Apply(MatchMode mode)
        {
            bool is2v2 = mode == MatchMode.TwoVsTwo;

            if (scenario1v1) scenario1v1.SetActive(!is2v2);
            if (scenario2v2) scenario2v2.SetActive(is2v2);

            if (goals1v1) goals1v1.SetActive(!is2v2);
            if (goals2v2) goals2v2.SetActive(is2v2);

            if (outerRing) outerRing.SetActive(is2v2);
        }

        /// <summary>
        /// Rectángulo XZ interior del campo activo (1v1 / 2v2). Quien salte las paredes queda fuera.
        /// Solo usa los colliders de las paredes directas, no props hijos.
        /// </summary>
        public bool TryGetPlayRect(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            minX = maxX = minZ = maxZ = 0f;
            GameObject scenario = MatchRuntime.Mode == MatchMode.TwoVsTwo ? scenario2v2 : scenario1v1;
            if (scenario == null || !scenario.activeInHierarchy)
                scenario = scenario1v1 != null && scenario1v1.activeInHierarchy ? scenario1v1 : scenario2v2;
            if (scenario == null)
                return false;

            Transform root = scenario.transform;
            bool any = false;
            Bounds b = default;
            for (int i = 0; i < root.childCount; i++)
            {
                var col = root.GetChild(i).GetComponent<Collider>();
                if (col == null || !col.enabled)
                    continue;
                if (!any)
                {
                    b = col.bounds;
                    any = true;
                }
                else
                    b.Encapsulate(col.bounds);
            }

            if (!any)
            {
                var cols = scenario.GetComponentsInChildren<Collider>(false);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] == null || !cols[i].enabled)
                        continue;
                    if (!any)
                    {
                        b = cols[i].bounds;
                        any = true;
                    }
                    else
                        b.Encapsulate(cols[i].bounds);
                }
            }

            if (!any)
                return false;

            const float pad = 0.85f;
            minX = b.min.x + pad;
            maxX = b.max.x - pad;
            minZ = b.min.z + pad;
            maxZ = b.max.z - pad;
            return maxX > minX && maxZ > minZ;
        }

        private void Awake()
        {
            Apply(MatchRuntime.Mode);
        }
    }
}
