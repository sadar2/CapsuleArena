using Unity.Netcode;
using UnityEngine;

public sealed class NetworkPlayerInputGate : NetworkBehaviour
{
    [Header("Disable these if NOT owner")]
    [SerializeField] private Behaviour[] disableIfNotOwner;

    public override void OnNetworkSpawn()
    {
        bool isMine = IsOwner;

        // Desactiva movimiento/input si no soy dueño
        foreach (var b in disableIfNotOwner)
        {
            if (b != null)
                b.enabled = isMine;
        }

        // Solo el dueño tiene cámara
        var cams = GetComponentsInChildren<Camera>(true);
        foreach (var c in cams)
            c.gameObject.SetActive(isMine);

        // Solo el dueño tiene AudioListener
        var audios = GetComponentsInChildren<AudioListener>(true);
        foreach (var a in audios)
            a.enabled = isMine;
    }
}