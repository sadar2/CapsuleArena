using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PROPÓSITO:
/// Compuerta de aislamiento de entrada y replicador cinemático para la cápsula del jugador en sesiones Netcode.
/// Realiza dos funciones arquitectónicas críticas:
/// 1. Aislamiento de hardware local (<see cref="IsOwner"/>): Habilita cámaras, AudioListeners,
///    <see cref="PlayerInput"/> y scripts de gameplay exclusivamente en la instancia correspondiente al jugador local,
///    apagándolos en los clones remotos (proxies) de los rivales para prevenir conflictos de vista y mandos duplicados.
/// 2. Replicación de Pose: Publica periódicamente la posición y rotación del <see cref="Rigidbody"/> hacia el servidor
///    y aplica interpolación amortiguada exponencial (<see cref="interpolateSpeed"/>) en los proxies de los demás clientes.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al GameObject raíz de los prefabs de jugador en red (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="disableIfNotOwner"/>: Lista de Behaviours (e.g. <c>PlayerMotor</c>, <c>PlayerJump</c>, etc.)
///   que deben deshabilitarse de inmediato si esta máquina no es dueña del objeto.
/// - <see cref="NetworkObject"/>: Determina la propiedad mediante <see cref="NetworkBehaviour.IsOwner"/>.
/// - <see cref="PlayerMotor"/>: Localizado dinámicamente para identificar el transform y Rigidbody que se replica.
/// </summary>
public sealed class NetworkPlayerInputGate : NetworkBehaviour
{
    [Header("Disable these if NOT owner")]
    [Tooltip("Componentes de gameplay que se desactivan en clientes que no son propietarios de este jugador.")]
    [SerializeField] private Behaviour[] disableIfNotOwner;

    [Header("Transform sync (PlayerBody)")]
    [Tooltip("Velocidad de interpolación exponencial aplicada al actualizar la posición de proxies remotos.")]
    [SerializeField] private float interpolateSpeed = 18f;

    [Tooltip("Intervalo en segundos entre transmisiones sucesivas de la posición local hacia la red (~20 Hz).")]
    [SerializeField] private float sendInterval = 0.05f; // ~20 Hz

    // Sincronización de posición: los no-owners envían ServerRpc; el Host escribe directamente.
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
    private float _serverLastOwnerTeleportPoseTime = -10f;
    private Gameplay.Match.PlayerTeam _cachedTeam;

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
            if (!rootRb.isKinematic)
            {
                rootRb.linearVelocity = Vector3.zero;
                rootRb.angularVelocity = Vector3.zero;
            }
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

        // Crítico: PlayerInput en PlayerBody intenta emparejar periféricos al instanciar (antes del spawn).
        // Debe apagarse explícitamente en los proxies no propietarios.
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
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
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
    /// Desactiva cámaras huérfanas presentes en la escena pertenecientes a clones o jugadores desconectados.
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
    /// Espera 1-2 frames tras la activación para re-orientar la cámara hacia el frente del cuerpo del jugador.
    /// </summary>
    private System.Collections.IEnumerator ResetLocalCameraDeferred()
    {
        yield return null;
        ResetLocalCameraToBody();
        yield return null;
        ResetLocalCameraToBody();
    }

    /// <summary>
    /// Fuerza la transmisión inmediata de la posición y rotación hacia la red sin alterar la cámara local.
    /// </summary>
    public void PublishPoseImmediate()
    {
        if (!IsSpawned || !IsOwner || _syncTransform == null)
            return;
        PublishPose();
    }

    /// <summary>
    /// Ordena al propietario del avatar ejecutar un derribo autoritativo elegido por el Host durante el terremoto.
    /// </summary>
    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
    public void TriggerEarthquakeKnockdownRpc(float duration, float immunity)
    {
        if (!IsOwner)
            return;

        var driver = GetComponentInChildren<Gameplay.Match.Hazards.ArenaHazardPlayerDriver>(true);
        driver?.TriggerAuthoritativeKnockdown(duration, immunity);
    }

    /// <summary>
    /// Fuerza la transmisión inmediata de la posición y rotación hacia la red y resetea la cámara.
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
    /// Indica en el servidor si hubo un teletransporte reciente del jugador confirmado físicamente
    /// (orden del servidor o salto de pose válido del propietario), sin depender del RPC audiovisual.
    /// </summary>
    public bool HasRecentPhysicalTeleport(float windowSeconds)
    {
        float now = Time.unscaledTime;
        return (now - _serverLastHostTeleportTime) < windowSeconds
            || (now - _serverLastOwnerTeleportPoseTime) < windowSeconds;
    }

