using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// El backend usa un certificado autofirmado (Nginx :8443) con SAN = IP LAN.
    /// UnityWebRequest lo acepta con CertificateHandler. ClientWebSocket en Windows
    /// a menudo ignora RemoteCertificateValidationCallback y rechaza wss si el host
    /// (IP pública) no coincide con el SAN del cert.
    /// </summary>
    internal static class LanSelfSignedTls
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            ServicePointManager.ServerCertificateValidationCallback = Accept;
        }

        public static CertificateHandler CreateHandler()
        {
            return new AcceptLanSelfSignedHandler();
        }

        public static bool Accept(
            object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            return true;
        }
    }

    [Preserve]
    public sealed class AcceptLanSelfSignedHandler : CertificateHandler
    {
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            return true;
        }
    }
}
