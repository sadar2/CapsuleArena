using System;
using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime.Relay
{
    /// <summary>
    /// PROPÓSITO:
    /// Conector y coordinador del servicio Unity Relay (Unity Gaming Services - UGS) para CapsuleArena.
    /// Proporciona conectividad peer-to-peer garantizada a través de routers, firewalls y NAT/CGNAT complejos
    /// mediante códigos de unión ("Join Codes") efímeros cifrados por DTLS.
    ///
    /// ARQUITECTURA DE DOS CANALES (REGLA CANÓNICA):
    /// - Canal 1 (Backend Node.js/PostgreSQL): Gestiona cuentas, perfiles, emparejamientos y salas.
    ///   Almacena la dirección codificada con el prefijo canónico <c>"relay:&lt;JOIN_CODE&gt;"</c> con puerto ficticio 7777,
    ///   lo cual evita migraciones innecesarias del esquema de base de datos en Prisma.
    /// - Canal 2 (Unity Relay + NGO): Transporta la simulación de físicas y jugabilidad en tiempo real.
    ///
    /// DÓNDE SE COLOCA:
    /// Clase estática utilitaria. Utilizada por <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/>
    /// y <see cref="CapsuleArena.Core.Networking.Session.NetworkSessionManager"/>.
    /// </summary>
    public static class UnityRelaySession
    {
        /// <summary>Prefijo textual para identificar direcciones de Relay almacenadas en el directorio.</summary>
        public const string AddressPrefix = "relay:";

        /// <summary>Tipo de protocolo de conexión seguro sobre UDP empleado por Unity Transport (DTLS).</summary>
        public const string ConnectionType = "dtls";

        /// <summary>
        /// Determina si una cadena de dirección corresponde a un código de Unity Relay.
        /// </summary>
        public static bool IsRelayAddress(string address)
        {
            return !string.IsNullOrWhiteSpace(address)
                   && address.StartsWith(AddressPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Formatea un Join Code con el prefijo canónico de Relay para su almacenamiento en el backend.
        /// </summary>
        public static string FormatAddress(string joinCode)
        {
            return AddressPrefix + (joinCode ?? "").Trim();
        }

        /// <summary>
        /// Extrae el Join Code limpio eliminando el prefijo si la dirección es de tipo Relay.
        /// </summary>
        public static bool TryGetJoinCode(string address, out string joinCode)
        {
            joinCode = null;
            if (!IsRelayAddress(address))
                return false;

            joinCode = address.Substring(AddressPrefix.Length).Trim();
            return joinCode.Length > 0;
        }

        /// <summary>
        /// Corrutina adaptadora para crear una asignación de host de Relay de manera compatible con el ciclo MonoBehaviour.
        /// </summary>
        /// <param name="maxPlayers">Aforo total de la partida.</param>
        /// <param name="onDone">Callback con (éxito, joinCode, mensajeError).</param>
        public static IEnumerator CreateHostAllocation(int maxPlayers, Action<bool, string, string> onDone)
        {
            var task = CreateHostAllocationAsync(maxPlayers);
            yield return Wait(task);
            Deliver(task, onDone);
        }

        /// <summary>
        /// Corrutina adaptadora para unirse a una asignación existente mediante su Join Code.
        /// </summary>
        /// <param name="joinCode">Código alfanumérico proporcionado por el anfitrión.</param>
        /// <param name="onDone">Callback con (éxito, joinCode, mensajeError).</param>
        public static IEnumerator JoinAllocation(string joinCode, Action<bool, string, string> onDone)
        {
            var task = JoinAllocationAsync(joinCode);
            yield return Wait(task);
            Deliver(task, onDone);
        }

        /// <summary>
        /// Tarea asíncrona de creación de asignación en los servidores de Unity Relay.
        /// 
        /// FLUJO Y POR QUÃ‰:
        /// 1. Inicializa UGS y autentica anónimamente mediante <see cref="EnsureReadyAsync"/>.
        /// 2. Solicita una reserva para <c>maxPlayers - 1</c> clientes adicionales.
        /// 3. Inyecta los endpoints de Relay en el <see cref="UnityTransport"/> activo mediante <see cref="ApplyRelayData(Allocation)"/>.
        /// 4. Obtiene el Join Code público y lo retorna para su publicación en el backend.
        /// </summary>
        private static async Task<(bool ok, string joinCode, string error)> CreateHostAllocationAsync(int maxPlayers)
        {
            try
            {
                await EnsureReadyAsync();

                int extraPeers = Mathf.Max(1, maxPlayers - 1);
                var allocation = await RelayService.Instance.CreateAllocationAsync(extraPeers);
                ApplyRelayData(allocation);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if (string.IsNullOrWhiteSpace(joinCode))
                    return (false, null, "Relay no devolvió join code.");

                Debug.Log($"[UnityRelaySession] Host allocation OK. joinCode={joinCode} extraPeers={extraPeers}");
                return (true, joinCode.Trim(), null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnityRelaySession] CreateHostAllocation failed: {ex.Message}");
                return (false, null, ex.Message);
            }
        }

        /// <summary>
        /// Tarea asíncrona de resolución y unión a una asignación de Relay remota.
        /// </summary>
        private static async Task<(bool ok, string joinCode, string error)> JoinAllocationAsync(string joinCode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(joinCode))
                    return (false, null, "Join code vacío.");

                await EnsureReadyAsync();
                var allocation = await RelayService.Instance.JoinAllocationAsync(joinCode.Trim());
                ApplyRelayData(allocation);
                Debug.Log($"[UnityRelaySession] Join allocation OK. joinCode={joinCode.Trim()}");
                return (true, joinCode.Trim(), null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnityRelaySession] JoinAllocation failed: {ex.Message}");
                return (false, null, ex.Message);
            }
        }

        /// <summary>
        /// Comprueba e inicializa los servicios UGS y la sesión anónima de autenticación de Unity.
        /// </summary>
        private static async Task EnsureReadyAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>
        /// Inyecta los parámetros de endpoint de la asignación del Host en el transporte UnityTransport.
        /// </summary>
        private static void ApplyRelayData(Allocation allocation)
        {
            var utp = GetTransport();
            if (utp == null)
                throw new InvalidOperationException("UnityTransport no encontrado.");

            utp.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        }

        /// <summary>
        /// Inyecta los parámetros de endpoint de la asignación del Cliente en el transporte UnityTransport.
        /// </summary>
        private static void ApplyRelayData(JoinAllocation allocation)
        {
            var utp = GetTransport();
            if (utp == null)
                throw new InvalidOperationException("UnityTransport no encontrado.");

            utp.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        }

        /// <summary>
        /// Localiza el componente <see cref="UnityTransport"/> registrado en el NetworkManager.
        /// </summary>
        private static UnityTransport GetTransport()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
                return null;
            return nm.NetworkConfig != null
                ? nm.NetworkConfig.NetworkTransport as UnityTransport
                : nm.GetComponent<UnityTransport>();
        }

        private static IEnumerator Wait(Task task)
        {
            while (task != null && !task.IsCompleted)
                yield return null;
        }

        private static void Deliver(Task<(bool ok, string joinCode, string error)> task, Action<bool, string, string> onDone)
        {
            if (onDone == null)
                return;

            if (task == null)
            {
                onDone(false, null, "Task nula.");
                return;
            }

            if (task.IsFaulted)
            {
                var ex = task.Exception?.InnerException ?? task.Exception;
                onDone(false, null, ex != null ? ex.Message : "Error de Relay.");
                return;
            }

            var result = task.Result;
            onDone(result.ok, result.joinCode, result.error);
        }
    }
}