using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using CapsuleArena.Core.Networking.Session;

/// <summary>
/// PROPÃ“SITO:
/// Iniciador y probador de depuraciÃ³n rÃ¡pida para sesiones de red Netcode en tiempo de desarrollo.
/// Proporciona atajos mediante teclas de funciÃ³n (F1 a F4) para levantar un Host con contraseÃ±a,
/// conectar un Cliente con contraseÃ±a correcta, simular un Cliente con contraseÃ±a errÃ³nea para
/// probar rechazos de ConnectionApproval, y ordenar la detenciÃ³n o apagado de la sesiÃ³n de red.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto a un GameObject de soporte en escenas de prueba de red (e.g. <c>Scene_NetworkDebug</c>).
/// No debe utilizarse en builds finales de producciÃ³n comercial.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="NetworkManager.Singleton"/>: Observa los eventos OnServerStarted, OnClientConnectedCallback y OnClientDisconnectCallback.
/// - <see cref="NetworkSessionManager.Instance"/>: Dispara el arranque y parada de hosts y clientes.
/// </summary>
public class NetworkDebugStarter : MonoBehaviour
{
    [Header("Debug Passwords")]
    [Tooltip("ContraseÃ±a con la que el host arrancarÃ¡ la sesiÃ³n para exigir aprobaciÃ³n.")]
    [SerializeField] private string hostPassword = "1234";

    [Tooltip("ContraseÃ±a correcta utilizada por el cliente de prueba (F2).")]
    [SerializeField] private string clientPasswordOk = "1234";

    [Tooltip("ContraseÃ±a incorrecta utilizada para provocar rechazo de conexiÃ³n (F3).")]
    [SerializeField] private string clientPasswordWrong = "wrong";

    private NetworkManager nm;

    /// <summary>
    /// Suscribe callbacks de depuraciÃ³n a los eventos de ciclo de vida del NetworkManager.
    /// </summary>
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

            // Solo queremos la razÃ³n en el CLIENT
            if (!nm.IsServer)
            {
                var reason = nm.DisconnectReason;
                if (!string.IsNullOrEmpty(reason))
                    Debug.Log($"[NetworkDebugStarter] DisconnectReason='{reason}'");
            }
        };

        Debug.Log("[NetworkDebugStarter] Ready. F1=Host(1234) F2=Client(1234) F3=Client(wrong) F4=Shutdown");
    }

    /// <summary>
    /// Muestrea frame a frame las teclas de funciÃ³n (F1-F4) mediante el nuevo Input System.
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - F1: Invoca <see cref="NetworkSessionManager.StartHostWithPassword"/> para abrir servidor local.
    /// - F2: Invoca <see cref="NetworkSessionManager.StartClientWithPassword"/> con contraseÃ±a vÃ¡lida.
    /// - F3: Invoca <see cref="NetworkSessionManager.StartClientWithPassword"/> con credenciales no vÃ¡lidas para verificar el manejo de desconexiÃ³n.
    /// - F4: Invoca <see cref="NetworkSessionManager.Shutdown"/> para desconectar y limpiar la sesiÃ³n.
    /// </summary>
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