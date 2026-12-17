using System;

namespace CapsuleArena.Core.Profile.Models
{
    /// <summary>
    /// PROPÓSITO:
    /// Modelo de datos persistente del perfil de usuario (cuenta).
    /// Almacenado localmente en formato JSON bajo:
    /// <c>Application.persistentDataPath/profiles/{userId}.json</c>.
    /// Contiene:
    /// - Identidad de cuenta (<see cref="userId"/>).
    /// - Nombre público de jugador (<see cref="displayName"/>) único por cuenta.
    /// - Casilla activa del armario (<see cref="activeSlotIndex"/>).
    /// - Colección fija de 4 casillas cosméticas (<see cref="slots"/>).
    /// Provee métodos de auto-reparación y migración suave (<see cref="EnsureSlotsValid"/>).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase de datos serializable pura (DTO / POCO).
    /// </summary>
    [Serializable]
    public sealed class UserProfile
    {
        /// <summary>Número fijo de casillas del armario del jugador.</summary>
        public const int SlotCount = 4;

        /// <summary>Identificador del modelo por defecto ("capsule_default").</summary>
        public const string DefaultModelId = "capsule_default";

        /// <summary>Casilla activa por defecto (casilla 0 - Standard).</summary>
        public const int DefaultActiveSlotIndex = 0;

        /// <summary>
        /// Identificador único interno de la cuenta (obtenido de AuthSession o del backend).
        /// </summary>
        public string userId;

        /// <summary>
        /// Nombre público visible del jugador en salas, marcadores y partidas.
        /// </summary>
        public string displayName;

        /// <summary>
        /// Índice de la casilla del armario actualmente equipada (0..3).
        /// </summary>
        public int activeSlotIndex;

        /// <summary>
        /// Colección de las 4 casillas del armario del jugador.
        /// </summary>
        public CapsuleSlotData[] slots;

        /// <summary>
        /// Crea una nueva instancia de perfil con las 4 casillas pobladas con el modelo por defecto.
        /// </summary>
        /// <param name="userId">Identificador de cuenta.</param>
        /// <param name="displayName">Nombre público del jugador.</param>
        public static UserProfile CreateNew(string userId, string displayName)
        {
            var profile = new UserProfile
            {
                userId = userId ?? "",
                displayName = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim(),
                activeSlotIndex = DefaultActiveSlotIndex,
                slots = new CapsuleSlotData[SlotCount]
            };

            for (int i = 0; i < SlotCount; i++)
                profile.slots[i] = CapsuleSlotData.CreateDefault(i, DefaultModelId);

            return profile;
        }

        /// <summary>
        /// Retorna el identificador de modelo correspondiente a la casilla activa del armario.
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
        /// Repara estructuras corruptas o desactualizadas tras cargar el JSON desde disco.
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

            // Si el índice activo es raro -> forzamos Standard (0)
            if (activeSlotIndex < 0 || activeSlotIndex >= SlotCount)
                activeSlotIndex = DefaultActiveSlotIndex;
        }
    }
}