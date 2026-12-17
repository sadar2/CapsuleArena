using System;

namespace CapsuleArena.Core.Profile.Models
{
    /// <summary>
    /// PROPÓSITO:
    /// Representa los datos de una casilla individual del armario (closet) del jugador:
    /// - Cada usuario dispone de exactamente 4 casillas (índices 0..3).
    /// - El slot 0 es la cápsula estándar por defecto.
    /// - Almacena el identificador lógico (<see cref="modelId"/>), que es resuelto posteriormente
    ///   en su prefab 3D real mediante <see cref="CapsuleModelCatalog"/>.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase de datos serializable pura contenida en el array <see cref="UserProfile.slots"/>.
    /// </summary>
    [Serializable]
    public sealed class CapsuleSlotData
    {
        /// <summary>
        /// Índice posicional de la casilla en el armario (0, 1, 2 o 3).
        /// </summary>
        public int slotIndex;

        /// <summary>
        /// Identificador lógico del modelo visual de la cápsula (ej. "capsule_default", "capsule_red").
        /// </summary>
        public string modelId;

        /// <summary>
        /// Crea una casilla de armario con valores iniciales seguros.
        /// </summary>
        /// <param name="index">Índice del slot (0..3).</param>
        /// <param name="defaultModelId">Identificador del modelo por defecto.</param>
        public static CapsuleSlotData CreateDefault(int index, string defaultModelId)
        {
            return new CapsuleSlotData
            {
                slotIndex = index,
                modelId = string.IsNullOrWhiteSpace(defaultModelId)
                    ? UserProfile.DefaultModelId
                    : defaultModelId
            };
        }
    }
}