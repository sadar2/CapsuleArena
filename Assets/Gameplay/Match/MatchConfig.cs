using System;
using UnityEngine;

/// <summary>Tipo de topologÃ­a de la sesiÃ³n de juego (Local offline vs Online en red).</summary>
public enum SessionType { Local, Online }

/// <summary>Modalidades disponibles en juego local.</summary>
public enum LocalMode { PracticeBot, OneVsOne }

/// <summary>Modalidades disponibles en juego online.</summary>
public enum OnlineMode { OneVsOne, TwoVsTwo }

/// <summary>Tipo de perifÃ©rico asignado a un jugador en menÃºs locales.</summary>
public enum PlayerInputType { None, KeyboardMouse, Gamepad }

/// <summary>
/// PROPÃ“SITO:
/// Estructura de datos serializable que encapsula todos los parÃ¡metros de configuraciÃ³n de una partida.
/// Recopila el tipo de sesiÃ³n, modalidad, escena de arena, duraciÃ³n en minutos y asignaciÃ³n de perifÃ©ricos locales.
/// Se transfiere entre la interfaz de usuario de los menÃºs y las escenas de juego a travÃ©s de <see cref="MatchConfigStore"/>.
/// </summary>
[Serializable]
public class MatchConfig
{
    /// <summary>TopologÃ­a de la partida (Local u Online).</summary>
    public SessionType sessionType;

    /// <summary>Modalidad local seleccionada (Duelo 1v1 o prÃ¡ctica).</summary>
    public LocalMode localMode;

    /// <summary>Modalidad online seleccionada (1v1 o 2v2).</summary>
    public OnlineMode onlineMode;

    /// <summary>Nombre de la escena de Unity que alberga la arena de juego.</summary>
    public string arenaScene = "Training2Players";

    /// <summary>Identificador del tema o arena visual (e.g. "chinese_castle", "japanese_hood", "old_ruins").</summary>
    public string arenaId = "Default";

    /// <summary>Tipo de perifÃ©rico asignado al Jugador 1 en partidos locales.</summary>
    public PlayerInputType player1Input = PlayerInputType.None;

    /// <summary>Tipo de perifÃ©rico asignado al Jugador 2 en partidos locales.</summary>
    public PlayerInputType player2Input = PlayerInputType.None;

    /// <summary>DuraciÃ³n del tiempo reglamentario de partido en minutos (rango de 2 a 15).</summary>
    [Range(2, 15)]
    public int matchDurationMinutes = 2;
}