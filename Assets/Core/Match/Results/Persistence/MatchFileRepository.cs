using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CapsuleArena.Core.Match.Results.Persistence
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Repositorio de persistencia local en disco con arquitectura offline-first.
    /// Almacena cada acta de partido (<see cref="MatchRecord"/>) en un archivo JSON individual
    /// dentro de la ruta segura de datos persistentes de la aplicaciÃ³n:
    /// <c>Application.persistentDataPath/matches/{matchId}.json</c>.
    /// Ofrece mÃ©todos para salvar, consultar por identificador y listar el historial ordenado
    /// por fecha de creaciÃ³n mÃ¡s reciente.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de servicio de persistencia. Instanciada por <see cref="Runtime.MatchEndCoordinator"/>
    /// y paneles de historial del menÃº principal.
    /// </summary>
    public sealed class MatchFileRepository : IMatchRepository
    {
        private const string FolderName = "matches";

        private static string MatchesDir
            => Path.Combine(Application.persistentDataPath, FolderName);

        /// <summary>
        /// Guarda el acta serializada en formato JSON formateado en su archivo correspondiente.
        /// </summary>
        /// <param name="record">Acta de partido a almacenar.</param>
        public void Save(MatchRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            EnsureDir();

            var path = GetPath(record.MatchId);
            var json = JsonUtility.ToJson(record, prettyPrint: true);

            File.WriteAllText(path, json);
        }

        /// <summary>
        /// Carga y deserializa el acta correspondiente al identificador solicitado si existe el archivo.
        /// </summary>
        /// <param name="matchId">Identificador GUID del partido.</param>
        /// <returns>Instancia deserializada de <see cref="MatchRecord"/> o null si no se encuentra.</returns>
        public MatchRecord Load(string matchId)
        {
            if (string.IsNullOrWhiteSpace(matchId)) return null;

            var path = GetPath(matchId);
            if (!File.Exists(path)) return null;

            var json = File.ReadAllText(path);
            return JsonUtility.FromJson<MatchRecord>(json);
        }

        /// <summary>
        /// Lee todos los archivos JSON del directorio de partidos, los ordena por fecha de modificaciÃ³n
        /// mÃ¡s reciente y retorna la lista de actas deserializadas hasta alcanzar el lÃ­mite indicado.
        /// </summary>
        /// <param name="limit">NÃºmero mÃ¡ximo de registros a recuperar.</param>
        public IReadOnlyList<MatchRecord> LoadAll(int limit = 100)
        {
            EnsureDir();

            var list = new List<MatchRecord>(Mathf.Max(0, limit));
            var files = Directory.GetFiles(MatchesDir, "*.json", SearchOption.TopDirectoryOnly);

            // Simple load-all; we sort later in UI/queries. For now, cap by limit.
            // If you want newest first, we can sort by File.GetLastWriteTimeUtc.
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));

            int count = 0;
            foreach (var f in files)
            {
                if (count >= limit) break;
                try
                {
                    var json = File.ReadAllText(f);
                    var rec = JsonUtility.FromJson<MatchRecord>(json);
                    if (rec != null)
                    {
                        list.Add(rec);
                        count++;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[MatchFileRepository] Failed to load {f}: {e.Message}");
                }
            }

            return list;
        }

        /// <summary>
        /// Garantiza que el subdirectorio de partidos exista en el almacenamiento persistente.
        /// </summary>
        private static void EnsureDir()
        {
            if (!Directory.Exists(MatchesDir))
                Directory.CreateDirectory(MatchesDir);
        }

        private static string GetPath(string matchId)
            => Path.Combine(MatchesDir, $"{matchId}.json");
    }
}