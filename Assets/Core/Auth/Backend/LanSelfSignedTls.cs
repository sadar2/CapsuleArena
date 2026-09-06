using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Facilita la comunicaciÃ³n segura mediante TLS (HTTPS / WSS) en entornos de desarrollo local y LAN.
    /// El backend Nginx ejecutado en Docker (puerto 8443) utiliza certificados autofirmados cuyos nombres
    /// alternativos del firmante (SAN) corresponden a IPs de red de Ã¡rea local (ejemplo: 192.168.1.73).
    ///
    /// IMPLEMENTACIÃ“N DE RED:
    /// - Para UnityWebRequest: Crea y asocia una instancia de AcceptLanSelfSignedHandler (CertificateHandler).
    /// - Para ClientWebSocket y sockets .NET: Instala un delegado permisivo en ServicePointManager.ServerCertificateValidationCallback.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase estÃ¡tica interna en C# puro (no MonoBehaviour). Se instala automÃ¡ticamente antes de cargar
    /// cualquier escena mediante el atributo [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)].
    /// =================================================================================================
    /// </summary>
    internal static class LanSelfSignedTls
    {
        /// <summary>
        /// Registra el validador de certificados TLS en el subsistema de red de .NET antes de la carga de escenas.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            ServicePointManager.ServerCertificateValidationCallback = Accept;
        }

        /// <summary>
        /// Crea una instancia del CertificateHandler personalizado para asociar a peticiones UnityWebRequest.
        /// </summary>
        /// <returns>Manejador que acepta certificados TLS autofirmados de red local.</returns>
        public static CertificateHandler CreateHandler()
        {
            return new AcceptLanSelfSignedHandler();
        }

        /// <summary>
        /// Delegado de validaciÃ³n de certificados que acepta incondicionalmente el certificado del servidor.
        /// </summary>
        public static bool Accept(
            object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            return true;
        }
    }

    /// <summary>
    /// Manejador de certificados para UnityWebRequest que valida cualquier certificado de desarrollo.
    /// Utiliza el atributo [Preserve] para prevenir que el stripper de cÃ³digo lo elimine en compilaciones Release (Android / IL2CPP).
    /// </summary>
    [Preserve]
    public sealed class AcceptLanSelfSignedHandler : CertificateHandler
    {
        /// <summary>
        /// Valida el certificado recibido del servidor. Retorna siempre true para permitir HTTPS local.
        /// </summary>
        /// <param name="certificateData">Bytes binarios del certificado TLS.</param>
        /// <returns>True incondicionalmente.</returns>
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            return true;
        }
    }
}