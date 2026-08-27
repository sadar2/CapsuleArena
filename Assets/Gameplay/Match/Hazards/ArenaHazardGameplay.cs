using Gameplay.Match.Arenas;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// Multiplicadores que leen PlayerMotor / PlayerJump. Sin UnityEngine.Physics global
    /// (la baja gravedad se aplica por jugador para no romper la pelota).
    /// </summary>
    public static class ArenaHazardGameplay
    {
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

        public static Vector2 FilterMove(Vector2 move)
        {
            if (ArenaHazardRuntime.Has(ActivatableHazard.Nausea))
                return -move;
            return move;
        }

        public static bool AllowJump()
        {
            return !ArenaHazardRuntime.Has(ActivatableHazard.Fatigue);
        }

        public static float JumpScale(ArenaHazardDirector.Tuning t)
        {
            if (t == null) return 1f;
            float s = 1f;
            if (ArenaHazardRuntime.Unique == UniqueScenarioHazard.Flood && !ArenaHazardRuntime.UniqueWarning)
                s *= t.floodJumpMultiplier;
            if (ArenaHazardRuntime.Has(ActivatableHazard.LowGravity))
                s *= t.lowGravityJumpMultiplier;
            return s;
        }

        public static float MoveScale(ArenaHazardDirector.Tuning t, bool sprintHeld, float sprintMultiplier = 1.5f)
        {
            if (t == null) return sprintHeld ? sprintMultiplier : 1f;
            float s = 1f;

            if (ArenaHazardRuntime.Unique == UniqueScenarioHazard.Flood && !ArenaHazardRuntime.UniqueWarning)
                s *= t.floodMoveMultiplier;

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

        public static float AccelerationScale(ArenaHazardDirector.Tuning t)
        {
            if (t == null) return 1f;
            if (!IceActive)
                return 1f;
            return t.iceAccelerationMultiplier;
        }

        public static float BrakeScale(ArenaHazardDirector.Tuning t)
        {
            if (t == null) return 1f;
            if (!IceActive)
                return 1f;
            return t.iceBrakeMultiplier;
        }

        public static bool IceActive =>
            ArenaHazardRuntime.Unique == UniqueScenarioHazard.Ice && !ArenaHazardRuntime.UniqueWarning;

        public static Vector3 WindAcceleration(ArenaHazardDirector.Tuning t, bool forBall = false)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.Wind))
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

        public static Vector3 WindDriftVelocity(ArenaHazardDirector.Tuning t)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.Wind))
                return Vector3.zero;
            Vector3 dir = WindDirection();
            if (dir.sqrMagnitude < 0.0001f)
                return Vector3.zero;
            return dir * t.windDriftSpeed;
        }

        public static Vector3 WindDirection()
        {
            var t = ArenaHazardDirector.Instance != null
                ? ArenaHazardDirector.Instance.Settings
                : null;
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

        public static Vector3 ExtraGravity(ArenaHazardDirector.Tuning t)
        {
            if (t == null || !ArenaHazardRuntime.Has(ActivatableHazard.LowGravity))
                return Vector3.zero;
            return Physics.gravity * (t.lowGravityBodyMultiplier - 1f);
        }

        public static bool IsLeader(PlayerTeam team)
        {
            if (team == null) return false;
            var scores = Object.FindFirstObjectByType<ScoreManager>();
            if (scores == null) return false;
            int lead = scores.ScoreTeamA - scores.ScoreTeamB;
            if (Mathf.Abs(lead) < 2) return false;
            if (lead >= 2) return team.Team == Team.TeamA;
            return team.Team == Team.TeamB;
        }
    }
}
