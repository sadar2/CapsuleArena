using System.Collections.Generic;

namespace CapsuleArena.Core.Match.Results.Persistence
{
    /// <summary>
    /// PROPÓSITO:
    /// Interfaz de contrato para repositorios de almacenamiento y consulta de actas de partidos (<see cref="MatchRecord"/>).
    /// Permite desacoplar el origen de persistencia (archivos JSON locales, base de datos SQLite o APIs remotas).
    /// </summary>
    public interface IMatchRepository
    {
        /// <summary>Guarda o actualiza un acta de partido.</summary>
        void Save(MatchRecord record);

        /// <summary>Carga un acta específica a partir de su identificador único.</summary>
        MatchRecord Load(string matchId);

        /// <summary>Carga todas las actas registradas hasta el límite especificado.</summary>
        IReadOnlyList<MatchRecord> LoadAll(int limit = 100);
    }
}