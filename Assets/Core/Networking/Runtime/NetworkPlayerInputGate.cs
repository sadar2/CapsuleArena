using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Enciende input/camara solo en el jugador local (IsOwner).
/// Sincroniza el pose de PlayerBody (donde vive PlayerMotor) via NetworkVariables
/// del propio prefab (no anadir NetworkBehaviours en runtime).
/// </summary>
public sealed class NetworkPlayerInputGate : NetworkBehaviour
{
    [Header("Disable these if NOT owner")]
    [SerializeField] private Behaviour[] disableIfNotOwner;

    [Header("Transform sync (PlayerBody)")]
    [SerializeField] private float interpolateSpeed = 18f;
    [SerializeField] private float sendInterval = 0.05f; // ~20 Hz

    // Server escribe: owner manda ServerRpc; host escribe directo.
    private readonly NetworkVariable<Vector3> _netPos = new NetworkVariable<Vector3>(
        Vector3.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<Quaternion> _netRot = new NetworkVariable<Quaternion>(
        Quaternion.identity,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private Transform _syncTransform;
    private Rigidbody _syncBody;
    private float _sendTimer;
    private bool _hasNetworkPose;

    public override void OnNetworkSpawn()
    {
        bool isMine = IsOwner;

        _netPos.OnValueChanged += OnNetPosChanged;
        _netRot.OnValueChanged += OnNetRotChanged;

        if (disableIfNotOwner != null)
        {
            foreach (var b in disableIfNotOwner)
            {
                if (b != null)
                    b.enabled = isMine;
            }
        }

        // Critico: PlayerInput en PlayerBody intenta emparejar teclado/gamepad
        // en Instantiate (ANTES del spawn). Hay que apagarlo en no-owners.
        var playerInputs = GetComponentsInChildren<PlayerInput>(true);
        foreach (var pi in playerInputs)
        {
            if (pi == null) continue;

            if (isMine)
            {
                pi.enabled = true;
                if (!pi.inputIsActive)
                    pi.ActivateInput();
            }
            else
            {
                if (pi.inputIsActive)
                    pi.DeactivateInput();
                pi.enabled = false;
            }
        }

        // Fisica real vive en PlayerBody. El RB del root solo estorba en online.
        var rootRb = GetComponent<Rigidbody>();
        if (rootRb != null)
        {
            rootRb.isKinematic = true;
            rootRb.detectCollisions = false;
            rootRb.useGravity = false;
        }

        var bodies = GetComponentsInChildren<Rigidbody>(true);
        foreach (var rb in bodies)
        {
            if (rb == null || rb == rootRb) continue;
            if (!isMine)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.detectCollisions = true;
            }
        }

        var cams = GetComponentsInChildren<Camera>(true);
        foreach (var c in cams)
        {
            c.gameObject.SetActive(isMine);
            if (isMine)
                c.tag = "MainCamera";
            else if (c.CompareTag("MainCamera"))
                c.tag = "Untagged";
        }

        var audios = GetComponentsInChildren<AudioListener>(true);
        foreach (var a in audios)
            a.enabled = isMine;

        if (isMine)
            DisableForeignMainCameras(cams);

        ResolveSyncTarget();

        if (_syncTransform != null && isMine)
        {
            PublishPose();
            // El mismo frame que SetActive la camara suele no estar lista:
            // reset inmediato + diferido (1-2 frames) para el guest.
            ResetLocalCameraToBody();
            StartCoroutine(ResetLocalCameraDeferred());
        }
        else if (_syncTransform != null)
        {
            // El valor inicial llega en el spawn; OnValueChanged NO siempre se dispara.
            _hasNetworkPose = true;
            ApplyPose(_netPos.Value, _netRot.Value, instant: true);
        }

        Debug.Log($"[NetworkPlayerInputGate] OnNetworkSpawn owner={isMine} clientId={OwnerClientId} localId={NetworkManager.LocalClientId} sync={(_syncTransform != null ? _syncTransform.name : "null")}");
    }

    private void DisableForeignMainCameras(Camera[] myCams)
    {
        var all = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            var cam = all[i];
            if (cam == null) continue;

            bool mine = false;
            if (myCams != null)
            {
                for (int j = 0; j < myCams.Length; j++)
                {
                    if (myCams[j] == cam)
                    {
                        mine = true;
                        break;
                    }
                }
            }

            if (mine) continue;

            // Cámaras de clones offline / rival: apagar y quitar MainCamera.
            if (cam.CompareTag("MainCamera"))
                cam.tag = "Untagged";

            var listener = cam.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = false;

            // Solo apagar cámaras que no pertenecen a un NetworkObject spawneado ajeno
            // (esas ya las gestiona su propio InputGate). Clones sin NetworkObject sí.
            var no = cam.GetComponentInParent<NetworkObject>();
            if (no == null || !no.IsSpawned)
                cam.gameObject.SetActive(false);
        }
    }

