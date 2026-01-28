using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class FootTrigger : MonoBehaviour
{
    [Tooltip("Capas que se consideran suelo.")]
    [SerializeField] private LayerMask groundMask = ~0;

    private PlayerMotor playerMotor;
    private readonly HashSet<Collider> groundColliders = new HashSet<Collider>();

    private void Awake()
    {
        playerMotor = GetComponentInParent<PlayerMotor>();
        // Asegurar que el collider está como trigger (no obligatorio, pero recomendado)
        var col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            Debug.LogWarning($"{nameof(FootTrigger)}: Collider no está en modo Trigger. Activando isTrigger automáticamente.", this);
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsInGroundMask(other.gameObject.layer))
            return;

        // Ignorar colisiones con triggers para evitar dobles contadores de trigger si se desea
        if (other.isTrigger)
            return;

        if (groundColliders.Add(other))
        {
            playerMotor?.SetGrounded(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsInGroundMask(other.gameObject.layer))
            return;

        if (other.isTrigger)
            return;

        if (groundColliders.Remove(other) && groundColliders.Count == 0)
        {
            playerMotor?.SetGrounded(false);
        }
    }

    private bool IsInGroundMask(int layer)
    {
        return (groundMask & (1 << layer)) != 0;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        var col = GetComponent<Collider>();
        if (col is SphereCollider sc)
        {
            Gizmos.DrawWireSphere(transform.TransformPoint(sc.center), sc.radius * transform.lossyScale.x);
        }
        else
        {
            // Marcador genérico en la posición del objeto
            Gizmos.DrawWireSphere(transform.position, 0.15f);
        }
    }
#endif
}
