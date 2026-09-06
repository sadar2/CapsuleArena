using System;

namespace CapsuleArena.Core.Networking.Models
{
    /// <summary>
    /// Modalidad de emparejamiento / capacidad mÃ¡xima de jugadores en una sala online.
    /// </summary>
    public enum OnlineQueueMode
    {
        /// <summary>Duelo 1 contra 1 (capacidad total: 2 jugadores).</summary>
        OneVsOne = 2,
        /// <summary>Partido por parejas 2 contra 2 (capacidad total: 4 jugadores).</summary>
        TwoVsTwo = 4
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// Objeto de transferencia de datos (DTO serializable) que representa una sala de juego en los directorios de red.
    /// Contiene metadatos de configuraciÃ³n: identificador Ãºnico, nombre de la partida, aforo mÃ¡ximo,
    /// estado de progreso, exigencia de contraseÃ±a y endpoint de conexiÃ³n (direcciÃ³n IP/Relay y puerto UDP).
    ///
    /// DÃ“NDE SE COLOCA:
    /// No es un MonoBehaviour. Estructura de datos consumida por <see cref="CapsuleArena.Core.Networking.Services.IRoomDirectory"/>,
    /// <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/> y serializada a JSON en disco o enviada al backend.
    /// </summary>
    [Serializable]
    public sealed class RoomDescriptor
    {
        /// <summary>Identificador Ãºnico de la sala (GUID o ID asignado por el backend).</summary>
        public string roomId;

        /// <summary>Nombre descriptivo visible en el listado de partidas pÃºblicas.</summary>
        public string matchName;

        /// <summary>Modalidad de partido (1vs1 o 2vs2).</summary>
        public OnlineQueueMode mode;

        /// <summary>Bandera visual que indica si el acceso requiere contraseÃ±a previa.</summary>
        public bool requiresPassword;

        /// <summary>Capacidad mÃ¡xima total de jugadores simultÃ¡neos.</summary>
        public int maxPlayers;

        /// <summary>NÃºmero actual de jugadores presentes en la sala.</summary>
        public int currentPlayers;

        /// <summary>Verdadero si el partido ya ha comenzado (evita uniones tardÃ­as).</summary>
        public bool inProgress;

        /// <summary>DirecciÃ³n de conexiÃ³n: IP LAN ("192.168.x.x"), loopback ("127.0.0.1") o prefijo Relay ("relay:JOINCODE").</summary>
        public string address = "127.0.0.1";

        /// <summary>Puerto UDP de escucha de la sesiÃ³n de juego (por defecto 7777).</summary>
        public ushort port = 7777;

        /// <summary>
        /// RepresentaciÃ³n legible en texto para elementos de interfaz grÃ¡fica y registros de consola.
        /// </summary>
        public override string ToString()
        {
            return $"{matchName} ({currentPlayers}/{maxPlayers}) {(requiresPassword ? "[PW]" : "")}";
        }
    }
}