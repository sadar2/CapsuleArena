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
    /// PROPÃ“SITO:
    /// Conector y coordinador del servicio Unity Relay (Unity Gaming Services - UGS) para CapsuleArena.
    /// Proporciona conectividad peer-to-peer garantizada a travÃ©s de routers, firewalls y NAT/CGNAT complejos
    /// mediante cÃ³digos de uniÃ³n ("Join Codes") efÃ­meros cifrados por DTLS.
    ///
    /// ARQUITECTURA DE DOS CANALES (REGLA CANÃ“NICA):
    /// - Canal 1 (Backend Node.js/PostgreSQL): Gestiona cuentas, perfiles, emparejamientos y salas.
    ///   Almacena la direcciÃ³n codificada con el prefijo canÃ³nico <c>"relay:&lt;JOIN_CODE&gt;"</c> con puerto ficticio 7777,
    ///   lo cual evita migraciones innecesarias del esquema de base de datos en Prisma.
    /// - Canal 2 (Unity Relay + NGO): Transporta la simulaciÃ³n de fÃ­sicas y jugabilidad en tiempo real.
    ///
    /// DÃ“NDE SE COLOCA:
    /// Clase estÃ¡tica utilitaria. Utilizada por <see cref="CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2"/>
    /// y <see cref="CapsuleArena.Core.Networking.Session.NetworkSessionManager"/>.
    /// </summary>
    public static class UnityRelaySession
    {
        /// <summary>Prefijo textual para identificar direcciones de Relay almacenadas en el directorio.</summary>
        public const string AddressPrefix = "relay:";

        /// <summary>Tipo de protocolo de conexiÃ³n seguro sobre UDP empleado por Unity Transport (DTLS).</summary>
        public const string ConnectionType = "dtls";

        /// <summary>
        /// Determina si una cadena de direcciÃ³n corresponde a un cÃ³digo de Unity Relay.
        /// </summary>
        public static bool IsRelayAddress(string address)
        {
            return !string.IsNullOrWhiteSpace(address)
                   && address.StartsWith(AddressPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Formatea un Join Code con el prefijo canÃ³nico de Relay para su almacenamiento en el backend.
        /// </summary>
        public static string FormatAddress(string joinCode)
        {
            return AddressPrefix + (joinCode ?? "").Trim();
        }

        /// <summary>
        /// Extrae el Join Code limpio eliminando el prefijo si la direcciÃ³n es de tipo Relay.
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
        /// Corrutina adaptadora para crear una asignaciÃ³n de host de Relay de manera compatible con el ciclo MonoBehaviour.
        /// </summary>
        /// <param name="maxPlayers">Aforo total de la partida.</param>
        /// <param name="onDone">Callback con (Ã©xito, joinCode, mensajeError).</param>
        public static IEnumerator CreateHostAllocation(int maxPlayers, Action<bool, string, string> onDone)
        {
            var task = CreateHostAllocationAsync(maxPlayers);
            yield return Wait(task);
            Deliver(task, onDone);
        }

        /// <summary>
        /// Corrutina adaptadora para unirse a una asignaciÃ³n existente mediante su Join Code.
        /// </summary>
        /// <param name="joinCode">CÃ³digo alfanumÃ©rico proporcionado por el anfitriÃ³n.</param>
        /// <param name="onDone">Callback con (Ã©xito, joinCode, mensajeError).</param>
        public static IEnumerator JoinAllocation(string joinCode, Action<bool, string, string> onDone)
        {
            var task = JoinAllocationAsync(joinCode);
            yield return Wait(task);
            Deliver(task, onDone);
        }

        /// <summary>
        /// Tarea asÃ­ncrona de creaciÃ³n de asignaciÃ³n en los servidores de Unity Relay.
        /// 
        /// FLUJO Y POR QUÃ‰:
        /// 1. Inicializa UGS y autentica anÃ³nimamente mediante <see cref="EnsureReadyAsync"/>.
        /// 2. Solicita una reserva para <c>maxPlayers - 1</c> clientes adicionales.
        /// 3. Inyecta los endpoints de Relay en el <see cref="UnityTransport"/> activo mediante <see cref="ApplyRelayData(Allocation)"/>.
        /// 4. Obtiene el Join Code pÃºblico y lo retorna para su publicaciÃ³n en el backend.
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
                    return (false, null, "Relay no devolviÃ³ join code.");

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
        /// Tarea asÃ­ncrona de resoluciÃ³n y uniÃ³n a una asignaciÃ³n de Relay remota.
        /// </summary>
        private static async Task<(bool ok, string joinCode, string error)> JoinAllocationAsync(string joinCode)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(joinCode))
                    return (false, null, "Join code vacÃ­o.");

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
        /// Comprueba e inicializa los servicios UGS y la sesiÃ³n anÃ³nima de autenticaciÃ³n de Unity.
        /// </summary>
        private static async Task EnsureReadyAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>
        /// Inyecta los parÃ¡metros de endpoint de la asignaciÃ³n del Host en el transporte UnityTransport.
        /// </summary>
        private static void ApplyRelayData(Allocation allocation)
        {
            var utp = GetTransport();
            if (utp == null)
                throw new InvalidOperationException("UnityTransport no encontrado.");

            utp.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        }

        /// <summary>
        /// Inyecta los parÃ¡metros de endpoint de la asignaciÃ³n del Cliente en el transporte UnityTransport.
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