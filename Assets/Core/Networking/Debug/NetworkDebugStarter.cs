using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;
using CapsuleArena.Core.Networking.Session;

/// <summary>
/// PROPÓSITO:
/// Iniciador y probador de depuración rápida para sesiones de red Netcode en tiempo de desarrollo.
/// Proporciona atajos mediante teclas de función (F1 a F4) para levantar un Host con contraseña,
/// conectar un Cliente con contraseña correcta, simular un Cliente con contraseña errónea para
/// probar rechazos de ConnectionApproval, y ordenar la detención o apagado de la sesión de red.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto a un GameObject de soporte en escenas de prueba de red (e.g. <c>Scene_NetworkDebug</c>).
/// No debe utilizarse en builds finales de producción comercial.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="NetworkManager.Singleton"/>: Observa los eventos OnServerStarted, OnClientConnectedCallback y OnClientDisconnectCallback.
/// - <see cref="NetworkSessionManager.Instance"/>: Dispara el arranque y parada de hosts y clientes.
/// </summary>
public class NetworkDebugStarter : MonoBehaviour
{
    [Header("Debug Passwords")]
    [Tooltip("Contraseña con la que el host arrancará la sesión para exigir aprobación.")]
    [SerializeField] private string hostPassword = "1234";

    [Tooltip("Contraseña correcta utilizada por el cliente de prueba (F2).")]
    [SerializeField] private string clientPasswordOk = "1234";

    [Tooltip("Contraseña incorrecta utilizada para provocar rechazo de conexión (F3).")]
    [SerializeField] private string clientPasswordWrong = "wrong";

    private NetworkManager nm;

    /// <summary>
    /// Suscribe callbacks de depuración a los eventos de ciclo de vida del NetworkManager.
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

    /// <summary>
    /// Muestrea frame a frame las teclas de función (F1-F4) mediante el nuevo Input System.
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - F1: Invoca <see cref="NetworkSessionManager.StartHostWithPassword"/> para abrir servidor local.
    /// - F2: Invoca <see cref="NetworkSessionManager.StartClientWithPassword"/> con contraseña válida.
    /// - F3: Invoca <see cref="NetworkSessionManager.StartClientWithPassword"/> con credenciales no válidas para verificar el manejo de desconexión.
    /// - F4: Invoca <see cref="NetworkSessionManager.Shutdown"/> para desconectar y limpiar la sesión.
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