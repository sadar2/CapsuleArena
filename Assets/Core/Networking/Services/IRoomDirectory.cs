using System.Collections.Generic;
using CapsuleArena.Core.Networking.Models;

namespace CapsuleArena.Core.Networking.Services
{
    public interface IRoomDirectory
    {
        RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password);
        bool JoinRoom(string roomId, string password);

        IReadOnlyList<RoomDescriptor> GetOpenRooms();

        void LeaveRoom(string roomId);
        void DeleteRoom(string roomId);

        /// <summary>Heartbeat del host: actualiza lastSeen para evitar CleanupStale.</summary>
        void TouchRoom(string roomId);
    }
}
