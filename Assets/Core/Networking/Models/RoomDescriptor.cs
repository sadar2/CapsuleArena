using System;

namespace CapsuleArena.Core.Networking.Models
{
    /// <summary>
    /// Modalidad de emparejamiento / capacidad máxima de jugadores en una sala online.
    /// </summary>
    public enum OnlineQueueMode
    {
        /// <summary>Duelo 1 contra 1 (capacidad total: 2 jugadores).</summary>
        OneVsOne = 2,
        /// <summary>Partido por parejas 2 contra 2 (capacidad total: 4 jugadores).</summary>
        TwoVsTwo = 4
    }

    /// <summary>
    /// PROPÓSITO:
    /// Objeto de transferencia de datos (DTO serializable) que representa una sala de juego en los directorios de red.
    /// Contiene metadatos de configuración: identificador único, nombre de la partida, aforo máximo,
    /// estado de progreso, exigencia de contraseña y endpoint de conexión (dirección IP/Relay y puerto UDP).
    ///
    /// DÓNDE SE COLOCA:
    /// No es un MonoBehaviour. Estructura de datos consumida por <see cref="CapsuleArena.Core.Networking.Services.IRoomDirectory"/>,
    /// <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/> y serializada a JSON en disco o enviada al backend.
    /// </summary>
    [Serializable]
    public sealed class RoomDescriptor
    {
        /// <summary>Identificador único de la sala (GUID o ID asignado por el backend).</summary>
        public string roomId;

        /// <summary>Nombre descriptivo visible en el listado de partidas públicas.</summary>
        public string matchName;

        /// <summary>Modalidad de partido (1vs1 o 2vs2).</summary>
        public OnlineQueueMode mode;

        /// <summary>Bandera visual que indica si el acceso requiere contraseña previa.</summary>
        public bool requiresPassword;

        /// <summary>Capacidad máxima total de jugadores simultáneos.</summary>
        public int maxPlayers;

        /// <summary>Número actual de jugadores presentes en la sala.</summary>
        public int currentPlayers;

        /// <summary>Verdadero si el partido ya ha comenzado (evita uniones tardías).</summary>
        public bool inProgress;

        /// <summary>Dirección de conexión: IP LAN ("192.168.x.x"), loopback ("127.0.0.1") o prefijo Relay ("relay:JOINCODE").</summary>
        public string address = "127.0.0.1";

        /// <summary>Puerto UDP de escucha de la sesión de juego (por defecto 7777).</summary>
        public ushort port = 7777;

        /// <summary>
        /// Representación legible en texto para elementos de interfaz gráfica y registros de consola.
        /// </summary>
        public override string ToString()
        {
            return $"{matchName} ({currentPlayers}/{maxPlayers}) {(requiresPassword ? "[PW]" : "")}";
        }
    }
}