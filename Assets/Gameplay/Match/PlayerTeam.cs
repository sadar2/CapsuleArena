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
    }
}
