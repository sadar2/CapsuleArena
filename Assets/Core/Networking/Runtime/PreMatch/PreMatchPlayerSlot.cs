using System;

namespace CapsuleArena.Core.Networking.Runtime.PreMatch
{
    /// <summary>
    /// Datos de UN jugador en la sala pre-partida (staging).
    /// Se sincroniza del host hacia todos los clientes.
    /// </summary>
    [Serializable]
    public sealed class PreMatchPlayerSlot
    {
        /// <summary>Netcode clientId (0 = host normalmente).</summary>
        public ulong clientId;

        /// <summary>Nombre público (UserDataManager / AuthSession).</summary>
        public string displayName;

        /// <summary>modelId de la cápsula activa (ej. capsule_default).</summary>
        public string modelId;

        /// <summary>Índice de slot del armario (0..3). Informativo en Fase C.</summary>
        public int activeSlotIndex;

        /// <summary>True si este hueco tiene un jugador conectado.</summary>
        public bool occupied;

        public static PreMatchPlayerSlot Empty()
        {
            return new PreMatchPlayerSlot
            {
                clientId = 0,
                displayName = "",
                modelId = "",
                activeSlotIndex = 0,
                occupied = false
            };
        }
    }
}
