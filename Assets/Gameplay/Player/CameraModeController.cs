using UnityEngine;

public class CameraModeController : MonoBehaviour
{
    public enum CamMode { First = 0, Shoulder = 1, Third = 2 }

    [Header("References")]
    [SerializeField] private PlayerInputHandler input;
    [SerializeField] private Transform rig;              // el objeto "Cameras" (pivot que se mueve)
    [SerializeField] private Transform firstTarget;      // FirstPerson transform
    [SerializeField] private Transform shoulderTarget;   // ShoulderPerson transform
    [SerializeField] private Transform thirdTarget;      // ThirdPerson transform

    [Header("Smoothing")]
    [SerializeField] private float positionSmooth = 12f;
    [SerializeField] private float rotationSmooth = 12f;

    [Header("Mode")]
    [SerializeField] private CamMode currentMode = CamMode.Third;

    private Transform CurrentTarget =>
        currentMode == CamMode.First ? firstTarget :
        currentMode == CamMode.Shoulder ? shoulderTarget :
        thirdTarget;

    private void Reset()
    {
        rig = transform;
    }

    private void Awake()
    {
        if (input == null)
            input = GetComponentInParent<PlayerInputHandler>();
        if (rig == null)
            rig = transform;
    }

    private void Start() {
        SnapToCurrentTarget();
    }

    private void OnEnable()
    {
        SnapToCurrentTarget();
    }

    public void SnapToCurrentTarget()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;
        rig.position = target.position;
        // No pisar yaw del CameraController: solo posicion del follow.
    }

    private void Update()
    {
        if (input == null) return;

        // Selecci�n directa por teclado
        if (input.CamFirstPressed) currentMode = CamMode.First;
        if (input.CamShoulderPressed) currentMode = CamMode.Shoulder;
        if (input.CamThirdPressed) currentMode = CamMode.Third;

        // Ciclo por gamepad (North)
        if (input.CamCyclePressed)
        {
            currentMode = (CamMode)(((int)currentMode + 1) % 3);
        }
    }

    private void LateUpdate()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;

        float posT = 1f - Mathf.Exp(-positionSmooth * Time.deltaTime);
        rig.position = Vector3.Lerp(rig.position, target.position, posT);

        // NO tocar rotaci�n aqu�, la lleva CameraController
    }
}
