using System;
using System.Collections.Generic;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Valida mediante fijación de certificado (SHA-256 pinning) las conexiones HTTPS y WSS dirigidas
    /// exclusivamente al backend CapsuleArena-Server que emplea un certificado autofirmado (SEG-02).
    ///
    /// IMPLEMENTACIÓN DE SEGURIDAD:
    /// - No instala ningún callback global en ServicePointManager para no interferir con
    ///   Unity Authentication, Relay ni otros servicios externos.
    /// - Carga las huellas SHA-256 autorizadas desde Resources/BackendTlsPin.txt (sin modificar
    ///   BackendConfig.asset ni codificar direcciones IP en C#).
    /// - Comprueba vigencia temporal (NotBefore / NotAfter en UTC) y compara el hash en tiempo constante.
    /// - Política fail-closed: si falta la huella, no coincide o el certificado está caducado, rechaza la conexión.
    /// =================================================================================================
    /// </summary>
    internal static class LanSelfSignedTls
    {
        private const string PinResourcePath = "BackendTlsPin";
        private static readonly object PinLock = new object();
        private static List<byte[]> _cachedPins;

        /// <summary>
        /// Precarga las huellas SHA-256 en el hilo principal antes de cargar escenas,
        /// ya que ClientWebSocket ejecuta su callback TLS en un hilo secundario.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void PreloadPins()
        {
            GetAuthorizedPins();
        }

        /// <summary>
        /// Crea una instancia del CertificateHandler con pinning SHA-256 para peticiones UnityWebRequest del backend.
        /// </summary>
        public static CertificateHandler CreateHandler()
        {
            return new AcceptLanSelfSignedHandler();
        }

        /// <summary>
        /// Valida el certificado del servidor en conexiones ClientWebSocket (WSS) del backend.
        /// Exige exactamente la misma validación de vigencia y huella SHA-256 autorizada que HTTPS.
        /// </summary>
        public static bool Accept(
            object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            if (certificate == null)
            {
                AuthTrace.Warn("TLS WSS rechazado: certificado nulo.");
                return false;
            }

            try
            {
                return ValidatePinnedCertificate(certificate.GetRawCertData());
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("TLS WSS rechazado por error al validar certificado: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Comprueba que los bytes DER del certificado estén vigentes y coincidan en SHA-256
        /// con alguna de las huellas autorizadas en Resources/BackendTlsPin.txt.
        /// </summary>
        internal static bool ValidatePinnedCertificate(byte[] certificateData)
        {
            if (certificateData == null || certificateData.Length == 0)
            {
                AuthTrace.Warn("TLS rechazado: datos de certificado vacíos.");
                return false;
            }

            List<byte[]> pins = GetAuthorizedPins();
            if (pins.Count == 0)
            {
                AuthTrace.Warn($"TLS rechazado: no hay huellas SHA-256 válidas en Resources/{PinResourcePath}.txt.");
                return false;
            }

            try
            {
                byte[] actualHash;
                using (var cert = new X509Certificate2(certificateData))
                {
                    DateTime nowUtc = DateTime.UtcNow;
                    if (nowUtc < cert.NotBefore.ToUniversalTime() || nowUtc > cert.NotAfter.ToUniversalTime())
                    {
                        AuthTrace.Warn("TLS rechazado: certificado fuera de su periodo de validez.");
                        return false;
                    }

                    using (var sha256 = SHA256.Create())
                    {
                        actualHash = sha256.ComputeHash(cert.RawData);
                    }
                }

                for (int i = 0; i < pins.Count; i++)
                {
                    if (FixedTimeEquals(actualHash, pins[i]))
                        return true;
                }

                AuthTrace.Warn("TLS rechazado: la huella SHA-256 del certificado no está autorizada.");
                return false;
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("TLS rechazado por error al analizar certificado: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Limpia la caché en memoria de huellas autorizadas.
        /// </summary>
        internal static void ClearPinCache()
        {
            lock (PinLock)
            {
                _cachedPins = null;
            }
        }

        private static List<byte[]> GetAuthorizedPins()
        {
            lock (PinLock)
            {
                if (_cachedPins != null)
                    return _cachedPins;

                var pins = new List<byte[]>();
                TextAsset asset = Resources.Load<TextAsset>(PinResourcePath);
                if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
                {
                    string[] lines = asset.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0 || line.StartsWith("#"))
                            continue;

                        if (TryParseSha256Hex(line, out byte[] parsed))
                            pins.Add(parsed);
                    }
                }

                _cachedPins = pins;
                return _cachedPins;
            }
        }

        private static bool TryParseSha256Hex(string raw, out byte[] bytes)
        {
            bytes = null;
            string hex = raw.Replace(":", "").Replace(" ", "").Trim();
            if (hex.Length != 64)
                return false;

            var result = new byte[32];
            for (int i = 0; i < 32; i++)
            {
                if (!TryParseHexByte(hex[i * 2], hex[i * 2 + 1], out result[i]))
                    return false;
            }

            bytes = result;
            return true;
        }

        private static bool TryParseHexByte(char high, char low, out byte value)
        {
            value = 0;
            int h = HexValue(high);
            int l = HexValue(low);
            if (h < 0 || l < 0)
                return false;

            value = (byte)((h << 4) | l);
            return true;
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];

            return diff == 0;
        }
    }

    /// <summary>
    /// Manejador de certificados para UnityWebRequest que valida el certificado del backend mediante pinning SHA-256.
    /// Utiliza el atributo [Preserve] para prevenir que el stripper de código lo elimine en compilaciones Release (Android / IL2CPP).
    /// </summary>
    [Preserve]
    public sealed class AcceptLanSelfSignedHandler : CertificateHandler
    {
        /// <summary>
        /// Valida el certificado recibido del servidor contra la huella SHA-256 autorizada y su vigencia.
        /// </summary>
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            return LanSelfSignedTls.ValidatePinnedCertificate(certificateData);
        }
    }
}