using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Componente auxiliar de desarrollo y pruebas rÃ¡pidas en el Editor de Unity.
    /// Permite forzar en el evento <see cref="Awake"/> el modo de juego en <see cref="MatchRuntime.Mode"/>
    /// a 1vs1 o 2vs2 sin necesidad de iniciar la partida desde los menÃºs de navegaciÃ³n.
    /// Es suprimido y desactivado automÃ¡ticamente por los bootstraps en ejecuciones de producciÃ³n.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En cualquier GameObject de prueba rÃ¡pida en escenas de desarrollo (ej. "DevSetup" o "ArenaTheme_*").
    /// </summary>
    public class MatchModeSelector : MonoBehaviour
    {
        [Header("Debug / Development")]
        [Tooltip("Activo = Modo 2vs2 | Inactivo = Modo 1vs1")]
        [SerializeField] private bool isTwoVsTwo = false;

        /// <summary>
        /// Asigna la modalidad en MatchRuntime al despertar el componente.
        /// </summary>
        private void Awake()
        {
            MatchRuntime.Mode = isTwoVsTwo
                ? MatchMode.TwoVsTwo
                : MatchMode.OneVsOne;

            Debug.Log($"[MatchModeSelector] Modo seleccionado: {MatchRuntime.Mode}");
        }
    }
}