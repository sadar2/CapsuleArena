using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CapsuleArena.Core.Networking.Models;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Services
{
    /// <summary>
    /// Mock "compartido" entre procesos usando un JSON en Application.persistentDataPath.
    /// Permite que Editor/Builds vean la misma lista de salas en el MISMO PC.
    /// No es seguro ni válido para producción; es un stub para Fase 7.3.
    /// </summary>
    public sealed class SharedFileRoomDirectory : IRoomDirectory
    {
        private const string FileName = "capsulearena_rooms_mock.json";

        // Si una sala no se "toca" en este tiempo, se considera stale y se limpia.
        // Fase 7.5: 60 s sin heartbeat del host.
        private static readonly TimeSpan StaleTimeout = TimeSpan.FromSeconds(60);

        private string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [Serializable]
        private sealed class RoomRecord
        {
            public string roomId;
            public string matchName;
            public OnlineQueueMode mode;
            public bool requiresPassword;
            public int maxPlayers;
            public int currentPlayers;
            public bool inProgress;
            public string address;
            public ushort port;

            // ticks UTC para limpieza
            public long lastSeenUtcTicks;
        }

        [Serializable]
        private sealed class RoomFile
        {
            public List<RoomRecord> rooms = new();
        }

        public RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password, string address, ushort port)
        {
            Debug.Log($"[SharedFileRoomDirectory] CreateRoom -> writing to {FilePath}");

            var nowTicks = DateTime.UtcNow.Ticks;

            var record = new RoomRecord
            {
                roomId = Guid.NewGuid().ToString("N"),
                matchName = matchName,
                mode = mode,
                maxPlayers = (int)mode,
                currentPlayers = 1,
                requiresPassword = !string.IsNullOrEmpty(password),
                inProgress = false,
                lastSeenUtcTicks = nowTicks,

                // ✅ nuevo
                address = address,
                port = port
            };

            var file = LoadFile();
            CleanupStale(file);

            // Evita salas fantasma en el mismo address:port (host anterior colgado / reinicio)
            int removed = file.rooms.RemoveAll(r =>
                string.Equals(r.address ?? "127.0.0.1", address ?? "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                && r.port == port);

            if (removed > 0)
                Debug.Log($"[SharedFileRoomDirectory] Removed {removed} ghost room(s) on {address}:{port}");

            file.rooms.Add(record);
            SaveFile(file);

            return ToDescriptor(record);
        }

        public RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password)
        {
            return CreateRoom(matchName, mode, password, "127.0.0.1", 7777);
        }

        public bool JoinRoom(string roomId, string password)
        {
            var file = LoadFile();
            CleanupStale(file);

            var r = file.rooms.FirstOrDefault(x => x.roomId == roomId);
            if (r == null) return false;

            if (r.inProgress) return false;
            if (r.currentPlayers >= r.maxPlayers) return false;

            // OJO: password real se valida en Netcode approval.
            // Aquí solo usamos requiresPassword como “bandera UI”.
            r.currentPlayers++;
            r.lastSeenUtcTicks = DateTime.UtcNow.Ticks;

            SaveFile(file);
            return true;
        }

        public IReadOnlyList<RoomDescriptor> GetOpenRooms()
        {
            Debug.Log($"[SharedFileRoomDirectory] GetOpenRooms -> FilePath={FilePath}");

            var file = LoadFile();
            int before = file.rooms.Count;
            CleanupStale(file);

            // Persistir limpieza para que Editor y Build vean la misma lista limpia
            if (file.rooms.Count != before)
                SaveFile(file);

            return file.rooms
                .Where(r => !r.inProgress && r.currentPlayers < r.maxPlayers)
                .Select(ToDescriptor)
                .ToList();
        }

        public void LeaveRoom(string roomId)
        {
            var file = LoadFile();
            CleanupStale(file);

            var r = file.rooms.FirstOrDefault(x => x.roomId == roomId);
            if (r == null) return;

            r.currentPlayers = Mathf.Max(0, r.currentPlayers - 1);
            r.lastSeenUtcTicks = DateTime.UtcNow.Ticks;

            // Si se queda vacía, la eliminamos para no ensuciar.
            if (r.currentPlayers <= 0)
                file.rooms.RemoveAll(x => x.roomId == roomId);

            SaveFile(file);
        }

        public void DeleteRoom(string roomId)
        {
            var file = LoadFile();
            CleanupStale(file);

            file.rooms.RemoveAll(r => r.roomId == roomId);
            SaveFile(file);
            Debug.Log($"[SharedFileRoomDirectory] DeleteRoom id={roomId}");
        }

        public void TouchRoom(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
                return;

            var file = LoadFile();
            var r = file.rooms.FirstOrDefault(x => x.roomId == roomId);
            if (r == null) return;

            r.lastSeenUtcTicks = DateTime.UtcNow.Ticks;
            SaveFile(file, quiet: true);
        }

        // -------------------- Internals --------------------

        private RoomFile LoadFile()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    Debug.Log($"[SharedFileRoomDirectory] Load -> file NOT FOUND at {FilePath}");
                    return new RoomFile();
                }

                // Leer con FileShare.ReadWrite para evitar locks molestos entre procesos
                using var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs, Encoding.UTF8);
                var json = sr.ReadToEnd();

                if (string.IsNullOrWhiteSpace(json))
                    return new RoomFile();

                var data = JsonUtility.FromJson<RoomFile>(json);
                return data ?? new RoomFile();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SharedFileRoomDirectory] Load failed: {ex.Message}");
                return new RoomFile();
            }
        }

        private void SaveFile(RoomFile file, bool quiet = false)
        {
            try
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonUtility.ToJson(file, true);

                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);

                if (File.Exists(FilePath))
                    File.Replace(tmp, FilePath, null);
                else
                    File.Move(tmp, FilePath);

                if (!quiet)
                    Debug.Log($"[SharedFileRoomDirectory] Save OK -> {FilePath} (rooms={file.rooms.Count})");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SharedFileRoomDirectory] Save failed: {ex.Message}");
            }
        }

        private void CleanupStale(RoomFile file)
        {
            var now = DateTime.UtcNow;

            file.rooms.RemoveAll(r =>
            {
                // Si por un bug antiguo viene 0, considérala stale
                if (r.lastSeenUtcTicks <= 0) return true;

                var last = new DateTime(r.lastSeenUtcTicks, DateTimeKind.Utc);
                return (now - last) > StaleTimeout;
            });
        }

        private static RoomDescriptor ToDescriptor(RoomRecord r)
        {
            return new RoomDescriptor
            {
                roomId = r.roomId,
                matchName = r.matchName,
                mode = r.mode,
                requiresPassword = r.requiresPassword,
                maxPlayers = r.maxPlayers,
                currentPlayers = r.currentPlayers,
                inProgress = r.inProgress,

                // ✅ nuevo
                address = string.IsNullOrWhiteSpace(r.address) ? "127.0.0.1" : r.address,
                port = r.port == 0 ? (ushort)7777 : r.port
            };
        }
    }
}