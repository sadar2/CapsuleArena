using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PROPÃ“SITO:
/// Compuerta de aislamiento de entrada y replicador cinemÃ¡tico para la cÃ¡psula del jugador en sesiones Netcode.
/// Realiza dos funciones arquitectÃ³nicas crÃ­ticas:
/// 1. Aislamiento de hardware local (<see cref="IsOwner"/>): Habilita cÃ¡maras, AudioListeners,
///    <see cref="PlayerInput"/> y scripts de gameplay exclusivamente en la instancia correspondiente al jugador local,
///    apagÃ¡ndolos en los clones remotos (proxies) de los rivales para prevenir conflictos de vista y mandos duplicados.
/// 2. ReplicaciÃ³n de Pose: Publica periÃ³dicamente la posiciÃ³n y rotaciÃ³n del <see cref="Rigidbody"/> hacia el servidor
///    y aplica interpolaciÃ³n amortiguada exponencial (<see cref="interpolateSpeed"/>) en los proxies de los demÃ¡s clientes.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al GameObject raÃ­z de los prefabs de jugador en red (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="disableIfNotOwner"/>: Lista de Behaviours (e.g. <c>PlayerMotor</c>, <c>PlayerJump</c>, etc.)
///   que deben deshabilitarse de inmediato si esta mÃ¡quina no es dueÃ±a del objeto.
/// - <see cref="NetworkObject"/>: Determina la propiedad mediante <see cref="NetworkBehaviour.IsOwner"/>.
/// - <see cref="PlayerMotor"/>: Localizado dinÃ¡micamente para identificar el transform y Rigidbody que se replica.
/// </summary>
public sealed class NetworkPlayerInputGate : NetworkBehaviour
{
    [Header("Disable these if NOT owner")]
    [Tooltip("Componentes de gameplay que se desactivan en clientes que no son propietarios de este jugador.")]
    [SerializeField] private Behaviour[] disableIfNotOwner;

    [Header("Transform sync (PlayerBody)")]
    [Tooltip("Velocidad de interpolaciÃ³n exponencial aplicada al actualizar la posiciÃ³n de proxies remotos.")]
    [SerializeField] private float interpolateSpeed = 18f;

    [Tooltip("Intervalo en segundos entre transmisiones sucesivas de la posiciÃ³n local hacia la red (~20 Hz).")]
    [SerializeField] private float sendInterval = 0.05f; // ~20 Hz

    // SincronizaciÃ³n de posiciÃ³n: los no-owners envÃ­an ServerRpc; el Host escribe directamente.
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
    private float _serverLastHostTeleportTime = -10f;
    private float _serverLastRecoveryFxTime = -10f;

    private void Awake()
    {
        ResolveSyncTarget();
        NeutralizeRootRigidbody();
    }

    /// <summary>
    /// Inhabilita la física y gravedad de cualquier Rigidbody secundario en la raíz
    /// para evitar que caiga al vacío independientemente del cuerpo físico (PlayerBody).
    /// </summary>
    private void NeutralizeRootRigidbody()
    {
        var rootRb = GetComponent<Rigidbody>();
        if (rootRb != null && (_syncBody == null || rootRb != _syncBody))
        {
            rootRb.linearVelocity = Vector3.zero;
            rootRb.angularVelocity = Vector3.zero;
            rootRb.isKinematic = true;
            rootRb.useGravity = false;
            rootRb.detectCollisions = false;
        }
    }