    private System.Collections.IEnumerator ResetLocalCameraDeferred()
    {
        // Esperar a que CameraController.Start / OnEnable hayan corrido.
        yield return null;
        ResetLocalCameraToBody();
        yield return null;
        ResetLocalCameraToBody();
    }

    public void ForcePublishPose()
    {
        if (!IsSpawned || !IsOwner || _syncTransform == null) return;
        PublishPose();
        ResetLocalCameraToBody();
        StartCoroutine(ResetLocalCameraDeferred());
    }

    private void ResetLocalCameraToBody()
    {
        if (!IsOwner) return;

        var bodyRot = _syncTransform != null ? _syncTransform.rotation : transform.rotation;

        // Incluir inactivos por si el frame del SetActive aun no los ha activado del todo.
        foreach (var cam in GetComponentsInChildren<CameraController>(true))
        {
            if (cam == null) continue;
            if (!cam.gameObject.activeInHierarchy) continue;
            cam.ResetLookToSpawn(bodyRot);
        }

        foreach (var mode in GetComponentsInChildren<CameraModeController>(true))
        {
            if (mode == null) continue;
            if (!mode.gameObject.activeInHierarchy) continue;
            mode.SnapToCurrentTarget();
        }
    }

    public override void OnNetworkDespawn()
    {
        _netPos.OnValueChanged -= OnNetPosChanged;
        _netRot.OnValueChanged -= OnNetRotChanged;
    }

    private void OnNetPosChanged(Vector3 previous, Vector3 current)
    {
        _hasNetworkPose = true;
    }

    private void OnNetRotChanged(Quaternion previous, Quaternion current)
    {
        _hasNetworkPose = true;
    }

    private void LateUpdate()
    {
        if (!IsSpawned || _syncTransform == null) return;

        if (IsOwner)
        {
            _sendTimer += Time.deltaTime;
            if (_sendTimer < sendInterval) return;
            _sendTimer = 0f;
            PublishPose();
            return;
        }

        if (!_hasNetworkPose) return;
        ApplyPose(_netPos.Value, _netRot.Value, instant: false);
    }

    private void ResolveSyncTarget()
    {
        var motor = GetComponentInChildren<PlayerMotor>(true);
        if (motor != null)
        {
            _syncTransform = motor.transform;
            _syncBody = motor.GetComponent<Rigidbody>();
            return;
        }

        var bodies = GetComponentsInChildren<Rigidbody>(true);
        foreach (var rb in bodies)
        {
            if (rb != null && rb.gameObject != gameObject)
            {
                _syncBody = rb;
                _syncTransform = rb.transform;
                return;
            }
        }

        _syncTransform = transform;
        _syncBody = GetComponent<Rigidbody>();
    }

    private void PublishPose()
    {
        Vector3 p = _syncTransform.position;
        Quaternion r = _syncTransform.rotation;

        if (IsServer)
        {
            _netPos.Value = p;
            _netRot.Value = r;
        }
        else
        {
            SubmitPoseServerRpc(p, r);
        }
    }

    [ServerRpc]
    private void SubmitPoseServerRpc(Vector3 pos, Quaternion rot)
    {
        _netPos.Value = pos;
        _netRot.Value = rot;
    }

    private void ApplyPose(Vector3 targetPos, Quaternion targetRot, bool instant)
    {
        if (instant)
        {
            if (_syncBody != null && _syncBody.isKinematic)
            {
                _syncBody.position = targetPos;
                _syncBody.rotation = targetRot;
            }
            _syncTransform.SetPositionAndRotation(targetPos, targetRot);
            return;
        }

        float t = 1f - Mathf.Exp(-interpolateSpeed * Time.deltaTime);

        if (_syncBody != null && _syncBody.isKinematic)
        {
            Vector3 next = Vector3.Lerp(_syncBody.position, targetPos, t);
            Quaternion nextRot = Quaternion.Slerp(_syncBody.rotation, targetRot, t);
            _syncBody.MovePosition(next);
            _syncBody.MoveRotation(nextRot);
        }
        else
        {
            _syncTransform.position = Vector3.Lerp(_syncTransform.position, targetPos, t);
            _syncTransform.rotation = Quaternion.Slerp(_syncTransform.rotation, targetRot, t);
        }
    }
}
