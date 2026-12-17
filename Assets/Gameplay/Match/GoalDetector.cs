using System;
using UnityEngine;
using Gameplay.Match;

/// <summary>
/// PROPÓSITO:
/// Árbitro central de detección de goles.
/// Previene la notificación de goles espurios múltiples causados por rebotes sucesivos
/// del balón dentro de la portería mediante un cerrojo de seguridad (<see cref="goalLocked"/>).
/// Emite el evento <see cref="OnGoalScored"/> consumido por <see cref="GameStateManager"/>.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al GameObject del árbitro/detector de goles en la escena de juego.
/// </summary>
public class GoalDetector : MonoBehaviour
{
    public static GoalDetector Instance { get; private set; }

    private bool goalLocked;

    /// <summary>Evento emitido al registrarse un gol válido para un equipo.</summary>
    public event Action<Team> OnGoalScored;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Intenta registrar un gol para el equipo beneficiado.
    /// Si el cerrojo de gol está activo, la solicitud se descarta.
    /// </summary>
    /// <param name="team">Equipo que anotó el gol.</param>
    /// <param name="ballRb">Rigidbody de la pelota que cruzó la línea.</param>
    /// <returns>True si el gol fue aceptado y notificado con éxito.</returns>
    public bool TryRegisterGoal(Team team, Rigidbody ballRb)
    {
        if (goalLocked)
        {
            Debug.Log($"[GoalDetector] Gol bloqueado (lock activo): {team}");
            return false;
        }

        Debug.Log($"GOAL DETECTADO: {team}");

        if (OnGoalScored == null)
        {
            Debug.LogWarning("[GoalDetector] Gol detectado pero nadie está suscrito (GameStateManager).");
            return false;
        }

        goalLocked = true;
        OnGoalScored.Invoke(team);
        return true;
    }

    /// <summary>
    /// Libera el cerrojo de gol al reanudarse el partido tras el saque neutral.
    /// </summary>
    public void ResetLock()
    {
        goalLocked = false;
    }
}