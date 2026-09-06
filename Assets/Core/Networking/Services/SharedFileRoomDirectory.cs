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
    /// PROPÃ“SITO:
    /// ImplementaciÃ³n de <see cref="IRoomDirectory"/> basada en un archivo JSON compartido en disco local.
    /// Permite el descubrimiento y sincronizaciÃ³n de salas entre mÃºltiples procesos de Unity que se ejecutan
    /// en la misma mÃ¡quina (Editor + Build ejecutable) o en entornos LAN compartidos sin requerir un backend centralizado.
    /// Incorpora limpieza automÃ¡tica de salas caducadas / huÃ©rfanas (Stale Rooms) mediante marcas de tiempo UTC.
    ///
    /// DÃ“NDE SE COLOCA:
    /// Clase de servicio instanciada por <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/>
    /// cuando se opera en modo LAN / Local Shared File.
    ///
    /// DEPENDENCIAS:
    /// - Archivo JSON persistente almacenado en <see cref="Application.persistentDataPath"/>.
    /// - <see cref="FileShare.ReadWrite"/>: Garantiza acceso concurrente entre instancias sin bloqueos de archivo.
    /// </summary>
    public sealed class SharedFileRoomDirectory : IRoomDirectory
    {
        private const string FileName = "capsule_arena_rooms.json";
        private static readonly TimeSpan StaleTimeout = TimeSpan.FromSeconds(30);

        private string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>
        /// Registro interno serializable de una sala con marcas de tiempo para limpieza por inactividad.
        /// </summary>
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

            // Ticks UTC para evaluaciÃ³n de caducidad
            public long lastSeenUtcTicks;
        }

        [Serializable]
        private sealed class RoomFile
        {
            public List<RoomRecord> rooms = new();
        }

        /// <summary>
        /// Registra una nueva sala con endpoint explÃ­cito en el archivo JSON.
        /// Elimina previamente cualquier sala fantasma que coincidiera en direcciÃ³n y puerto.
        /// </summary>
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

        /// <summary>
        /// Sobrecarga con direcciÃ³n loopback por defecto para pruebas locales.
        /// </summary>
        public RoomDescriptor CreateRoom(string matchName, OnlineQueueMode mode, string password)
        {
            return CreateRoom(matchName, mode, password, "127.0.0.1", 7777);
        }

        /// <summary>
        /// Registra la uniÃ³n a una sala persistida en el archivo y actualiza su contador y marca de tiempo.
        /// </summary>
        public bool JoinRoom(string roomId, string password)
        {
            var file = LoadFile();
            CleanupStale(file);

            var r = file.rooms.FirstOrDefault(x => x.roomId == roomId);
            if (r == null) return false;

            if (r.inProgress) return false;
            if (r.currentPlayers >= r.maxPlayers) return false;

            r.currentPlayers++;
            r.lastSeenUtcTicks = DateTime.UtcNow.Ticks;

            SaveFile(file);
            return true;
        }

        /// <summary>
        /// Lee el archivo compartido, purga salas inactivas y devuelve las salas activas disponibles.
        /// </summary>
        public IReadOnlyList<RoomDescriptor> GetOpenRooms()
        {
            Debug.Log($"[SharedFileRoomDirectory] GetOpenRooms -> FilePath={FilePath}");

            var file = LoadFile();
            int before = file.rooms.Count;
            CleanupStale(file);

            if (file.rooms.Count != before)
                SaveFile(file);

            return file.rooms
                .Where(r => !r.inProgress && r.currentPlayers < r.maxPlayers)
                .Select(ToDescriptor)
                .ToList();
        }

        /// <summary>
        /// Reduce el conteo de jugadores de la sala o la elimina por completo si queda vacÃ­a.
        /// </summary>
        public void LeaveRoom(string roomId)
        {
            var file = LoadFile();
            CleanupStale(file);

            var r = file.rooms.FirstOrDefault(x => x.roomId == roomId);
            if (r == null) return;

            r.currentPlayers = Mathf.Max(0, r.currentPlayers - 1);
            r.lastSeenUtcTicks = DateTime.UtcNow.Ticks;

            if (r.currentPlayers <= 0)
                file.rooms.RemoveAll(x => x.roomId == roomId);

            SaveFile(file);
        }

        /// <summary>
        /// Elimina explÃ­citamente una sala del archivo JSON.
        /// </summary>
        public void DeleteRoom(string roomId)
        {
            var file = LoadFile();
            CleanupStale(file);

            file.rooms.RemoveAll(r => r.roomId == roomId);
            SaveFile(file);
            Debug.Log($"[SharedFileRoomDirectory] DeleteRoom id={roomId}");
        }

        /// <summary>
        /// Renueva la marca de tiempo UTC de la sala para mantenerla viva frente a la purga de <see cref="CleanupStale"/>.
        /// </summary>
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

        // -------------------- Rutinas Internas de Persistencia --------------------

        /// <summary>
        /// Carga el archivo JSON en memoria con permisos compartidos de lectura y escritura.
        /// </summary>
        private RoomFile LoadFile()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    Debug.Log($"[SharedFileRoomDirectory] Load -> file NOT FOUND at {FilePath}");
                    return new RoomFile();
                }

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

        /// <summary>
        /// Guarda el contenido serializado en disco de manera atÃ³mica mediante un archivo temporal.
        /// </summary>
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

        /// <summary>
        /// Purga aquellas salas cuya Ãºltima seÃ±al de vida supere el lÃ­mite de tiempo <see cref="StaleTimeout"/>.
        /// </summary>
        private void CleanupStale(RoomFile file)
        {
            var now = DateTime.UtcNow;

            file.rooms.RemoveAll(r =>
            {
                if (r.lastSeenUtcTicks <= 0) return true;

                var last = new DateTime(r.lastSeenUtcTicks, DateTimeKind.Utc);
                return (now - last) > StaleTimeout;
            });
        }

        /// <summary>
        /// Convierte un registro interno de disco al DTO pÃºblico <see cref="RoomDescriptor"/>.
        /// </summary>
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
                address = string.IsNullOrWhiteSpace(r.address) ? "127.0.0.1" : r.address,
                port = r.port == 0 ? (ushort)7777 : r.port
            };
        }
    }
}