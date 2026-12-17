using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Contenedor de datos de identidad competitiva (equipo asignado y ranura/slot) para la cápsula del jugador.
    /// Permite a los sistemas de gol, interfaz y reglas determinar a qué bando (<see cref="Team.TeamA"/> o <see cref="Team.TeamB"/>)
    /// pertenece la cápsula.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject raíz del prefab del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
    /// </summary>
    public class PlayerTeam : MonoBehaviour
    {
        [Tooltip("Equipo al que pertenece este jugador.")]
        [SerializeField] private Team team = Team.TeamA;

        [Tooltip("Índice de ranura competitiva (0 o 1 en 2v2).")]
        [SerializeField] private int slotIndex = 0;

        /// <summary>Equipo asignado.</summary>
        public Team Team => team;

        /// <summary>Índice del slot de posición.</summary>
        public int SlotIndex => slotIndex;

        /// <summary>
        /// Inicializa el equipo y slot del jugador desde los bootstraps de partida manteniendo la encapsulación.
        /// </summary>
        /// <param name="newTeam">Bando asignado.</param>
        /// <param name="newSlotIndex">Ã ndice de slot competitivo.</param>
        /// 
        [SerializeField] private SpriteRenderer teamIndicator;

         void Start()
        {
            SetTeam(team);
        }

        public void Initialize(Team newTeam, int newSlotIndex)
        {
            team = newTeam;
            slotIndex = newSlotIndex;
            SetTeam(newTeam);
        }
        public void SetTeam(Team team)
        {
            if (teamIndicator != null)
            {
            teamIndicator.color = (team == Team.TeamA) ? Color.green : Color.red;
            }
        }
    }
}