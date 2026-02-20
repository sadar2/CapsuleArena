using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using CapsuleArena.Core.Networking.Session;

public class NetworkDebugStarter : MonoBehaviour
{
    [Header("Debug Passwords")]
    [SerializeField] private string hostPassword = "1234";
    [SerializeField] private string clientPasswordOk = "1234";
    [SerializeField] private string clientPasswordWrong = "wrong";

    private NetworkManager nm;

    private void Start()
    {
        nm = NetworkManager.Singleton;

        if (nm == null)
        {
            Debug.LogError("[NetworkDebugStarter] NetworkManager.Singleton is NULL");
            return;
        }

        nm.OnServerStarted += () =>
            Debug.Log("[NetworkDebugStarter] OnServerStarted");

        nm.OnClientConnectedCallback += id =>
            Debug.Log($"[NetworkDebugStarter] OnClientConnectedCallback id={id} (IsServer={nm.IsServer}, IsHost={nm.IsHost}, IsClient={nm.IsClient})");

        nm.OnClientDisconnectCallback += id =>
        {
            Debug.Log($"[NetworkDebugStarter] OnClientDisconnectCallback id={id}");

            // Solo queremos la razón en el CLIENT
            if (!nm.IsServer)
            {
                var reason = nm.DisconnectReason;
                if (!string.IsNullOrEmpty(reason))
                    Debug.Log($"[NetworkDebugStarter] DisconnectReason='{reason}'");
            }
        };

        Debug.Log("[NetworkDebugStarter] Ready. F1=Host(1234) F2=Client(1234) F3=Client(wrong) F4=Shutdown");
    }

    private void Update()
    {
        if (nm == null) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f1Key.wasPressedThisFrame)
        {
            Debug.Log("[NetworkDebugStarter] F1 -> StartHostWithPassword()");
            NetworkSessionManager.Instance.StartHostWithPassword(hostPassword);
        }

        if (kb.f2Key.wasPressedThisFrame)
        {
            Debug.Log("[NetworkDebugStarter] F2 -> StartClientWithPassword(OK)");
            NetworkSessionManager.Instance.StartClientWithPassword(clientPasswordOk);
        }

        if (kb.f3Key.wasPressedThisFrame)
        {
            Debug.Log("[NetworkDebugStarter] F3 -> StartClientWithPassword(WRONG)");
            NetworkSessionManager.Instance.StartClientWithPassword(clientPasswordWrong);
        }

        if (kb.f4Key.wasPressedThisFrame)
        {
            Debug.Log("[NetworkDebugStarter] F4 -> Shutdown()");
            NetworkSessionManager.Instance.Shutdown();
        }
    }
}
