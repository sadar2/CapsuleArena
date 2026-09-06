using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Algoritmo matemÃ¡tico y espacial de asistencia de tiro a porterÃ­a contraria (Lob Shot / Golpe Elevado).
    /// Calcula una trayectoria orientada hacia la porterÃ­a rival muestreando la apertura lateral del arco
    /// y una cota de altura variable (<see cref="MaxGoalHeight"/>) para generar disparos bombeados creÃ­bles y competitivos.
    ///
    /// DÃ“NDE SE COLOCA:
    /// Clase estÃ¡tica utilitaria consumida por <see cref="PlayerHitboxAvanzado"/> al ejecutar golpes altos.
    /// </summary>
    public static class GoalShotAim
    {
        /// <summary>Altura mÃ¡xima en metros para muestreo aleatorio en la boca de gol.</summary>
        public const float MaxGoalHeight = 3f;

        /// <summary>
        /// Intenta calcular la direcciÃ³n vectorial normalizada hacia la porterÃ­a rival a partir de la posiciÃ³n del atacante.
        /// </summary>
        /// <param name="hitter">Jugador que realiza el disparo.</param>
        /// <param name="from">PosiciÃ³n de origen del impacto.</param>
        /// <param name="direction">Vector de direcciÃ³n resultante hacia el arco.</param>
        /// <returns>True si se localizÃ³ la porterÃ­a rival y se generÃ³ una direcciÃ³n vÃ¡lida.</returns>
        public static bool TryAimAtOpponentGoal(PlayerMotor hitter, Vector3 from, out Vector3 direction)
        {
            direction = Vector3.forward;
            if (hitter == null)
                return false;

            var team = hitter.GetComponent<PlayerTeam>() ?? hitter.GetComponentInParent<PlayerTeam>();
            if (team == null)
                return false;

            Team scoringTeam = team.Team;
            GoalTrigger goal = FindScoringGoal(scoringTeam);
            if (goal == null)
                return false;

            Vector3 target = SampleGoalTarget(goal);
            Vector3 delta = target - from;
            if (delta.sqrMagnitude < 0.0001f)
                return false;

            direction = delta.normalized;
            return true;
        }

        /// <summary>
        /// Localiza el GoalTrigger en escena configurado para otorgar puntos al equipo atacante.
        /// </summary>
        private static GoalTrigger FindScoringGoal(Team scoringTeam)
        {
            var goals = Object.FindObjectsByType<GoalTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            GoalTrigger best = null;
            float bestArea = -1f;
            for (int i = 0; i < goals.Length; i++)
            {
                var g = goals[i];
                if (g == null || !g.isActiveAndEnabled)
                    continue;
                if (g.GoalForTeam != scoringTeam)
                    continue;
                if (!g.gameObject.activeInHierarchy)
                    continue;

                var col = g.GetComponent<Collider>();
                float area = 1f;
                if (col != null)
                {
                    Vector3 s = col.bounds.size;
                    area = s.x * s.z;
                }

                if (area > bestArea)
                {
                    bestArea = area;
                    best = g;
                }
            }

            return best;
        }

        /// <summary>
        /// Muestrea un punto tridimensional dentro del rectÃ¡ngulo del arco rival.
        /// </summary>
        private static Vector3 SampleGoalTarget(GoalTrigger goal)
        {
            var col = goal.GetComponent<Collider>();
            Vector3 center = goal.transform.position;
            float halfWidth = 1.6f;
            Vector3 widthAxis = goal.transform.right;
            widthAxis.y = 0f;
            if (widthAxis.sqrMagnitude < 0.0001f)
                widthAxis = Vector3.right;
            widthAxis.Normalize();

            if (col != null)
            {
                Bounds b = col.bounds;
                center = b.center;
                if (b.size.x >= b.size.z)
                {
                    widthAxis = Vector3.right;
                    halfWidth = b.extents.x * 0.9f;
                }
                else
                {
                    widthAxis = Vector3.forward;
                    halfWidth = b.extents.z * 0.9f;
                }
            }

            float y = Random.Range(0f, MaxGoalHeight);
            float lateral = Random.Range(-halfWidth, halfWidth);
            return new Vector3(center.x, y, center.z) + widthAxis * lateral;
        }
    }
}