    /// <summary>
    /// Configuración en el spawn de red.
    /// 
    /// FLUJO Y POR QUÉ:
    /// - Evalúa <see cref="NetworkBehaviour.IsOwner"/>. Si no es propietario, desactiva componentes
    ///   en <see cref="disableIfNotOwner"/> y marca el Rigidbody como cinemático con interpolación.
    /// - Apaga cámaras e listeners ajenos para que únicamente la cámara del jugador local actúe como MainCamera.
    /// - Si es dueño, publica de inmediato la pose de inicio y alinea la cámara local con la orientación del cuerpo.
    /// </summary>
    public override void OnNetworkSpawn()
    {
        bool isMine = IsOwner;

        ResolveSyncTarget();
        NeutralizeRootRigidbody();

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

        // CrÃ­tico: PlayerInput en PlayerBody intenta emparejar perifÃ©ricos al instanciar (antes del spawn).
        // Debe apagarse explÃ­citamente en los proxies no propietarios.
        var playerInputs = GetComponentsInChildren<PlayerInput>(true);
        foreach (var pi in playerInputs)
        {
            pi.enabled = isMine;
            if (!isMine && pi.user.valid)
            {
                pi.user.UnpairDevices();
            }
            else if (isMine)
            {
                var binder = pi.GetComponent<Gameplay.Match.PlayerInputBinder>();
                if (binder != null)
                {
                    binder.BindDevices();
                }
                else if (!pi.inputIsActive)
                {
                    pi.ActivateInput();
                }
            }
        }

        if (!isMine)
        {
            var bodies = GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in bodies)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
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

        // Apagar Cinemachine para clones remotos
        var cmManager = GetComponentInChildren<CinemachineModeManager>(true);
        if (cmManager != null)
        {
            cmManager.enabled = isMine;
            if (!isMine)
            {
                cmManager.DisableAllCameras();
            }
        }

        var audios = GetComponentsInChildren<AudioListener>(true);
        foreach (var a in audios)
            a.enabled = isMine;

        if (isMine)
            DisableForeignMainCameras(cams);

        ResolveSyncTarget();

        PlayRespawnFxLocal(transform.position);

        if (_syncTransform != null && isMine)
        {
            PublishPose();
            ResetLocalCameraToBody();
            StartCoroutine(ResetLocalCameraDeferred());
        }
        else if (_syncTransform != null)
        {
            _hasNetworkPose = true;
            ApplyPose(_netPos.Value, _netRot.Value, instant: true);
        }

        Debug.Log($"[NetworkPlayerInputGate] OnNetworkSpawn owner={isMine} clientId={OwnerClientId} localId={NetworkManager.LocalClientId} sync={(_syncTransform != null ? _syncTransform.name : "null")}");
    }

    /// <summary>
    /// Desactiva cÃ¡maras huÃ©rfanas presentes en la escena pertenecientes a clones o jugadores desconectados.
    /// </summary>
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

            if (cam.CompareTag("MainCamera"))
                cam.tag = "Untagged";

            var listener = cam.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = false;

            var no = cam.GetComponentInParent<NetworkObject>();
            if (no == null || !no.IsSpawned)
                cam.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Espera 1-2 frames tras la activaciÃ³n para re-orientar la cÃ¡mara hacia el frente del cuerpo del jugador.
    /// </summary>
    private System.Collections.IEnumerator ResetLocalCameraDeferred()
    {
        yield return null;
        ResetLocalCameraToBody();
        yield return null;
        ResetLocalCameraToBody();
    }

    /// <summary>
    /// Fuerza la transmisiÃ³n inmediata de la posiciÃ³n y rotaciÃ³n hacia la red y resetea la cÃ¡mara.
    /// </summary>
    public void ForcePublishPose()
    {
        if (!IsSpawned || !IsOwner || _syncTransform == null) return;
        PublishPose();
        ResetLocalCameraToBody();
        StartCoroutine(ResetLocalCameraDeferred());
    }

    /// <summary>
    /// Registra en el servidor el instante en que se emite un teletransporte autoritativo
    /// para evitar duplicar el VFX si coincide con una recuperación iniciada por el cliente.
    /// </summary>
    public void MarkServerTeleportEmitted()
    {
        if (IsServer)
            _serverLastHostTeleportTime = Time.unscaledTime;
    }

    /// <summary>
    /// RPC emitido desde el servidor hacia todos los participantes para el teletransporte autoritativo.
    /// Todos reproducen el efecto audiovisual de respawn y únicamente el propietario aplica el teletransporte local.
    /// </summary>
    [ClientRpc]
    public void TeleportOwnerClientRpc(Vector3 pos, Quaternion rot)
    {
        PlayRespawnFxLocal(pos);

        if (!IsOwner) return;

        ExecuteLocalTeleport(pos, rot);
    }

    /// <summary>
    /// Solicita al servidor difundir el efecto audiovisual tras una recuperación individual por límites del cliente propietario.
    /// </summary>
    [ServerRpc]
    public void NotifyOwnerRespawnFxServerRpc(Vector3 pos, ServerRpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if (!float.IsFinite(pos.x) || !float.IsFinite(pos.y) || !float.IsFinite(pos.z))
            return;

        float now = Time.unscaledTime;
        if (now - _serverLastHostTeleportTime < 1.0f || now - _serverLastRecoveryFxTime < 1.0f)
            return;

        var mgr = Gameplay.Match.PlayerRespawnManager.ResolveActive();
        var pt = GetComponentInChildren<Gameplay.Match.PlayerTeam>(true);
        if (mgr == null || pt == null || !mgr.TryGetExpectedSpawnPosition(pt, out Vector3 expectedPos))
            return;

        if ((pos - expectedPos).sqrMagnitude > 0.25f)
            return;

        _serverLastRecoveryFxTime = now;
        PlayRespawnFxClientRpc(expectedPos);
    }

