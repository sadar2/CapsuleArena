using System.Collections.Generic;
using CapsuleArena.Core.Networking.Models;

namespace CapsuleArena.Core.Networking.Services
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Contrato de interfaz para proveedores de directorio de salas multijugador.
    /// Define las operaciones esenciales de publicaciÃ³n, descubrimiento, uniÃ³n, abandono y latido (heartbeat)
    /// desacoplando la lÃ³gica del lobby del mecanismo de almacenamiento concreto (simulado en memoria,
    /// archivo local compartido o backend REST/WebSocket).
    /// </summary>
    public interface IRoomDirectory
    {
        /// <summary>Crea una nueva sala pÃºblica o privada en el directorio.</summary>
        RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password);

        /// <summary>Registra la uniÃ³n de un cliente a la sala indicada.</summary>
        bool JoinRoom(string roomId, string password);

        /// <summary>Recupera la lista de salas disponibles y no iniciadas.</summary>
        IReadOnlyList<RoomDescriptor> GetOpenRooms();

        /// <summary>Notifica el abandono de un jugador de la sala.</summary>
        void LeaveRoom(string roomId);

        /// <summary>Elimina definitivamente la sala del directorio.</summary>
        void DeleteRoom(string roomId);

        /// <summary>Latido de presencia emitido por el anfitriÃ³n para renovar la vigencia y evitar limpieza por inactividad.</summary>
        void TouchRoom(string roomId);
    }
}