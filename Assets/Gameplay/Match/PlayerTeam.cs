using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Contenedor de datos de identidad competitiva (equipo asignado y ranura/slot) para la cÃ¡psula del jugador.
    /// Permite a los sistemas de gol, interfaz y reglas determinar a quÃ© bando (<see cref="Team.TeamA"/> o <see cref="Team.TeamB"/>)
    /// pertenece la cÃ¡psula.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject raÃ­z del prefab del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
    /// </summary>
    public class PlayerTeam : MonoBehaviour
    {
        [Tooltip("Equipo al que pertenece este jugador.")]
        [SerializeField] private Team team = Team.TeamA;

        [Tooltip("Ãndice de ranura competitiva (0 o 1 en 2v2).")]
        [SerializeField] private int slotIndex = 0;

        /// <summary>Equipo asignado.</summary>
        public Team Team => team;

        /// <summary>Ãndice del slot de posiciÃ³n.</summary>
        public int SlotIndex => slotIndex;

        /// <summary>
        /// Inicializa el equipo y slot del jugador desde los bootstraps de partida manteniendo la encapsulaciÃ³n.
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