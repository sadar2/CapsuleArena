using UnityEngine;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.UI.Networking;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Punto de entrada desacoplado para botones y eventos de interfaz (ej. EventTrigger)
    /// asociados a las opciones online (1vs1 y 2vs2). Permite redirigir la pulsaciÃ³n hacia
    /// MatchCreationController para ocultar contenidos y abrir la sala de espera (OnlineRoomPanelController).
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta a los botones u objetos contenedores de modos online dentro de PanelCreationOnline
    /// en la escena de menÃºs ("Menu").
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - matchCreation: Referencia al controlador de creaciÃ³n padre (MatchCreationController).
    /// - onlineRoomPanel: Referencia de respaldo si no existiera controlador padre.
    /// </summary>
    public sealed class OnlineCreationEntryController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Controlador de creaciÃ³n de partida del menÃº.")]
        [SerializeField] private MatchCreationController matchCreation;
        [Tooltip("Controlador del panel de sala online.")]
        [SerializeField] private OnlineRoomPanelController onlineRoomPanel;

        /// <summary>
        /// Resuelve referencias al controlador padre y a la sala online si no se asignaron en Inspector.
        /// </summary>
        private void Awake()
        {
            if (matchCreation == null)
                matchCreation = GetComponentInParent<MatchCreationController>(true);

            if (matchCreation == null)
                matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);

            if (onlineRoomPanel == null)
                onlineRoomPanel = FindFirstObjectByType<OnlineRoomPanelController>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// Invocado al pulsar la opciÃ³n 1 vs 1 Online.
        /// Abre la cola en modo OneVsOne.
        /// </summary>
        public void OpenOnline1v1()
        {
            if (matchCreation != null)
            {
                matchCreation.OpenOnlineFromEntry(OnlineQueueMode.OneVsOne);
                return;
            }

            OpenOnlineFallback(OnlineQueueMode.OneVsOne);
        }

        /// <summary>
        /// Invocado al pulsar la opciÃ³n 2 vs 2 Online.
        /// Abre la cola en modo TwoVsTwo.
        /// </summary>
        public void OpenOnline2v2()
        {
            if (matchCreation != null)
            {
                matchCreation.OpenOnlineFromEntry(OnlineQueueMode.TwoVsTwo);
                return;
            }

            OpenOnlineFallback(OnlineQueueMode.TwoVsTwo);
        }

        /// <summary>
        /// Apertura de contingencia si no se encuentra MatchCreationController en la jerarquÃ­a.
        /// </summary>
        private void OpenOnlineFallback(OnlineQueueMode mode)
        {
            if (onlineRoomPanel == null)
            {
                Debug.LogError("[OnlineCreationEntryController] onlineRoomPanel is NULL.");
                return;
            }

            onlineRoomPanel.Open(mode);
        }
    }
}