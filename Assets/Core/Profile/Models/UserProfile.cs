using System;

namespace CapsuleArena.Core.Profile.Models
{
    /// <summary>
    /// Perfil persistente de un usuario (cuenta).
    ///
    /// Se guarda en JSON local, uno por userId:
    ///   Application.persistentDataPath/profiles/{userId}.json
    ///
    /// Contiene:
    /// - Identidad de cuenta (userId)
    /// - displayName único (chats, marcadores, sala de espera, etc.)
    /// - Qué cápsula del armario está activa (activeSlotIndex)
    /// - Los 4 slots del armario (modelos visuales)
    ///
    /// ESCABILIDAD:
    /// - Más adelante puedes añadir unlockedModelIds[], cosmetics, premium, etc.
    ///   sin romper la idea de "1 perfil por cuenta".
    /// </summary>
    [Serializable]
    public sealed class UserProfile
    {
        /// <summary>Número fijo de slots del armario en Fase A/B.</summary>
        public const int SlotCount = 4;

        /// <summary>ModelId por defecto para las 4 cápsulas al crear el perfil.</summary>
        public const string DefaultModelId = "capsule_default";

        /// <summary>Slot activo si el jugador no elige nada (siempre el Standard).</summary>
        public const int DefaultActiveSlotIndex = 0;

        /// <summary>
        /// ID interno único de la cuenta (viene de AuthSession).
        /// Ejemplo actual: "mock_123456789"
        /// </summary>
        public string userId;

        /// <summary>
        /// Nombre público del jugador.
        /// - Es ÚNICO por cuenta (no por cápsula).
        /// - Se usa en chat, paneles de puntos, sala pre-partida, etc.
        /// - Todas las cápsulas del armario usan ESTE mismo displayName.
        /// </summary>
        public string displayName;

        /// <summary>
        /// Índice del slot activo (0..3).
        /// Si es inválido, UserDataManager forzará el DefaultActiveSlotIndex (0).
        /// </summary>
        public int activeSlotIndex;

        /// <summary>
        /// Los 4 slots del armario.
        /// JsonUtility serializa bien arrays de clases [Serializable].
        /// </summary>
        public CapsuleSlotData[] slots;

        /// <summary>
        /// Crea un perfil nuevo con valores seguros:
        /// - 4 slots iguales (capsule_default)
        /// - slot activo = 0 (Standard)
        /// - displayName = el que se pase (normalmente el del login)
        /// </summary>
        public static UserProfile CreateNew(string userId, string displayName)
        {
            var profile = new UserProfile
            {
                userId = userId ?? "", //si userId tiene un valor, se usa, si no, se usa una cadena vacía
                displayName = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim(),
                activeSlotIndex = DefaultActiveSlotIndex,
                slots = new CapsuleSlotData[SlotCount]
            };

            for (int i = 0; i < SlotCount; i++) //se crea un array de 4 slots iguales (capsule_default)
                profile.slots[i] = CapsuleSlotData.CreateDefault(i, DefaultModelId);

            return profile;
        }

        /// <summary>
        /// Devuelve el modelId del slot activo (o el default si algo está mal).
        /// </summary>
        public string GetActiveModelId()
        {
            EnsureSlotsValid();

            int idx = activeSlotIndex;
            if (idx < 0 || idx >= SlotCount)
                idx = DefaultActiveSlotIndex;

            var slot = slots[idx];
            if (slot == null || string.IsNullOrWhiteSpace(slot.modelId))
                return DefaultModelId;

            return slot.modelId;
        }

        /// <summary>
        /// Repara datos corruptos o antiguos (migración suave).
        /// Llamar siempre tras cargar desde disco.
        /// </summary>
        public void EnsureSlotsValid()
        {
            if (slots == null || slots.Length != SlotCount)
            {
                var rebuilt = new CapsuleSlotData[SlotCount];
                for (int i = 0; i < SlotCount; i++)
                {
                    // Conserva lo que se pueda del array antiguo
                    if (slots != null && i < slots.Length && slots[i] != null)
                        rebuilt[i] = slots[i];
                    else
                        rebuilt[i] = CapsuleSlotData.CreateDefault(i, DefaultModelId);

                    rebuilt[i].slotIndex = i;
                    if (string.IsNullOrWhiteSpace(rebuilt[i].modelId))
                        rebuilt[i].modelId = DefaultModelId;
                }
                slots = rebuilt;
            }

            // Si el índice activo es raro → forzamos Standard (0)
            if (activeSlotIndex < 0 || activeSlotIndex >= SlotCount)
                activeSlotIndex = DefaultActiveSlotIndex;
        }
    }
}
