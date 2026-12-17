using System.Net;
using System.Net.Sockets;

namespace CapsuleArena.Core.Networking.Runtime.Utils
{
    /// <summary>
    /// PROPÓSITO:
    /// Biblioteca de utilidades de red de bajo nivel para descubrimiento de puertos libres y resolución de dirección IP LAN.
    /// Resuelve puertos UDP disponibles para evitar conflictos de escucha cuando se ejecutan múltiples clientes o hosts
    /// en la misma máquina o red de área local.
    ///
    /// DÓNDE SE COLOCA:
    /// Clase estática utilitaria. Utilizada por <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/>
    /// y <see cref="CapsuleArena.Core.Networking.Session.NetworkSessionManager"/>.
    /// </summary>
    public static class PortUtility
    {
        /// <summary>
        /// Intenta encontrar un puerto UDP libre a partir de un puerto base determinado mediante intentos sucesivos.
        /// </summary>
        /// <param name="startPort">Puerto inicial de sondeo (ej. 7777).</param>
        /// <param name="tries">Número máximo de puertos consecutivos a evaluar.</param>
        /// <param name="port">Puerto libre descubierto asignable al transporte de red.</param>
        /// <returns>Verdadero si se localizó un puerto disponible con éxito.</returns>
        public static bool TryFindFreeUdpPort(int startPort, int tries, out ushort port)
        {
            for (int p = startPort; p < startPort + tries; p++)
            {
                if (CanBindUdp(p))
                {
                    port = (ushort)p;
                    return true;
                }
            }

            port = 0;
            return false;
        }

        /// <summary>
        /// Obtiene la dirección IPv4 asignada a la tarjeta de red local (LAN) para anunciarla en el directorio de salas.
        /// Evita la dirección de bucle local (127.0.0.1) y direcciones APIPA de enlace local (169.254.x.x).
        /// </summary>
        /// <returns>Dirección IP de red local válida o "127.0.0.1" si no hay conexión externa.</returns>
        public static string GetAdvertisedLanAddress()
        {
            try
            {
                var entry = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in entry.AddressList)
                {
                    if (ip.AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    if (IPAddress.IsLoopback(ip))
                        continue;

                    string text = ip.ToString();
                    if (text.StartsWith("169.254."))
                        continue;

                    return text;
                }
            }
            catch
            {
                // Se usa loopback si no hay LAN disponible.
            }

            return "127.0.0.1";
        }

        /// <summary>
        /// Comprueba si es posible realizar un bind sobre un puerto UDP en la interfaz de bucle local.
        /// </summary>
        private static bool CanBindUdp(int port)
        {
            try
            {
                using var udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.Bind(new IPEndPoint(IPAddress.Loopback, port));
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }
    }
}