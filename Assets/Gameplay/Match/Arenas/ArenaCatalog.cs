using System;
using UnityEngine;

namespace Gameplay.Match.Arenas
{
    /// <summary>
    /// Entrada de datos individual de un escenario en el catálogo <see cref="ArenaCatalog"/>.
    /// Define identificador único, nombre legible para la interfaz, icono de previsualización
    /// y el prefab que contiene el tema visual y colisionadores de la arena.
    /// </summary>
    [Serializable]
    public sealed class ArenaCatalogEntry
    {
        [Tooltip("Identificador único de la arena (ej. 'chinese_castle', 'ruis', etc.).")]
        public string arenaId;
        [Tooltip("Nombre legible en la interfaz de selección de escenario.")]
        public string displayName;
        [Tooltip("Imagen de miniatura para botones de lobby y pantallas de carga.")]
        public Texture2D preview;
        [Tooltip("Prefab del tema de la arena que contiene la geometría, iluminación y props.")]
        public GameObject themePrefab;
        [Tooltip("Determina si esta arena está habilitada para ser seleccionada en partidas.")]
        public bool enabled = true;
    }

    /// <summary>
    /// PROPÓSITO:
    /// ScriptableObject catálogo centralizado de arenas jugables del proyecto (ubicado en Resources/ArenaCatalog).
    /// Permite resolver dinámicamente prefabs visuales, nombres y miniaturas para la escena de juego única
    /// multijugador ("SceneOnlineMatch") y partidas locales a partir del parámetro <c>arenaId</c>.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Como asset de proyecto en la carpeta `Assets/Resources/ArenaCatalog.asset`.
    /// Se crea o edita desde el menú `CapsuleArena/Arenas/Arena Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Consumido por <see cref="ArenaThemeRuntime"/> para instanciar el estadio correcto.
    /// - Consumido por el panel de pre-partida y lobby para renderizar carruseles de selección y vistas previas.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaCatalog", menuName = "CapsuleArena/Arenas/Arena Catalog")]
    public sealed class ArenaCatalog : ScriptableObject
    {
        /// <summary>
        /// Identificador de arena utilizado por defecto en caso de valor nulo o no encontrado.
        /// </summary>
        public const string DefaultArenaId = "chinese_castle";

        [Tooltip("Lista de todas las arenas configuradas en el proyecto.")]
        public ArenaCatalogEntry[] entries;

        /// <summary>
        /// Carga síncronamente la instancia del catálogo desde la carpeta Resources.
        /// </summary>
        /// <returns>Instancia de <see cref="ArenaCatalog"/> o null si no se encuentra en Resources.</returns>
        public static ArenaCatalog Load()
        {
            return Resources.Load<ArenaCatalog>("ArenaCatalog");
        }

        /// <summary>
        /// Intenta obtener la entrada correspondiente al identificador solicitado (búsqueda sin distinción de mayúsculas).
        /// </summary>
        /// <param name="arenaId">Identificador único de la arena.</param>
        /// <param name="entry">Entrada encontrada o null si no existe o está deshabilitada.</param>
        /// <returns>True si se encontró una entrada habilitada; False en caso contrario.</returns>
        public bool TryGet(string arenaId, out ArenaCatalogEntry entry)
        {
            entry = null;
            if (entries == null || entries.Length == 0)
                return false;

            if (string.IsNullOrWhiteSpace(arenaId))
                arenaId = DefaultArenaId;

            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                if (e == null || !e.enabled)
                    continue;
                if (string.Equals(e.arenaId, arenaId, StringComparison.OrdinalIgnoreCase))
                {
                    entry = e;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Retorna la entrada de la arena solicitada; si no existe o está inactiva, retorna la arena por defecto,
        /// o en su defecto la primera arena habilitada del catálogo.
        /// </summary>
        /// <param name="arenaId">Identificador único de la arena buscada.</param>
        /// <returns>Instancia de <see cref="ArenaCatalogEntry"/> válida o null si el catálogo está vacío.</returns>
        public ArenaCatalogEntry GetOrDefault(string arenaId)
        {
            if (TryGet(arenaId, out var entry))
                return entry;
            if (TryGet(DefaultArenaId, out entry))
                return entry;
            if (entries != null)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i] != null && entries[i].enabled)
                        return entries[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Obtiene la textura de vista previa asociada al identificador de arena indicado.
        /// </summary>
        public Texture2D GetPreview(string arenaId)
        {
            var e = GetOrDefault(arenaId);
            return e != null ? e.preview : null;
        }

        /// <summary>
        /// Obtiene la textura de vista previa según el índice posicional en la lista de entradas.
        /// </summary>
        public Texture2D GetPreviewByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
                return null;
            return entries[index] != null ? entries[index].preview : null;
        }

        /// <summary>
        /// Obtiene el identificador de arena según el índice posicional en la lista de entradas.
        /// </summary>
        public string GetArenaIdByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
                return DefaultArenaId;

            var e = entries[index];
            if (e == null || string.IsNullOrWhiteSpace(e.arenaId))
                return DefaultArenaId;

            return e.arenaId;
        }

        /// <summary>
        /// Retorna el índice máximo disponible en la colección de entradas.
        /// </summary>
        public int MaxEnabledIndex
        {
            get
            {
                if (entries == null || entries.Length == 0)
                    return 0;
                return entries.Length - 1;
            }
        }
    }
}