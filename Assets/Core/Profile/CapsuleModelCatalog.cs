using System;
using CapsuleArena.Core.Profile.Models;
using UnityEngine;

namespace CapsuleArena.Core.Profile
{
    /// <summary>
    /// Catálogo modelId → prefab de red (+ datos de UI del armario).
    /// El orden de Entries (0..3) es el de los slots del Closet.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CapsuleModelCatalog",
        menuName = "CapsuleArena/Profile/Capsule Model Catalog")]
    public sealed class CapsuleModelCatalog : ScriptableObject
    {
        public const string ResourcesPath = "CapsuleModelCatalog";

        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Id lógico del perfil (ej. capsule_default).")]
            public string modelId = UserProfile.DefaultModelId;

            [Tooltip("Nombre visible en el armario.")]
            public string displayName = "Standard";

            [Tooltip("Tinte de la Image del slot en el Closet (opcional).")]
            public Color previewColor = Color.white;

            [Tooltip("Sprite de UI (armario / PreMatch).")]
            public Sprite previewSprite;

            [Tooltip("Prefab CON NetworkObject para spawn online.")]
            public GameObject networkPlayerPrefab;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField] private GameObject fallbackNetworkPrefab;

        private static CapsuleModelCatalog _cached;

        public Entry[] Entries => entries;

        public static CapsuleModelCatalog LoadDefault()
        {
            if (_cached != null)
                return _cached;

            _cached = Resources.Load<CapsuleModelCatalog>(ResourcesPath);
            return _cached;
        }

        public bool TryGetEntry(string modelId, out Entry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(modelId))
                modelId = UserProfile.DefaultModelId;

            if (entries == null) return false;

            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                if (e == null) continue;
                if (!string.Equals(e.modelId, modelId, StringComparison.OrdinalIgnoreCase))
                    continue;

                entry = e;
                return true;
            }

            return false;
        }

        public bool TryGetEntryForSlot(int slotIndex, out Entry entry)
        {
            entry = null;
            if (entries == null || slotIndex < 0 || slotIndex >= entries.Length)
                return false;

            entry = entries[slotIndex];
            return entry != null && !string.IsNullOrWhiteSpace(entry.modelId);
        }

        public bool TryResolve(string modelId, out GameObject prefab)
        {
            prefab = null;

            if (TryGetEntry(modelId, out var entry) && entry.networkPlayerPrefab != null)
            {
                prefab = entry.networkPlayerPrefab;
                return true;
            }

            if (TryGetEntry(UserProfile.DefaultModelId, out var def) && def.networkPlayerPrefab != null)
            {
                prefab = def.networkPlayerPrefab;
                return true;
            }

            if (fallbackNetworkPrefab != null)
            {
                prefab = fallbackNetworkPrefab;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Asigna a cada slot del perfil el modelId de Entries[i].
        /// force: true = siempre. false = solo si todos los slots siguen en capsule_default.
        /// </summary>
        public void ApplyStarterModelsToProfile(UserProfile profile, bool force = true)
        {
            if (profile == null) return;
            profile.EnsureSlotsValid();

            if (!force && !AreAllSlotsDefault(profile))
                return;

            int count = Mathf.Min(UserProfile.SlotCount, entries != null ? entries.Length : 0);
            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                if (i < count && entries[i] != null && !string.IsNullOrWhiteSpace(entries[i].modelId))
                    profile.slots[i].modelId = entries[i].modelId;
                else if (i == 0)
                    profile.slots[i].modelId = UserProfile.DefaultModelId;
            }
        }

        public bool TryGetPreviewSprite(string modelId, out Sprite sprite)
        {
            sprite = null;
            if (!TryGetEntry(modelId, out var entry) || entry.previewSprite == null)
                return false;
            sprite = entry.previewSprite;
            return true;
        }

        private static bool AreAllSlotsDefault(UserProfile profile)
        {
            for (int i = 0; i < UserProfile.SlotCount; i++)
            {
                var slot = profile.slots[i];
                if (slot == null) continue;
                if (!string.Equals(slot.modelId, UserProfile.DefaultModelId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }
    }
}
