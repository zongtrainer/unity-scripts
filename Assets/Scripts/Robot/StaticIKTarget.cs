using UnityEngine;

/// <summary>
/// Static IK Target that doesn't move with camera
/// Only for testing IK solver behavior
/// </summary>
public class StaticIKTarget : MonoBehaviour
{
    [Header("Manual Position Control")]
    [SerializeField] private Vector3 targetPosition = new Vector3(0.3f, 1.5f, 0.3f);
    [SerializeField] private bool updatePosition = false;
    
    void Start()
    {
        // Set initial position
        transform.position = targetPosition;
    }
    
    void Update()
    {
        // Only update if flag is set (for testing)
        if (updatePosition)
        {
            transform.position = targetPosition;
            updatePosition = false;
        }
    }
    
    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 0.05f);
        
        // Draw axes
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.right * 0.1f);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up * 0.1f);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(transform.position, transform.forward * 0.1f);
    }
}