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