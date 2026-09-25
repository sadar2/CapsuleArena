using Unity.Cinemachine;
using UnityEngine;
using Gameplay.Match;

namespace Gameplay.Player
{
    /// <summary>
    /// Configura dinámicamente los canales de Cinemachine 3 en partidas locales
    /// para evitar que las cámaras del Jugador 1 y Jugador 2 se solapen o roben el foco.
    /// Asigna Channel01 al Slot 0 (P1) y Channel02 al Slot 1 (P2).
    /// </summary>
    public class CinemachineSplitScreenSetup : MonoBehaviour
    {
        private void Start()
        {
            var team = GetComponentInParent<PlayerTeam>();
            if (team == null) return;

            var brain = GetComponentInChildren<CinemachineBrain>(true);
            var cameras = GetComponentsInChildren<CinemachineCamera>(true);

            if (brain == null) return;

            // Determinar el canal según el índice del jugador
            OutputChannels targetChannel = (team.SlotIndex == 0) ? OutputChannels.Channel01 : OutputChannels.Channel02;

            // Asignar el canal exclusivo al cerebro
            brain.ChannelMask = targetChannel;

            // Asignar el mismo canal a todas las cámaras virtuales de este jugador
            foreach (var cam in cameras)
            {
                cam.OutputChannel = targetChannel;
            }

            Debug.Log($"[CinemachineSplitScreenSetup] Jugador {team.SlotIndex} configurado en {targetChannel}");
        }
    }
}
