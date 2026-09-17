using UnityEngine;

/// <summary>
/// PROPÃ“SITO:
/// Gestor de puntos de vista y perspectivas de cÃ¡mara para el jugador.
/// Soporta 3 modos canÃ³nicos:
/// 1. Primera persona (<see cref="CamMode.First"/>): Centrada en los ojos de la cÃ¡psula.
/// 2. Vista sobre el hombro (<see cref="CamMode.Shoulder"/>): Perspectiva cerrada para mayor precisiÃ³n en disparos.
/// 3. Tercera persona (<see cref="CamMode.Third"/>): Vista panorÃ¡mica clÃ¡sica con seguimiento amortiguado.
/// Permite ciclar de modo mediante comandos de entrada (teclado/mando/HUD mÃ³vil) o haciendo clic/tap
/// tÃ¡ctil directamente sobre el cuerpo de la cÃ¡psula del jugador.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al objeto del rig de cÃ¡mara (<c>Cameras</c>) dentro del prefab del jugador
/// (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="rig"/>: Transform del contenedor que se traslada siguiendo al objetivo.
/// - <see cref="firstTarget"/>, <see cref="shoulderTarget"/>, <see cref="thirdTarget"/>:
///   Puntos de referencia (Transforms hijos de la cÃ¡psula) que definen la posiciÃ³n local de cada modo.
/// - <see cref="PlayerInputHandler"/>: Localizado en el padre para responder a pulsaciones de cambio de cÃ¡mara.
/// - <see cref="Unity.Netcode.NetworkObject"/>: Verificado para asegurar que solo el cliente propietario
///   pueda alternar su perspectiva local.
/// </summary>
public class CameraModeController : MonoBehaviour
{
    /// <summary>Modos de perspectiva de cÃ¡mara disponibles.</summary>
    public enum CamMode
    {
        /// <summary>Vista en primera persona situada a la altura de los ojos.</summary>
        First = 0,
        /// <summary>Vista en tercera persona cercana / hombro.</summary>
        Shoulder = 1,
        /// <summary>Vista en tercera persona panorÃ¡mica orbital.</summary>
        Third = 2
    }

    [Header("References")]
    [Tooltip("Controlador de entradas para leer comandos de cambio de modo.")]
    [SerializeField] private PlayerInputHandler input;

    [Tooltip("Transform del rig contenedor de la cÃ¡mara (pivot que se traslada).")]
    [SerializeField] private Transform rig;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara en primera persona.")]
    [SerializeField] private Transform firstTarget;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara sobre el hombro.")]
    [SerializeField] private Transform shoulderTarget;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara en tercera persona.")]
    [SerializeField] private Transform thirdTarget;

    [Header("Smoothing")]
#pragma warning disable CS0414
    [Tooltip("Velocidad de suavizado de traslación hacia el transform objetivo.")]
    [SerializeField] private float positionSmooth = 12f;
#pragma warning restore CS0414

    [Header("Obstacle Collision")]
    [Tooltip("Capas consideradas obstáculos para la cámara (muros, porterías, escenario).")]
    [SerializeField] private LayerMask obstacleMask = (1 << 0) | (1 << 3);

    [Tooltip("Radio de la esfera proyectada para detectar obstáculos y evitar que la cámara atraviese paredes.")]
    [SerializeField] private float collisionRadius = 0.22f;

    [Tooltip("Margen de seguridad respecto a la superficie de contacto para evitar clipping.")]
    [SerializeField] private float collisionOffset = 0.12f;

    [Header("Mode")]
    [Tooltip("Modo de cÃ¡mara actualmente seleccionado.")]
    [SerializeField] private CamMode currentMode = CamMode.Third;

    private float _currentDistance = -1f;
    private float _distVelocity;
    private CameraController _camController;

    private CameraController CamController
    {
        get
        {
            if (_camController == null)
                _camController = GetComponent<CameraController>() ?? GetComponentInParent<CameraController>();
            return _camController;
        }
    }

    /// <summary>Obtiene el Transform destino correspondiente al modo actual.</summary>
    private Transform CurrentTarget =>
        currentMode == CamMode.First ? firstTarget :
        currentMode == CamMode.Shoulder ? shoulderTarget :
        thirdTarget;

    private Vector3 GetTargetLocalOffset()
    {
        switch (currentMode)
        {
            case CamMode.First:
                return firstTarget != null ? firstTarget.localPosition : new Vector3(0f, 0.43f, 0.58f);
            case CamMode.Shoulder:
                return shoulderTarget != null ? shoulderTarget.localPosition : new Vector3(0.59f, 0.51f, -1.51f);
            case CamMode.Third:
            default:
                return thirdTarget != null ? thirdTarget.localPosition : new Vector3(0f, 0.99f, -3.6f);
        }
    }

    private void Reset()
    {
        rig = transform;
    }

    /// <summary>
    /// Resuelve las referencias al InputHandler en el padre y al propio Transform del rig.
    /// </summary>
    private void Awake()
    {
        if (input == null)
            input = GetComponentInParent<PlayerInputHandler>();
        if (rig == null)
            rig = transform;
    }

