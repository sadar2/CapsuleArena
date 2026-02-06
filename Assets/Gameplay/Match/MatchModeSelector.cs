using UnityEngine;



namespace Gameplay.Match
{
    public class MatchModeSelector : MonoBehaviour
    {
        [Header("Debug / Development")]
        [Tooltip("Activo = 2vs2 | Inactivo = 1vs1")]
        [SerializeField] private bool isTwoVsTwo = false;

        private void Awake()
        {
            MatchRuntime.Mode = isTwoVsTwo
                ? MatchMode.TwoVsTwo
                : MatchMode.OneVsOne;

            Debug.Log($"[MatchModeSelector] Modo seleccionado: {MatchRuntime.Mode}");
        }
    }
}
