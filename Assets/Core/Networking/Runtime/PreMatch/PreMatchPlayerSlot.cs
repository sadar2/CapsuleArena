using System;

namespace CapsuleArena.Core.Networking.Runtime.PreMatch
{
    /// <summary>
    /// PROPÓSITO:
    /// Estructura de datos serializable que encapsula el estado de un jugador dentro del
    /// lobby previo a la partida (Staging / Sala Pre-partida).
    /// Almacena el identificador de cliente Netcode, el nombre público visible, el identificador
    /// cosmético de la cápsula elegida, el slot de personalización y la bandera de ocupación.
    /// Se sincroniza desde el Host hacia todos los clientes conectados a través de <see cref="OnlinePreMatchService"/>.
    ///
    /// DÓNDE SE COLOCA:
    /// Estructura de modelo serializable consumida por <see cref="OnlinePreMatchService"/>
    /// y los paneles de interfaz correspondientes (<c>PanelPreMatch</c>).
    /// </summary>
    [Serializable]
    public sealed class PreMatchPlayerSlot
    {
        /// <summary>Identificador clientId asignado por Unity Netcode (0 suele corresponder al anfitrión/Host).</summary>
        public ulong clientId;

        /// <summary>Nombre público visible del jugador proveniente del perfil autenticado.</summary>
        public string displayName;

        /// <summary>Identificador del modelo cosmético activo (ej. "capsule_default").</summary>
        public string modelId;

        /// <summary>Índice del slot cosmético del vestuario (0..3).</summary>
        public int activeSlotIndex;

        /// <summary>Verdadero si el espacio de la sala está ocupado por un jugador conectado.</summary>
        public bool occupied;

        /// <summary>
        /// Crea una instancia vacía / desocupada de un slot de pre-partida.
        /// </summary>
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