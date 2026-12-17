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
        /// <summary>Altura mÃ¡xima en metros para muestreo aleatorio en la boca de gol del remate débil aéreo.</summary>
        public const float MaxGoalHeight = 3f;

        /// <summary>Margen adicional por defecto respecto al radio de la pelota para evitar postes y larguero.</summary>
        public const float DefaultGoalClearance = 0.14f;

        /// <summary>Altura máxima segura objetivo para evitar respawns involuntarios del balón.</summary>
        public const float DefaultSafeApexHeight = 9f;

        private struct GoalOpening
        {
            public Vector3 center;
            public Vector3 widthAxis;
            public Vector3 planeNormal;
            public float minSafeLat;
            public float maxSafeLat;
            public float minSafeY;
            public float maxSafeY;
        }

        /// <summary>
        /// Indica si existe una portería rival activa para el jugador atacante.
        /// </summary>
        public static bool HasOpponentGoal(PlayerMotor hitter)
        {
            return TryResolveScoringGoal(hitter, out _);
        }

        /// <summary>
        /// Comprueba si el rayo de la mirilla del propietario intersecta la apertura segura de la portería rival
        /// y devuelve el vector unitario desde la posición real del balón hasta dicho punto.
        /// </summary>
        public static bool TryResolveCrosshairGoalDirection(
            PlayerMotor hitter,
            Vector3 ballPos,
            Vector3 rayOrigin,
            Vector3 rayDirection,
            float ballRadius,
            float clearance,
            out Vector3 directionFromBall)
        {
            directionFromBall = Vector3.forward;
            if (!TryResolveScoringGoal(hitter, out GoalTrigger goal))
                return false;

            if (!TryComputeGoalOpening(goal, ballPos, ballRadius, clearance, out GoalOpening opening))
                return false;

            if (!TryIntersectOpening(opening, rayOrigin, rayDirection, out Vector3 hitPoint))
                return false;

            Vector3 delta = hitPoint - ballPos;
            if (delta.sqrMagnitude < 0.0001f)
                return false;

            directionFromBall = delta.normalized;
            return true;
        }

        /// <summary>
        /// Resuelve de forma autoritativa la dirección balística del remate aéreo fuerte desde la posición real del balón:
        /// respeta el punto apuntado si cae en la apertura segura, o elige un punto aleatorio válido (incluso de espaldas).
        /// </summary>
        public static bool TryComputeAerialStrongDirection(
            PlayerMotor hitter,
            Vector3 ballPos,
            Vector3 aimDirection,
            float launchSpeed,
            float ballRadius,
            float clearance,
            float maxSafeApexHeight,
            out Vector3 direction)
        {
            direction = Vector3.forward;
            if (!TryResolveScoringGoal(hitter, out GoalTrigger goal))
                return false;

            if (!TryComputeGoalOpening(goal, ballPos, ballRadius, clearance, out GoalOpening opening))
                return false;

            Vector3 target;
            if (aimDirection.sqrMagnitude >= 0.0001f
                && TryIntersectOpening(opening, ballPos, aimDirection.normalized, out Vector3 aimedHit))
            {
                target = aimedHit;
            }
            else
            {
                float lateral = Random.Range(opening.minSafeLat, opening.maxSafeLat);
                float y = Random.Range(opening.minSafeY, opening.maxSafeY);
                target = new Vector3(opening.center.x, 0f, opening.center.z)
                    + opening.widthAxis * lateral
                    + Vector3.up * y;
            }

            direction = ComputeBallisticDirection(ballPos, target, launchSpeed, maxSafeApexHeight);
            return direction.sqrMagnitude >= 0.0001f;
        }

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
            if (!TryResolveScoringGoal(hitter, out GoalTrigger goal))
                return false;

            Vector3 target = SampleGoalTarget(goal);
            Vector3 delta = target - from;
            if (delta.sqrMagnitude < 0.0001f)
                return false;

            direction = delta.normalized;
            return true;
        }

        private static bool TryResolveScoringGoal(PlayerMotor hitter, out GoalTrigger goal)
        {
            goal = null;
            if (hitter == null)
                return false;

            var team = hitter.GetComponent<PlayerTeam>() ?? hitter.GetComponentInParent<PlayerTeam>();
            if (team == null)
                return false;

            goal = FindScoringGoal(team.Team);
            return goal != null;
        }

        private static bool TryComputeGoalOpening(
            GoalTrigger goal,
            Vector3 referencePos,
            float ballRadius,
            float clearance,
            out GoalOpening opening)
        {
            opening = default;
            var triggerCol = goal.GetComponent<Collider>();
            if (triggerCol == null)
                return false;

            Bounds b = triggerCol.bounds;
            bool alongX = b.size.x >= b.size.z;
            Vector3 widthAxis = alongX ? Vector3.right : Vector3.forward;
            Vector3 planeNormal = alongX ? Vector3.forward : Vector3.right;
            if (Vector3.Dot(planeNormal, referencePos - b.center) < 0f)
                planeNormal = -planeNormal;

            float centerLat = Vector3.Dot(b.center, widthAxis);
            float halfExtent = alongX ? b.extents.x : b.extents.z;
            float leftLimit = -halfExtent;
            float rightLimit = halfExtent;
            float floorY = Mathf.Max(0f, b.min.y);
            float topLimit = b.max.y;
            bool foundCrossbar = false;
            float crossbarBottomY = float.PositiveInfinity;

            var colliders = goal.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < colliders.Length; i++)
            {
                var fc = colliders[i];
                if (fc == null || !fc.enabled || fc.isTrigger || !fc.gameObject.activeInHierarchy)
                    continue;

                Bounds fb = fc.bounds;
                float fcHalfW = alongX ? fb.extents.x : fb.extents.z;
                float fcRelCenter = Vector3.Dot(fb.center, widthAxis) - centerLat;
                float fcMinLat = fcRelCenter - fcHalfW;
                float fcMaxLat = fcRelCenter + fcHalfW;

                // Larguero: collider sólido ancho situado en la parte superior del arco
                if (fcHalfW >= halfExtent * 0.25f && fb.min.y > floorY + 0.5f)
                {
                    foundCrossbar = true;
                    crossbarBottomY = Mathf.Min(crossbarBottomY, fb.min.y);
                    continue;
                }

                // Postes laterales: colliders sólidos estrechos y altos a izquierda/derecha del centro
                if (fcHalfW < halfExtent * 0.20f && fb.max.y > floorY + 0.3f)
                {
                    if (fcRelCenter < 0f)
                        leftLimit = Mathf.Max(leftLimit, fcMaxLat);
                    else if (fcRelCenter > 0f)
                        rightLimit = Mathf.Min(rightLimit, fcMinLat);
                }
            }

            if (foundCrossbar)
                topLimit = crossbarBottomY;

            float safeRadius = Mathf.Max(0.05f, ballRadius) + Mathf.Max(0f, clearance);
            float minSafeLat = leftLimit + safeRadius;
            float maxSafeLat = rightLimit - safeRadius;
            if (minSafeLat > maxSafeLat)
                return false;

            float minSafeY = floorY + Mathf.Max(0.05f, ballRadius) + 0.08f;
            float maxSafeY = topLimit - safeRadius;
            if (minSafeY > maxSafeY)
                return false;

            opening = new GoalOpening
            {
                center = b.center,
                widthAxis = widthAxis,
                planeNormal = planeNormal,
                minSafeLat = minSafeLat,
                maxSafeLat = maxSafeLat,
                minSafeY = minSafeY,
                maxSafeY = maxSafeY
            };
            return true;
        }

        private static bool TryIntersectOpening(
            in GoalOpening opening,
            Vector3 rayOrigin,
            Vector3 rayDirection,
            out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;
            float denom = Vector3.Dot(rayDirection, opening.planeNormal);
            if (Mathf.Abs(denom) < 0.0001f)
                return false;

            float t = Vector3.Dot(opening.center - rayOrigin, opening.planeNormal) / denom;
            if (t <= 0.01f)
                return false;

            hitPoint = rayOrigin + rayDirection * t;
            float lateral = Vector3.Dot(hitPoint - opening.center, opening.widthAxis);
            return lateral >= opening.minSafeLat
                && lateral <= opening.maxSafeLat
                && hitPoint.y >= opening.minSafeY
                && hitPoint.y <= opening.maxSafeY;
        }

        private static Vector3 ComputeBallisticDirection(
            Vector3 origin,
            Vector3 target,
            float speed,
            float maxSafeApexHeight)
        {
            Vector3 toTarget = target - origin;
            Vector3 toTargetXZ = new Vector3(toTarget.x, 0f, toTarget.z);
            float d = toTargetXZ.magnitude;
            float dy = toTarget.y;
            float g = Mathf.Abs(Physics.gravity.y);

            if (d < 0.05f || g < 0.0001f || speed < 0.0001f)
                return toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.forward;

            Vector3 flatDir = toTargetXZ / d;
            float v2 = speed * speed;
            float disc = v2 * v2 - g * (g * d * d + 2f * dy * v2);

            float cosTheta;
            float sinTheta;
            if (disc >= 0f)
            {
                float tanTheta = (v2 - Mathf.Sqrt(disc)) / (g * d);
                cosTheta = 1f / Mathf.Sqrt(1f + tanTheta * tanTheta);
                sinTheta = tanTheta * cosTheta;
            }
            else
            {
                // Objetivo fuera de alcance balístico directo a esta velocidad: ángulo seguro de alcance máximo
                sinTheta = Mathf.Sqrt(0.5f);
                cosTheta = sinTheta;
            }

            if (sinTheta > 0f)
            {
                float availableHeight = Mathf.Max(0f, maxSafeApexHeight - origin.y);
                float maxSin = Mathf.Clamp01(Mathf.Sqrt(2f * g * availableHeight) / speed);
                if (sinTheta > maxSin)
                {
                    sinTheta = maxSin;
                    cosTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - sinTheta * sinTheta));
                }
            }

            return (flatDir * cosTheta + Vector3.up * sinTheta).normalized;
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