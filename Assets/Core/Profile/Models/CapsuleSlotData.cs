using System;

namespace CapsuleArena.Core.Profile.Models
{
    /// <summary>
    /// Datos de UN slot del armario (closet) del jugador.
    ///
    /// IMPORTANTE (diseño Fase A):
    /// - Cada cuenta tiene exactamente 4 slots (índices 0..3).
    /// - El slot 0 es siempre el "Standard" por defecto.
    /// - El nombre visible del jugador (displayName) NO vive aquí:
    ///   es único por CUENTA y se guarda en <see cref="UserProfile"/>.
    /// - Hoy todas las cápsulas usan el mismo modelId ("capsule_default").
    ///   Más adelante podrás cambiar modelId por slot (otros modelos, premium, etc.).
    /// </summary>
    [Serializable]
    public sealed class CapsuleSlotData
    {
        /// <summary>
        /// Índice del slot dentro del armario (0, 1, 2 o 3).
        /// El 0 es el estándar obligatorio.
        /// </summary>
        public int slotIndex;

        /// <summary>
        /// Identificador lógico del modelo visual de la cápsula.
        /// NO es una referencia directa a un prefab de Unity.
        ///
        /// Ejemplo actual: "capsule_default"
        /// Ejemplo futuro:  "capsule_heavy", "capsule_neon", etc.
        ///
        /// Un catálogo (ScriptableObject) resolverá modelId → prefab más adelante.
        /// </summary>
        public string modelId;

        /// <summary>
        /// Crea un slot con valores seguros por defecto.
        /// </summary>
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
