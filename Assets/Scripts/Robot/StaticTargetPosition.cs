using UnityEngine;

/// <summary>
/// Keeps TargetTransform at a fixed position regardless of camera movement
/// This component ensures the target doesn't move with camera or keyboard input
/// </summary>
public class StaticTargetPosition : MonoBehaviour
{
    [Header("Fixed Target Position")]
    [Tooltip("The fixed position for the target")]
    public Vector3 fixedPosition = new Vector3(0.3f, 2.0f, 0.3f);
    
    [Header("Position Limits")]
    public float maxReachDistance = 1.3f;
    public float minHeight = 0.5f;
    public float maxHeight = 2.5f;
    
    void Start()
    {
        // Set initial position
        transform.position = fixedPosition;
        Debug.Log($"[StaticTargetPosition] Target set to fixed position: {fixedPosition}");
    }
    
    void Update()
    {
        // Always keep the target at the fixed position
        // This prevents any other scripts from moving it
        if (transform.position != fixedPosition)
        {
            transform.position = fixedPosition;
        }
    }
    
    void OnValidate()
    {
        // Clamp values in editor
        fixedPosition.y = Mathf.Clamp(fixedPosition.y, minHeight, maxHeight);
        
        // Limit horizontal reach
        Vector3 horizontal = new Vector3(fixedPosition.x, 0, fixedPosition.z);
        if (horizontal.magnitude > maxReachDistance)
        {
            horizontal = horizontal.normalized * maxReachDistance;
            fixedPosition.x = horizontal.x;
            fixedPosition.z = horizontal.z;
        }
    }
    
    [ContextMenu("Reset to Default")]
    public void ResetToDefault()
    {
        fixedPosition = new Vector3(0.3f, 2.0f, 0.3f);
        transform.position = fixedPosition;
        Debug.Log("[StaticTargetPosition] Reset to default position");
    }
}