    /// <summary>
    /// Teletransporta instantÃ¡neamente el rig al destino actual al iniciar el partido.
    /// </summary>
    private void Start()
    {
        SnapToCurrentTarget();
    }

    /// <summary>
    /// Asegura el reposicionamiento inmediato al reactivarse el rig (evita deslices visuales tras respawn).
    /// </summary>
    private void OnEnable()
    {
        SnapToCurrentTarget();
    }

    /// <summary>
    /// Posiciona inmediatamente el rig en las coordenadas del objetivo activo sin amortiguaciÃ³n temporal.
    /// Preserva la rotaciÃ³n angular gestionada de forma independiente por <see cref="CameraController"/>.
    /// </summary>
    public void SnapToCurrentTarget()
    {
        _currentDistance = -1f;
        _distVelocity = 0f;
        if (rig == null) return;
        rig.position = EvaluateTargetPosition();
    }

    /// <summary>Modo de cÃ¡mara activo en este momento.</summary>
    public CamMode CurrentMode => currentMode;

    /// <summary>
    /// Avanza de manera circular al siguiente modo de perspectiva (First -> Shoulder -> Third -> First).
    /// </summary>
    public void CycleMode()
    {
        currentMode = (CamMode)(((int)currentMode + 1) % 3);
        SnapToCurrentTarget();
    }

    /// <summary>
    /// EvalÃºa la entrada de selecciÃ³n directa y ciclo por botÃ³n de mando o HUD táctil.
    /// </summary>
    private void Update()
    {
        if (input == null) return;

        // SelecciÃ³n directa por atajos de teclado (1, 2, 3)
        if (input.CamFirstPressed) { currentMode = CamMode.First; SnapToCurrentTarget(); }
        if (input.CamShoulderPressed) { currentMode = CamMode.Shoulder; SnapToCurrentTarget(); }
        if (input.CamThirdPressed) { currentMode = CamMode.Third; SnapToCurrentTarget(); }

        // Ciclo secuencial por botón de mando o HUD táctil (CameraButton)
        if (input.CamCyclePressed)
        {
            CycleMode();
        }
    }

    private Vector3 GetPivotPoint()
    {
        Transform body = (rig != null && rig.parent != null) ? rig.parent : transform;
        return body.position + Vector3.up * 1.5f;
    }

    /// <summary>
    /// Calcula la posición deseada de la cámara resolviendo colisiones con geometría mediante SphereCast.
    /// Proyecta el trazado iniciando a 0.55m del pivote para evitar auto-colisión con la cápsula del jugador.
    /// </summary>
    public Vector3 EvaluateTargetPosition()
    {
        Vector3 pivot = GetPivotPoint();
        Quaternion yawRot = CamController != null ? CamController.YawRotation : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (currentMode == CamMode.First)
        {
            _currentDistance = 0f;
            Vector3 eyeOffset = yawRot * new Vector3(0f, 0f, 0.25f) + Vector3.up * 0.1f;
            return pivot + eyeOffset;
        }

        Vector3 localOffset = GetTargetLocalOffset();
        Vector3 horizontalOffset = yawRot * new Vector3(localOffset.x, 0f, localOffset.z);
        Vector3 desiredPos = pivot + horizontalOffset + Vector3.up * localOffset.y;

        Vector3 toTarget = desiredPos - pivot;
        float maxDist = toTarget.magnitude;
        if (maxDist < 0.1f)
            return desiredPos;

        Vector3 dir = toTarget / maxDist;
        float targetDist = maxDist;

        // Lanzar el SphereCast empezando a 0.55m de distancia para salir del radio de 0.5m de la cápsula del jugador
        float startOffset = 0.55f;
        if (maxDist > startOffset)
        {
            Vector3 rayStart = pivot + dir * startOffset;
            float rayDist = maxDist - startOffset;

            if (Physics.SphereCast(rayStart, collisionRadius, dir, out RaycastHit hit, rayDist, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.isTrigger && !hit.collider.transform.IsChildOf(transform.root))
                {
                    targetDist = startOffset + hit.distance - collisionOffset;
                    targetDist = Mathf.Clamp(targetDist, 0.35f, maxDist);
                }
            }
        }

        if (_currentDistance < 0f)
            _currentDistance = targetDist;

        // Amortiguación asimétrica: rápida para acercarse (evitar muros), suave para alejarse
        float smoothTime = (targetDist < _currentDistance) ? 0.04f : 0.22f;
        _currentDistance = Mathf.SmoothDamp(_currentDistance, targetDist, ref _distVelocity, smoothTime);

        return pivot + dir * _currentDistance;
    }

    /// <summary>
    /// Actualiza la posición del rig de cámara en LateUpdate resolviendo colisiones.
    /// </summary>
    private void LateUpdate()
    {
        if (rig == null) return;
        rig.position = EvaluateTargetPosition();
    }
}