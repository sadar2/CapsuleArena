using System.Text;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

/// <summary>
/// PROPÃ“SITO:
/// Herramienta de diagnÃ³stico y auditorÃ­a de configuraciÃ³n de red para Unity Netcode for GameObjects (NGO).
/// Imprime en la consola de depuraciÃ³n un volcado detallado ("huella digital" / fingerprint) de los parÃ¡metros
/// crÃ­ticos de red: versiÃ³n del protocolo, sincronizaciÃ³n de escenas, listas de prefabs de red registrados
/// y configuraciÃ³n del endpoint de transporte (<see cref="UnityTransport"/>).
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto a un GameObject de depuraciÃ³n (e.g. <c>NetworkDebugHelper</c>) en la escena inicial o escenas de prueba de red.
/// No debe formar parte de la jerarquÃ­a persistente de producciÃ³n.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="NetworkManager.Singleton"/>: Requiere que exista una instancia activa de NetworkManager en la escena.
/// - <see cref="UnityTransport"/>: Inspecciona las credenciales de conexiÃ³n (direcciÃ³n IP y puerto UDP).
/// </summary>
public class NetworkConfigFingerprint : MonoBehaviour
{
    private void Awake()
    {
       
    }

    /// <summary>
    /// Recopila e imprime en consola la configuraciÃ³n del NetworkManager activo.
    /// 
    /// FLUJO Y POR QUÃ‰:
    /// - Verifica la unicidad del singleton <see cref="NetworkManager"/> para prevenir mÃºltiples instancias en conflicto.
    /// - EvalÃºa la versiÃ³n del protocolo y compatibilidad de prefabs de red entre clientes.
    /// - Inspecciona la direcciÃ³n IP y puerto del transporte subyacente para facilitar el diagnÃ³stico de conectividad.
    /// </summary>
    private void Start()
    {
        var managers = FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
        Debug.Log($"[NetFingerprint] NetworkManager count = {managers.Length}");

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            Debug.LogError("[NetFingerprint] NetworkManager.Singleton is NULL");
            return;
        }

        var cfg = nm.NetworkConfig;

        var sb = new StringBuilder();
        sb.AppendLine("[NetFingerprint] --- NetworkConfig ---");
        sb.AppendLine($"ProtocolVersion={cfg.ProtocolVersion}");
        sb.AppendLine($"ConnectionApproval={cfg.ConnectionApproval}");
        sb.AppendLine($"EnableSceneManagement={cfg.EnableSceneManagement}");
        sb.AppendLine($"ForceSamePrefabs={cfg.ForceSamePrefabs}");
        sb.AppendLine($"NetworkPrefabsLists={cfg.Prefabs.NetworkPrefabsLists.Count}");

        int totalPrefabs = 0;
        foreach (var list in cfg.Prefabs.NetworkPrefabsLists)
            totalPrefabs += list.PrefabList.Count;
        sb.AppendLine($"TotalNetworkPrefabs={totalPrefabs}");

        if (cfg.NetworkTransport is UnityTransport utp)
        {
            // Esto existe en Unity Transport: te da endpoint actual
            sb.AppendLine($"Transport=UnityTransport");
            sb.AppendLine($"Address={utp.ConnectionData.Address}");
            sb.AppendLine($"Port={utp.ConnectionData.Port}");
        }
        else
        {
            sb.AppendLine($"Transport={cfg.NetworkTransport?.GetType().Name ?? "NULL"}");
        }

        Debug.Log(sb.ToString());
    }
}