    [ClientRpc]
    private void PlayRespawnFxClientRpc(Vector3 pos)
    {
        PlayRespawnFxLocal(pos);
    }

    private static void PlayRespawnFxLocal(Vector3 pos)
    {
        Gameplay.Match.PlayerRespawnManager.ResolveActive()?.PlayRespawnFx(pos);
    }

    /// <summary>
    /// Ejecuta el teletransporte local inmediato sincronizando Rigidbody, Transforms, cámara y acumuladores de entrada.
    /// </summary>
    public void ExecuteLocalTeleport(Vector3 pos, Quaternion rot)
    {
        ResolveSyncTarget();

        if (_syncBody != null)
        {
            if (!_syncBody.isKinematic)
            {
                _syncBody.linearVelocity = Vector3.zero;
                _syncBody.angularVelocity = Vector3.zero;
            }
            _syncBody.position = pos;
            _syncBody.rotation = rot;
        }

        if (_syncTransform != null)
            _syncTransform.SetPositionAndRotation(pos, rot);

        transform.SetPositionAndRotation(pos, rot);

        if (_syncTransform != null && _syncTransform != transform)
        {
            _syncTransform.localPosition = Vector3.zero;
            _syncTransform.localRotation = Quaternion.identity;
        }

        if (_syncBody != null)
        {
            _syncBody.position = pos;
            _syncBody.rotation = rot;
        }

        Physics.SyncTransforms();

        if (IsOwner)
        {
            ResetLocalCameraToBody();
            StartCoroutine(ResetLocalCameraDeferred());

            var handler = GetComponentInChildren<PlayerInputHandler>();
            if (handler != null)
            {
                handler.ClearLook();
                handler.ClearTouchMove();
            }

            CapsuleArena.UI.Mobile.MobileTouchControls.ResetTouchTracking();

            if (_syncBody != null && !_syncBody.isKinematic)
                _syncBody.WakeUp();

            PublishPose();
        }
        else
        {
            _hasNetworkPose = true;
            ApplyPose(pos, rot, instant: true);
        }
    }

    /// <summary>
    /// Sincroniza la orientaciÃ³n de los controladores de cÃ¡mara locales con la rotaciÃ³n del cuerpo fÃ­sico.
    /// </summary>
    private void ResetLocalCameraToBody()
    {
        if (!IsOwner) return;

        var bodyRot = _syncTransform != null ? _syncTransform.rotation : transform.rotation;

        foreach (var cam in GetComponentsInChildren<CameraController>(true))
        {
            if (cam == null) continue;
            if (!cam.gameObject.activeInHierarchy) continue;
            cam.ResetLookToSpawn(bodyRot);
        }

        foreach (var bridge in GetComponentsInChildren<CinemachineInputBridge>(true))
        {
            if (bridge == null) continue;
            if (!bridge.gameObject.activeInHierarchy) continue;
            bridge.ResetLookToSpawn(bodyRot);
        }

        foreach (var mode in GetComponentsInChildren<CameraModeController>(true))
        {
            if (mode == null) continue;
            if (!mode.gameObject.activeInHierarchy) continue;
            mode.SnapToCurrentTarget();
        }
    }

    /// <summary>
    /// Desvincula los callbacks de cambio de valor al destruirse el objeto de red.
    /// </summary>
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

    /// <summary>
    /// Muestreo y transmisiÃ³n periÃ³dica de posiciÃ³n en LateUpdate para clientes propietarios,
    /// o interpolaciÃ³n suave hacia la pose recibida para proxies de rivales.
    /// </summary>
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

    /// <summary>
    /// Resuelve el transform y Rigidbody especÃ­fico de la cÃ¡psula fÃ­sica del jugador a sincronizar.
    /// </summary>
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

    /// <summary>
    /// EnvÃ­a la pose actual al servidor (vÃ­a ServerRpc si es cliente, o directa si es host).
    /// </summary>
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

    /// <summary>
    /// Aplica la posiciÃ³n y rotaciÃ³n recibidas por red aplicando interpolaciÃ³n suave.
    /// </summary>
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