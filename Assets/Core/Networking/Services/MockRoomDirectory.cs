using System;
using System.Collections.Generic;
using System.Linq;
using CapsuleArena.Core.Networking.Models;

namespace CapsuleArena.Core.Networking.Services
{
    /// <summary>
    /// PROPÃ“SITO:
    /// ImplementaciÃ³n en memoria (Mock) de la interfaz <see cref="IRoomDirectory"/>.
    /// Almacena las salas en un diccionario local sin persistencia en disco ni conexiÃ³n a red,
    /// destinada a pruebas unitarias o desarrollo offline de las pantallas de interfaz grÃ¡fica.
    /// </summary>
    public sealed class MockRoomDirectory : IRoomDirectory
    {
        private readonly Dictionary<string, RoomDescriptor> _rooms = new();

        /// <summary>Instancia un nuevo descriptor de sala y lo almacena en el diccionario en memoria.</summary>
        public RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password)
        {
            var id = Guid.NewGuid().ToString();

            var room = new RoomDescriptor
            {
                roomId = id,
                matchName = matchName,
                mode = mode,
                maxPlayers = (int)mode,
                currentPlayers = 1,
                requiresPassword = !string.IsNullOrEmpty(password),
                inProgress = false
            };

            _rooms[id] = room;
            return room;
        }

        /// <summary>Comprueba aforo y estado de progreso en memoria e incrementa el contador de jugadores.</summary>
        public bool JoinRoom(string roomId, string password)
        {
            if (!_rooms.TryGetValue(roomId, out var room))
                return false;

            if (room.inProgress)
                return false;

            if (room.currentPlayers >= room.maxPlayers)
                return false;

            room.currentPlayers++;
            return true;
        }

        /// <summary>Filtra y devuelve las salas en memoria no iniciadas y con cupo libre.</summary>
        public IReadOnlyList<RoomDescriptor> GetOpenRooms()
        {
            return _rooms.Values
                .Where(r => !r.inProgress && r.currentPlayers < r.maxPlayers)
                .ToList();
        }

        /// <summary>Decrementa el contador de jugadores presentes en la sala en memoria.</summary>
        public void LeaveRoom(string roomId)
        {
            if (!_rooms.TryGetValue(roomId, out var room))
                return;

            room.currentPlayers = Math.Max(0, room.currentPlayers - 1);
        }

        /// <summary>Elimina la sala del diccionario en memoria.</summary>
        public void DeleteRoom(string roomId)
        {
            _rooms.Remove(roomId);
        }

        /// <summary>OperaciÃ³n no requerida en el mock en memoria (no existe limpieza por caducidad).</summary>
        public void TouchRoom(string roomId)
        {
            // In-memory mock: no stale cleanup needed.
        }
    }
}