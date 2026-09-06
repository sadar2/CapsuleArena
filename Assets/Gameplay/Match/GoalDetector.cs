using System;
using UnityEngine;
using Gameplay.Match;

/// <summary>
/// PROPÃ“SITO:
/// Ãrbitro central de detecciÃ³n de goles.
/// Previene la notificaciÃ³n de goles espurios mÃºltiples causados por rebotes sucesivos
/// del balÃ³n dentro de la porterÃ­a mediante un cerrojo de seguridad (<see cref="goalLocked"/>).
/// Emite el evento <see cref="OnGoalScored"/> consumido por <see cref="GameStateManager"/>.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al GameObject del Ã¡rbitro/detector de goles en la escena de juego.
/// </summary>
public class GoalDetector : MonoBehaviour
{
    public static GoalDetector Instance { get; private set; }

    private bool goalLocked;

    /// <summary>Evento emitido al registrarse un gol vÃ¡lido para un equipo.</summary>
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
    /// Si el cerrojo de gol estÃ¡ activo, la solicitud se descarta.
    /// </summary>
    /// <param name="team">Equipo que anotÃ³ el gol.</param>
    /// <param name="ballRb">Rigidbody de la pelota que cruzÃ³ la lÃ­nea.</param>
    /// <returns>True si el gol fue aceptado y notificado con Ã©xito.</returns>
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
            Debug.LogWarning("[GoalDetector] Gol detectado pero nadie estÃ¡ suscrito (GameStateManager).");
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