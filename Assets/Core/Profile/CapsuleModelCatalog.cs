using System;
using CapsuleArena.Core.Profile.Models;
using UnityEngine;

namespace CapsuleArena.Core.Profile
{
    /// <summary>
    /// PROPÃ“SITO:
    /// CatÃ¡logo centralizado de modelos de cÃ¡psula (ScriptableObject en Resources/CapsuleModelCatalog).
    /// Mapea el identificador lÃ³gico de cada cÃ¡psula (<c>modelId</c>) con su prefab de red (<see cref="Entry.networkPlayerPrefab"/>)
    /// equipado con <see cref="Unity.Netcode.NetworkObject"/> para el spawn online, y con los datos visuales
    /// del vestidor/armario (nombre visible, tinte de color y sprite de previsualizaciÃ³n).
    /// El orden posicional de las entradas (0..3) se corresponde directamente con las 4 casillas del armario del usuario.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Como asset de proyecto en `Assets/Resources/CapsuleModelCatalog.asset`.
    /// Se crea o edita desde el menÃº `CapsuleArena/Profile/Capsule Model Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Utilizado por <see cref="UserDataManager"/> para validar y poblar el armario del jugador.
    /// - Utilizado por <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline"/>
    ///   para resolver el prefab correcto a instanciar al conectar un cliente.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CapsuleModelCatalog",
        menuName = "CapsuleArena/Profile/Capsule Model Catalog")]
    public sealed class CapsuleModelCatalog : ScriptableObject
    {
        /// <summary>Ruta relativa dentro de la carpeta Resources.</summary>
        public const string ResourcesPath = "CapsuleModelCatalog";

        /// <summary>
        /// Entrada de configuraciÃ³n de una variante cosmÃ©tica de cÃ¡psula.
        /// </summary>
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Identificador lÃ³gico del modelo en el perfil (ej. capsule_default, capsule_red).")]
            public string modelId = UserProfile.DefaultModelId;

            [Tooltip("Nombre legible mostrado en la interfaz del vestidor/armario.")]
            public string displayName = "Standard";

            [Tooltip("Tinte de color de la imagen del slot en el armario (opcional).")]
            public Color previewColor = Color.white;

            [Tooltip("Sprite 2D de interfaz utilizado en el armario y en la sala de pre-partida.")]
            public Sprite previewSprite;

            [Tooltip("Prefab del jugador con NetworkObject para instanciaciÃ³n en multijugador online.")]
            public GameObject networkPlayerPrefab;
        }

        [Tooltip("Lista ordenada de variantes de cÃ¡psula. Los primeros 4 elementos corresponden a los 4 slots del Closet.")]
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [Tooltip("Prefab de jugador de red utilizado como respaldo si el modelId solicitado no posee prefab.")]
        [SerializeField] private GameObject fallbackNetworkPrefab;

        private static CapsuleModelCatalog _cached;

        /// <summary>Acceso a la colecciÃ³n completa de entradas del catÃ¡logo.</summary>
        public Entry[] Entries => entries;

        /// <summary>
        /// Carga y cachea la instancia del catÃ¡logo desde Resources/CapsuleModelCatalog.
        /// </summary>
        public static CapsuleModelCatalog LoadDefault()
        {
            if (_cached != null)
                return _cached;

            _cached = Resources.Load<CapsuleModelCatalog>(ResourcesPath);
            return _cached;
        }

        /// <summary>
        /// Intenta localizar la entrada que coincida con el identificador solicitado (insensible a mayÃºsculas).
        /// </summary>
        /// <param name="modelId">Identificador lÃ³gico de la cÃ¡psula.</param>
        /// <param name="entry">Entrada encontrada o null si no existe.</param>
        /// <returns>True si se encontrÃ³ una entrada vÃ¡lida; False en caso contrario.</returns>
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

        /// <summary>
        /// Obtiene la entrada correspondiente a una casilla especÃ­fica del armario por su Ã­ndice (0..3).
        /// </summary>
        public bool TryGetEntryForSlot(int slotIndex, out Entry entry)
        {
            entry = null;
            if (entries == null || slotIndex < 0 || slotIndex >= entries.Length)
                return false;

            entry = entries[slotIndex];
            return entry != null && !string.IsNullOrWhiteSpace(entry.modelId);
        }

        /// <summary>
        /// Resuelve el prefab con <see cref="Unity.Netcode.NetworkObject"/> que debe instanciarse para el <paramref name="modelId"/> dado.
        /// Si no existe entrada especÃ­fica, recurre al modelo por defecto o al <see cref="fallbackNetworkPrefab"/>.
        /// </summary>
        /// <param name="modelId">Identificador lÃ³gico de la cÃ¡psula.</param>
        /// <param name="prefab">Prefab resuelto para instanciar en red.</param>
        /// <returns>True si se resolviÃ³ un prefab vÃ¡lido; False en caso contrario.</returns>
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
        /// Asigna a cada slot del perfil del usuario el modelId registrado en Entries[i].
        /// </summary>
        /// <param name="profile">Perfil de usuario a actualizar.</param>
        /// <param name="force">True = sobreescribe siempre. False = solo si todos los slots permanecen con el modelo por defecto.</param>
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

        /// <summary>
        /// Obtiene el sprite 2D de previsualizaciÃ³n para el modelo indicado.
        /// </summary>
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