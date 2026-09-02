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
    /// Unity Relay (UGS) para la partida Netcode. El backend propio sigue
    /// llevando login y el directorio de salas; aquí solo se sustituye el
    /// UDP LAN 7777 por un join code que atraviesa NAT/CGNAT.
    /// </summary>
    public static class UnityRelaySession
    {
        public const string AddressPrefix = "relay:";
        public const string ConnectionType = "dtls";

        public static bool IsRelayAddress(string address)
        {
            return !string.IsNullOrWhiteSpace(address)
                   && address.StartsWith(AddressPrefix, StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatAddress(string joinCode)
        {
            return AddressPrefix + (joinCode ?? "").Trim();
        }

        public static bool TryGetJoinCode(string address, out string joinCode)
        {
            joinCode = null;
            if (!IsRelayAddress(address))
                return false;

            joinCode = address.Substring(AddressPrefix.Length).Trim();
            return joinCode.Length > 0;
        }

        public static IEnumerator CreateHostAllocation(int maxPlayers, Action<bool, string, string> onDone)
        {
            var task = CreateHostAllocationAsync(maxPlayers);
            yield return Wait(task);
            Deliver(task, onDone);
        }

        public static IEnumerator JoinAllocation(string joinCode, Action<bool, string, string> onDone)
        {
            var task = JoinAllocationAsync(joinCode);
            yield return Wait(task);
            Deliver(task, onDone);
        }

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

        private static async Task EnsureReadyAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private static void ApplyRelayData(Allocation allocation)
        {
            var utp = GetTransport();
            if (utp == null)
                throw new InvalidOperationException("UnityTransport no encontrado.");

            utp.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        }

        private static void ApplyRelayData(JoinAllocation allocation)
        {
            var utp = GetTransport();
            if (utp == null)
                throw new InvalidOperationException("UnityTransport no encontrado.");

            utp.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        }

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
