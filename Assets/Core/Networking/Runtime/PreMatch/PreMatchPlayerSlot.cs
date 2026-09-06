using System;

namespace CapsuleArena.Core.Networking.Runtime.PreMatch
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Estructura de datos serializable que encapsula el estado de un jugador dentro del
    /// lobby previo a la partida (Staging / Sala Pre-partida).
    /// Almacena el identificador de cliente Netcode, el nombre pÃºblico visible, el identificador
    /// cosmÃ©tico de la cÃ¡psula elegida, el slot de personalizaciÃ³n y la bandera de ocupaciÃ³n.
    /// Se sincroniza desde el Host hacia todos los clientes conectados a travÃ©s de <see cref="OnlinePreMatchService"/>.
    ///
    /// DÃ“NDE SE COLOCA:
    /// Estructura de modelo serializable consumida por <see cref="OnlinePreMatchService"/>
    /// y los paneles de interfaz correspondientes (<c>PanelPreMatch</c>).
    /// </summary>
    [Serializable]
    public sealed class PreMatchPlayerSlot
    {
        /// <summary>Identificador clientId asignado por Unity Netcode (0 suele corresponder al anfitriÃ³n/Host).</summary>
        public ulong clientId;

        /// <summary>Nombre pÃºblico visible del jugador proveniente del perfil autenticado.</summary>
        public string displayName;

        /// <summary>Identificador del modelo cosmÃ©tico activo (ej. "capsule_default").</summary>
        public string modelId;

        /// <summary>Ãndice del slot cosmÃ©tico del vestuario (0..3).</summary>
        public int activeSlotIndex;

        /// <summary>Verdadero si el espacio de la sala estÃ¡ ocupado por un jugador conectado.</summary>
        public bool occupied;

        /// <summary>
        /// Crea una instancia vacÃ­a / desocupada de un slot de pre-partida.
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