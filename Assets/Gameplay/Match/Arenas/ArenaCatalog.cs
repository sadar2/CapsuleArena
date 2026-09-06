using System;
using UnityEngine;

namespace Gameplay.Match.Arenas
{
    /// <summary>
    /// Entrada de datos individual de un escenario en el catÃ¡logo <see cref="ArenaCatalog"/>.
    /// Define identificador Ãºnico, nombre legible para la interfaz, icono de previsualizaciÃ³n
    /// y el prefab que contiene el tema visual y colisionadores de la arena.
    /// </summary>
    [Serializable]
    public sealed class ArenaCatalogEntry
    {
        [Tooltip("Identificador Ãºnico de la arena (ej. 'chinese_castle', 'ruis', etc.).")]
        public string arenaId;
        [Tooltip("Nombre legible en la interfaz de selecciÃ³n de escenario.")]
        public string displayName;
        [Tooltip("Imagen de miniatura para botones de lobby y pantallas de carga.")]
        public Texture2D preview;
        [Tooltip("Prefab del tema de la arena que contiene la geometrÃ­a, iluminaciÃ³n y props.")]
        public GameObject themePrefab;
        [Tooltip("Determina si esta arena estÃ¡ habilitada para ser seleccionada en partidas.")]
        public bool enabled = true;
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// ScriptableObject catÃ¡logo centralizado de arenas jugables del proyecto (ubicado en Resources/ArenaCatalog).
    /// Permite resolver dinÃ¡micamente prefabs visuales, nombres y miniaturas para la escena de juego Ãºnica
    /// multijugador ("SceneOnlineMatch") y partidas locales a partir del parÃ¡metro <c>arenaId</c>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Como asset de proyecto en la carpeta `Assets/Resources/ArenaCatalog.asset`.
    /// Se crea o edita desde el menÃº `CapsuleArena/Arenas/Arena Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Consumido por <see cref="ArenaThemeRuntime"/> para instanciar el estadio correcto.
    /// - Consumido por el panel de pre-partida y lobby para renderizar carruseles de selecciÃ³n y vistas previas.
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
        /// Carga sÃ­ncronamente la instancia del catÃ¡logo desde la carpeta Resources.
        /// </summary>
        /// <returns>Instancia de <see cref="ArenaCatalog"/> o null si no se encuentra en Resources.</returns>
        public static ArenaCatalog Load()
        {
            return Resources.Load<ArenaCatalog>("ArenaCatalog");
        }

        /// <summary>
        /// Intenta obtener la entrada correspondiente al identificador solicitado (bÃºsqueda sin distinciÃ³n de mayÃºsculas).
        /// </summary>
        /// <param name="arenaId">Identificador Ãºnico de la arena.</param>
        /// <param name="entry">Entrada encontrada o null si no existe o estÃ¡ deshabilitada.</param>
        /// <returns>True si se encontrÃ³ una entrada habilitada; False en caso contrario.</returns>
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
        /// Retorna la entrada de la arena solicitada; si no existe o estÃ¡ inactiva, retorna la arena por defecto,
        /// o en su defecto la primera arena habilitada del catÃ¡logo.
        /// </summary>
        /// <param name="arenaId">Identificador Ãºnico de la arena buscada.</param>
        /// <returns>Instancia de <see cref="ArenaCatalogEntry"/> vÃ¡lida o null si el catÃ¡logo estÃ¡ vacÃ­o.</returns>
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
        /// Obtiene la textura de vista previa segÃºn el Ã­ndice posicional en la lista de entradas.
        /// </summary>
        public Texture2D GetPreviewByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
                return null;
            return entries[index] != null ? entries[index].preview : null;
        }

        /// <summary>
        /// Obtiene el identificador de arena segÃºn el Ã­ndice posicional en la lista de entradas.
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
        /// Retorna el Ã­ndice mÃ¡ximo disponible en la colecciÃ³n de entradas.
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