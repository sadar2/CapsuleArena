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

        private void Awake()
        {
            Apply(MatchRuntime.Mode);
        }
    }
}
