using System;
using UnityEngine;

/// <summary>Tipo de topología de la sesión de juego (Local offline vs Online en red).</summary>
public enum SessionType { Local, Online }

/// <summary>Modalidades disponibles en juego local.</summary>
public enum LocalMode { PracticeBot, OneVsOne }

/// <summary>Modalidades disponibles en juego online.</summary>
public enum OnlineMode { OneVsOne, TwoVsTwo }

/// <summary>Tipo de periférico asignado a un jugador en menús locales.</summary>
public enum PlayerInputType { None, KeyboardMouse, Gamepad }

/// <summary>
/// PROPÓSITO:
/// Estructura de datos serializable que encapsula todos los parámetros de configuración de una partida.
/// Recopila el tipo de sesión, modalidad, escena de arena, duración en minutos y asignación de periféricos locales.
/// Se transfiere entre la interfaz de usuario de los menús y las escenas de juego a través de <see cref="MatchConfigStore"/>.
/// </summary>
[Serializable]
public class MatchConfig
{
    /// <summary>Topología de la partida (Local u Online).</summary>
    public SessionType sessionType;

    /// <summary>Modalidad local seleccionada (Duelo 1v1 o práctica).</summary>
    public LocalMode localMode;

    /// <summary>Modalidad online seleccionada (1v1 o 2v2).</summary>
    public OnlineMode onlineMode;

    /// <summary>Nombre de la escena de Unity que alberga la arena de juego.</summary>
    public string arenaScene = "Training2Players";

    /// <summary>Identificador del tema o arena visual (e.g. "chinese_castle", "japanese_hood", "old_ruins").</summary>
    public string arenaId = "Default";

    /// <summary>Tipo de periférico asignado al Jugador 1 en partidos locales.</summary>
    public PlayerInputType player1Input = PlayerInputType.None;

    /// <summary>Tipo de periférico asignado al Jugador 2 en partidos locales.</summary>
    public PlayerInputType player2Input = PlayerInputType.None;

    /// <summary>Duración del tiempo reglamentario de partido en minutos (rango de 2 a 15).</summary>
    [Range(2, 15)]
    public int matchDurationMinutes = 2;
}