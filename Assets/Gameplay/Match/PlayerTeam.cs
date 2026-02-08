//FASE 1-4 PRIMERA: Este script define la clase PlayerTeam, que se encarga de almacenar información sobre el equipo y la posición del jugador en un partido. Es útil para gestionar partidas 1v1 o 2v2, permitiendo asignar a cada jugador un equipo (TeamA o TeamB) y un índice de slot (0 o 1). La clase incluye un método Initialize para configurar estos valores, manteniendo la encapsulación al no exponer setters públicos.
/*using UnityEngine;

namespace Gameplay.Match
{
    public class PlayerTeam : MonoBehaviour
    {
        [SerializeField] private Team team = Team.TeamA;

        // Para 2v2: 0 o 1 (en 1v1 da igual, se usa 0)
        [SerializeField] private int slotIndex = 0;

        public Team Team => team;
        public int SlotIndex => slotIndex;
    }
}*/

//FASE 5 - Añadimos método Initialize para configurar equipo y slot desde el bootstrap, manteniendo encapsulación (no hay setters públicos).
using UnityEngine;

namespace Gameplay.Match
{
    public class PlayerTeam : MonoBehaviour
    {
        [SerializeField] private Team team = Team.TeamA;

        // Para 2v2: 0 o 1 (en 1v1 da igual, se usa 0)
        [SerializeField] private int slotIndex = 0;

        public Team Team => team;
        public int SlotIndex => slotIndex;

        /// <summary>
        /// Inicializa el equipo y slot del jugador (usado por bootstrap/spawner).
        /// Mantiene encapsulación: no hay setters públicos.
        /// </summary>
        public void Initialize(Team newTeam, int newSlotIndex)
        {
            team = newTeam;
            slotIndex = newSlotIndex;
        }
    }
}

