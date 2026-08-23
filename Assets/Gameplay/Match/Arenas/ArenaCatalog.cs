using System;
using UnityEngine;

namespace Gameplay.Match.Arenas
{
    [Serializable]
    public sealed class ArenaCatalogEntry
    {
        public string arenaId;
        public string displayName;
        public Texture2D preview;
        public GameObject themePrefab;
        public bool enabled = true;
    }

    /// <summary>
    /// Catálogo de escenarios (Resources/ArenaCatalog).
    /// Una escena online (SceneOnlineMatch); el tema visual se instancia por arenaId.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaCatalog", menuName = "CapsuleArena/Arenas/Arena Catalog")]
    public sealed class ArenaCatalog : ScriptableObject
    {
        public const string DefaultArenaId = "chinese_castle";

        public ArenaCatalogEntry[] entries;

        public static ArenaCatalog Load()
        {
            return Resources.Load<ArenaCatalog>("ArenaCatalog");
        }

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

        public Texture2D GetPreview(string arenaId)
        {
            var e = GetOrDefault(arenaId);
            return e != null ? e.preview : null;
        }

        public Texture2D GetPreviewByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
                return null;
            return entries[index] != null ? entries[index].preview : null;
        }

        public string GetArenaIdByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
                return DefaultArenaId;

            var e = entries[index];
            if (e == null || string.IsNullOrWhiteSpace(e.arenaId))
                return DefaultArenaId;

            return e.arenaId;
        }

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