    /// <summary>
    /// Devuelve la posición más reciente confirmada físicamente para el watchdog del servidor,
    /// usando la última pose finita recibida del propietario en lugar de la pose interpolada con retraso.
    /// </summary>
    public Vector3 GetServerEvaluationPosition(Transform fallback)
    {
        if (IsServer && !IsOwner && _hasNetworkPose && IsFinite(_netPos.Value))
            return _netPos.Value;
        return fallback != null ? fallback.position : transform.position;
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
        var pt = ResolvePlayerTeam();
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

    /// <summary>
    /// Solicita al Host la recuperación autoritativa cuando el cliente propietario porta el balón,
    /// permitiendo liberar la posesión sin lanzamiento antes de teletransportar al jugador.
    /// </summary>
    [ServerRpc]
    public void RequestAuthoritativeRecoveryServerRpc(Vector3 reportedPos, ServerRpcParams rpcParams = default)
    {
        if (!IsSpawned || rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        if ((Time.unscaledTime - _serverLastHostTeleportTime) < 1.0f)
            return;

        if (Gameplay.Match.GameStateManager.IsFrozenNow
            || (Gameplay.Match.GameStateManager.Instance != null && Gameplay.Match.GameStateManager.Instance.IsPaused))
            return;

        var carry = GetComponentInChildren<PlayerBallCarry>(true);
        if (carry == null || !carry.IsHolding)
            return;

        var mgr = Gameplay.Match.PlayerRespawnManager.ResolveActive();
        var pt = ResolvePlayerTeam();
        if (mgr == null || pt == null)
            return;

        if (!mgr.TryGetPlayBounds(out float minX, out float maxX, out float minZ, out float maxZ))
            return;

        bool serverOut = mgr.IsOutOfBounds(GetServerEvaluationPosition(_syncTransform), minX, maxX, minZ, maxZ, 1.0f, -4.0f);
        if (!serverOut)
        {
            // Una posición no finita reportada por el cliente no se acepta por sí sola como prueba autoritativa
            if (!IsFinite(reportedPos))
                return;

            if (!mgr.IsOutOfBounds(reportedPos, minX, maxX, minZ, maxZ, 1.0f, -4.0f))
                return;

            if (_hasNetworkPose && IsFinite(_netPos.Value) && (_netPos.Value - reportedPos).sqrMagnitude > 144f)
                return;
        }

        mgr.RespawnPlayer(pt);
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

        var driver = GetComponentInChildren<Gameplay.Match.Hazards.ArenaHazardPlayerDriver>(true);
        if (driver != null)
        {
            driver.ClearKnockdownImmediate();
            driver.NotifyRespawnGrace(1.4f);
        }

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
            if (IsServer)
            {
                _netPos.Value = pos;
                _netRot.Value = rot;
            }
            ApplyPose(pos, rot, instant: true);
        }
    }

    /// <summary>
    /// Sincroniza la orientación de los controladores de cámara locales con la rotación del cuerpo físico.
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
    /// Muestreo y transmisión periódica de posición en LateUpdate para clientes propietarios,
    /// o interpolación suave hacia la pose recibida para proxies de rivales.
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
    /// Resuelve el transform y Rigidbody específico de la cápsula física del jugador a sincronizar.
    /// </summary>
    private Gameplay.Match.PlayerTeam ResolvePlayerTeam()
    {
        if (_cachedTeam == null)
            _cachedTeam = GetComponentInChildren<Gameplay.Match.PlayerTeam>(true);
        return _cachedTeam;
    }

    private void ResolveSyncTarget()
    {
        ResolvePlayerTeam();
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
    /// Envía la pose actual al servidor (vía ServerRpc si es cliente, o directa si es host).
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
        if (!IsFinite(pos) || !IsFinite(rot))
            return;

        var mgr = Gameplay.Match.PlayerRespawnManager.ResolveActive();
        var pt = ResolvePlayerTeam();
        if (mgr != null && pt != null && mgr.TryGetPlayBounds(out float minX, out float maxX, out float minZ, out float maxZ))
        {
            bool wasOutOfBounds = _hasNetworkPose
                && mgr.IsOutOfBounds(_netPos.Value, minX, maxX, minZ, maxZ, 1.0f, -4.0f);

            // Confirmación física: únicamente si venía de fuera de límites y aterriza en su punto de spawn
            if (wasOutOfBounds
                && !mgr.IsOutOfBounds(pos, minX, maxX, minZ, maxZ, 1.0f, -4.0f)
                && mgr.TryGetExpectedSpawnPosition(pt, out Vector3 expectedSpawn)
                && (pos - expectedSpawn).sqrMagnitude <= 0.25f)
            {
                _serverLastOwnerTeleportPoseTime = Time.unscaledTime;
                ApplyPose(pos, rot, instant: true);
            }
        }

        _netPos.Value = pos;
        _netRot.Value = rot;
        _hasNetworkPose = true;
    }

    private static bool IsFinite(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    private static bool IsFinite(Quaternion q)
    {
        return float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);
    }

    /// <summary>
    /// Aplica la posición y rotación recibidas por red aplicando interpolación suave.
    /// </summary>
    private void ApplyPose(Vector3 targetPos, Quaternion targetRot, bool instant)
    {
        if (!IsFinite(targetPos) || !IsFinite(targetRot) || _syncTransform == null)
            return;

        if (!IsFinite(_syncTransform.position) || (_syncBody != null && !IsFinite(_syncBody.position)))
            instant = true;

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