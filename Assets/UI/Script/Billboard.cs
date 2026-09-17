using UnityEngine;

public class Billboard : MonoBehaviour
{
    private Transform mainCameraTransform;
    void Start()
    {
        if (Camera.main != null)
            mainCameraTransform = Camera.main.transform;
    }
    void LateUpdate()
    {
        if (mainCameraTransform != null)
        {
            // Hace que el sprite mire en la misma dirección que la cámara
            transform.forward = mainCameraTransform.forward;
        }
    }
}
