using System;
using System.Collections.Generic;
using System.Linq;
using CapsuleArena.Core.Networking.Models;

namespace CapsuleArena.Core.Networking.Services
{
    public sealed class MockRoomDirectory : IRoomDirectory
    {
        private readonly Dictionary<string, RoomDescriptor> _rooms = new();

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

        public IReadOnlyList<RoomDescriptor> GetOpenRooms()
        {
            return _rooms.Values
                .Where(r => !r.inProgress && r.currentPlayers < r.maxPlayers)
                .ToList();
        }

        public void LeaveRoom(string roomId)
        {
            if (!_rooms.TryGetValue(roomId, out var room))
                return;

            room.currentPlayers = Math.Max(0, room.currentPlayers - 1);
        }

        public void DeleteRoom(string roomId)
        {
            _rooms.Remove(roomId);
        }

        public void TouchRoom(string roomId)
        {
            // In-memory mock: no stale cleanup needed.
        }
    }
}
