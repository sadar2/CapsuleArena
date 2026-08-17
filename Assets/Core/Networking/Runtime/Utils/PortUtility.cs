using System.Net;
using System.Net.Sockets;

namespace CapsuleArena.Core.Networking.Runtime.Utils
{
    public static class PortUtility
    {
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
        /// IP LAN que el host publica en el directorio (otros PCs de la red).
        /// 127.0.0.1 solo sirve en la misma máquina.
        /// </summary>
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
                // Se usa loopback si no hay LAN.
            }

            return "127.0.0.1";
        }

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