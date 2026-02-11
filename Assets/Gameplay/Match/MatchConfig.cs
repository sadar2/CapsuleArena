using System;
using UnityEngine;

public enum SessionType { Local, Online }
public enum LocalMode { PracticeBot, OneVsOne }   // Bot no implementado aún
public enum OnlineMode { OneVsOne, TwoVsTwo }     // Futuro

// UI/Input selection (menú) - escalable a futuro
public enum PlayerInputType { None, KeyboardMouse, Gamepad }

[Serializable]
public class MatchConfig
{
    public SessionType sessionType;

    // Local
    public LocalMode localMode;

    // Online
    public OnlineMode onlineMode;

    // Arena / Scene (por ahora escena de test)
    public string arenaScene = "Training2Players";

    // Futuro: arenaId, reglas, etc.
    public string arenaId = "Default";

    // --- New (Phase 6): input selection ---
    public PlayerInputType player1Input = PlayerInputType.None;
    public PlayerInputType player2Input = PlayerInputType.None;

    // --- New (Phase 6): match duration ---
    [Range(2, 15)]
    public int matchDurationMinutes = 2;
}
