using Gameplay.Match.Arenas;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Clase utilitaria con las reglas de cálculo matemático y factores multiplicadores de jugabilidad
    /// que alteran la motricidad de los jugadores (<see cref="Player.PlayerMotor"/>, <see cref="Player.PlayerJump"/>)
    /// y de la pelota sin intervenir destructivamente sobre <see cref="Physics.gravity"/> global.
    /// Permite resolver la compatibilidad de escenarios, inversiones de control por náusea, restricciones de salto
    /// por fatiga, deslizamiento sobre hielo y fuerzas cinemáticas de viento o baja gravedad.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase puramente estática de lógica de juego.
    /// </summary>
    public static class ArenaHazardGameplay
    {
        /// <summary>
        /// Determina qué peligro único de escenario le corresponde a un identificador de arena dado.
        /// </summary>
        /// <param name="arenaId">Identificador único o nombre de la arena.</param>
        /// <returns>Peligro asociado (Rocas/Terremoto para castillo chino, Hielo para japón, Inundación para ruinas).</returns>
        public static UniqueScenarioHazard UniqueForArena(string arenaId)
        {
            if (string.IsNullOrWhiteSpace(arenaId))
                return UniqueScenarioHazard.None;
            if (arenaId.IndexOf("chinese", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                arenaId.IndexOf("castle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return UniqueScenarioHazard.Rocks;
            if (arenaId.IndexOf("japan", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return UniqueScenarioHazard.Ice;
            if (arenaId.IndexOf("ruin", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return UniqueScenarioHazard.Flood;
            return UniqueScenarioHazard.None;
        }

        /// <summary>
        /// Filtra y modifica el vector de desplazamiento de entrada del jugador;
        /// invierte los ejes (-move) si el peligro de Náusea se encuentra activo.
        /// </summary>
        /// <param name="move">Vector 2D original procedente del stick o WASD.</param>
        /// <returns>Vector 2D filtrado.</returns>
        public static Vector2 FilterMove(Vector2 move)
        {
            if (ArenaHazardRuntime.Has(ActivatableHazard.Nausea))
                return -move;
            return move;
        }

        /// <summary>
        /// Determina si se le autoriza el salto al jugador (False si sufre el peligro de Fatiga).
        /// </summary>
        public static bool AllowJump()
        {
            return !ArenaHazardRuntime.Has(ActivatableHazard.Fatigue);
        }

        /// <summary>
        /// Calcula el factor de escala sobre la fuerza de salto vertical del jugador.
        /// Aplica reducciones por Inundación o incrementos por Baja Gravedad.
        /// </summary>
        /// <param name="t">Parámetros de ajuste de peligros (<see cref="ArenaHazardDirector.Tuning"/>).</param>
        /// <returns>Multiplicador escalar de salto.</returns>
        public static float JumpScale(ArenaHazardDirector.Tuning t)
        {
            if (t == null) return 1f;
            float s = 1f;
            if (FloodActive)
                s *= Mathf.Max(0f, t.floodJumpMultiplier);
            if (ArenaHazardRuntime.Has(ActivatableHazard.LowGravity))
                s *= t.lowGravityJumpMultiplier;
            return s;
        }

        /// <summary>
        /// Calcula el factor multiplicador sobre la velocidad de desplazamiento y esprint del jugador,
        /// teniendo en cuenta Inundación, Fatiga o Bebida Energética.
        /// </summary>
        public static float MoveScale(ArenaHazardDirector.Tuning t, bool sprintHeld, float sprintMultiplier = 1.5f)
        {
            if (t == null) return sprintHeld ? sprintMultiplier : 1f;
            float s = 1f;

            if (FloodActive)
                s *= Mathf.Max(0f, t.floodMoveMultiplier);

            if (ArenaHazardRuntime.Has(ActivatableHazard.Fatigue))
                return s;

            if (ArenaHazardRuntime.Has(ActivatableHazard.EnergyDrink))
            {
                s *= t.energyAlwaysSprintMultiplier;
                if (sprintHeld)
                    s *= t.energyPressedSprintMultiplier;
                return s;
            }

            if (sprintHeld)
                s *= t.normalSprintMultiplier;
            return s;
        }

        /// <summary>
        /// Calcula el factor multiplicador sobre la velocidad efectiva de lanzamiento de la pelota
        /// durante la inundación activa (sin modificar los niveles internos de potencia ni recepciones).
        /// </summary>
        public static float ShotSpeedScale(ArenaHazardDirector.Tuning t)
        {
            if (t == null || !FloodActive)
                return 1f;
            return Mathf.Max(0f, t.floodShotMultiplier);
        }

        /// <summary>
        /// Indica si el peligro de terremoto está actualmente en su fase activa (no de advertencia).
        /// </summary>
        public static bool RocksActive =>
            ArenaHazardRuntime.Unique == UniqueScenarioHazard.Rocks && !ArenaHazardRuntime.UniqueWarning;

        /// <summary>
        /// Indica si el peligro de pista helada está actualmente en su fase activa (no de advertencia).
        /// </summary>
        public static bool IceActive =>
            ArenaHazardRuntime.Unique == UniqueScenarioHazard.Ice && !ArenaHazardRuntime.UniqueWarning;

        /// <summary>
        /// Indica si el peligro de inundación está actualmente en su fase activa (no de advertencia).
        /// </summary>
        public static bool FloodActive =>
            ArenaHazardRuntime.Unique == UniqueScenarioHazard.Flood && !ArenaHazardRuntime.UniqueWarning;

        /// <summary>
        /// Calcula el vector 3D de aceleración por viento relativo al eje lateral de la arena activa.
        /// </summary>
        /// <param name="t">Configuración de director de peligros.</param>
        /// <param name="forBall">True si la aceleración se aplica sobre la pelota (escalada por <see cref="ArenaHazardDirector.Tuning.windBallScale"/>).</param>
        /// <returns>Vector de fuerza en el espacio mundial.</returns>
        public static Vector3 WindAcceleration(ArenaHazardDirector.Tuning t, bool forBall = false)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.Wind) || !ArenaHazardRuntime.IsWindGustActive)
                return Vector3.zero;

            Transform root = ArenaThemeRuntime.ActiveThemeRoot != null
                ? ArenaThemeRuntime.ActiveThemeRoot.transform
                : null;
            Vector3 right = root != null ? root.right : Vector3.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.0001f)
                right = Vector3.right;
            right.Normalize();
            float mag = t.windAcceleration;
            if (forBall)
                mag *= t.windBallScale;
            return right * (ArenaHazardRuntime.WindSign * mag);
        }

        /// <summary>
        /// Retorna el vector de velocidad continua de arrastre o deriva que el viento produce sobre los avatares.
        /// </summary>
        public static Vector3 WindDriftVelocity(ArenaHazardDirector.Tuning t)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.Wind) || !ArenaHazardRuntime.IsWindGustActive)
                return Vector3.zero;
            Vector3 dir = WindDirection();
            if (dir.sqrMagnitude < 0.0001f)
                return Vector3.zero;
            return dir * t.windDriftSpeed;
        }

        /// <summary>
        /// Retorna el vector director normalizado hacia donde sopla el viento en la escena activa.
        /// </summary>
        public static Vector3 WindDirection()
        {
            var t = HazardSettings.ResolveTuning();
            Vector3 acc = WindAcceleration(t);
            if (acc.sqrMagnitude < 0.0001f)
            {
                Transform root = ArenaThemeRuntime.ActiveThemeRoot != null
                    ? ArenaThemeRuntime.ActiveThemeRoot.transform
                    : null;
                Vector3 right = root != null ? root.right : Vector3.right;
                right.y = 0f;
                if (right.sqrMagnitude < 0.0001f)
                    right = Vector3.right;
                return right.normalized * (ArenaHazardRuntime.WindSign >= 0f ? 1f : -1f);
            }

            return acc.normalized;
        }

        /// <summary>
        /// Calcula la fuerza de gravedad compensatoria necesaria para simular baja gravedad por cuerpo.
        /// </summary>
        public static Vector3 ExtraGravity(ArenaHazardDirector.Tuning t)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.LowGravity))
                return Vector3.zero;
            return Physics.gravity * (t.lowGravityBodyMultiplier - 1f);
        }

        private static ScoreManager _cachedScoreManager;

        /// <summary>
        /// Limpia las referencias cacheadas de escena al finalizar la partida o cambiar de escena.
        /// </summary>
        public static void ClearCaches()
        {
            _cachedScoreManager = null;
        }

        /// <summary>
        /// Comprueba si el equipo del jugador lidera el marcador por al menos 2 goles de ventaja,
        /// utilizado para aplicar handicap en la probabilidad de tropezar por terremoto.
        /// </summary>
        public static bool IsLeader(PlayerTeam team)
        {
            if (team == null) return false;
            if (_cachedScoreManager == null)
                _cachedScoreManager = Object.FindFirstObjectByType<ScoreManager>();
            if (_cachedScoreManager == null) return false;
            int lead = _cachedScoreManager.ScoreTeamA - _cachedScoreManager.ScoreTeamB;
            if (Mathf.Abs(lead) < 2) return false;
            if (lead >= 2) return team.Team == Team.TeamA;
            return team.Team == Team.TeamB;
        }
    }
}