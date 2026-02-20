using System.Text;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

public class NetworkConfigFingerprint : MonoBehaviour
{
    private void Awake()
    {
       
    }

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
