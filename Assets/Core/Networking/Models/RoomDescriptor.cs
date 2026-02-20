using System;

namespace CapsuleArena.Core.Networking.Models
{
    public enum OnlineQueueMode
    {
        OneVsOne = 2,
        TwoVsTwo = 4
    }

    [Serializable]
    public sealed class RoomDescriptor
    {
        public string roomId;
        public string matchName;
        public OnlineQueueMode mode;
        public bool requiresPassword;
        public int maxPlayers;
        public int currentPlayers;
        public bool inProgress;

        public string address = "127.0.0.1";
        public ushort port = 7777;

        public override string ToString()
        {
            return $"{matchName} ({currentPlayers}/{maxPlayers}) {(requiresPassword ? "[PW]" : "")}";
        }
    }
}