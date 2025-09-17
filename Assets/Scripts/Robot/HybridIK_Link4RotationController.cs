using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;

/// <summary>
/// RB10 로봇의 link4 회전을 제어하는 독립적인 컨트롤러
/// namespace 의존성 없이 작동하는 안정적인 버전
/// </summary>
public class HybridIK_Link4RotationController : MonoBehaviour
{
    [Header("Target Configuration")]
    [Tooltip("IK Target Transform to track")]
    public Transform ikTarget;
    
    [Tooltip("Link4 Transform to control")]
    public Transform link4Transform;
    
    [Tooltip("Link5 Transform (fixed joint)")]
    public Transform link5Transform;
    
    [Header("Rotation Settings")]
    [Tooltip("Enable rotation inversion")]
    public bool enableInversion = true;
    
    [Tooltip("Inversion settings for each axis")]
    public Vector3 inversionMultiplier = new Vector3(-1f, 0f, 0f);
    
    [Tooltip("Response sensitivity")]
    [Range(0.1f, 10f)]
    public float responseSensitivity = 1f;
    
    [Tooltip("Smoothing factor")]
    [Range(0f, 1f)]
    public float smoothing = 0.3f;
    
    [Header("Advanced Options")]
    [Tooltip("Update mode")]
    public UpdateMode updateMode = UpdateMode.LateUpdate;
    
    [Tooltip("Use local rotation")]
    public bool useLocalRotation = true;
    
    [Tooltip("Apply compensation to child joints")]
    public bool compensateChildJoints = false;
    
    [Header("Debug")]
    public bool debugMode = false;
    public bool showGizmos = false;
    
    public enum UpdateMode
    {
        Update,
        LateUpdate,
        FixedUpdate
    }
    
    // Runtime variables
    private Vector3 lastTargetPosition;
    private Quaternion lastLink4Rotation;
    private Quaternion targetRotation;
    private bool isInitialized = false;
    
    // IK System reference (found dynamically)
    private Component ikSystem;
    private MethodInfo updateIKMethod;
    private FieldInfo targetTransformField;
    
    void Start()
    {
        StartCoroutine(Initialize());
    }
    
    IEnumerator Initialize()
    {
        // Wait for other components to initialize
        yield return new WaitForSeconds(0.1f);
        
        // Auto-find components if not assigned
        if (!AutoFindComponents())
        {
            Debug.LogError("[Link4RotationController] Failed to find required components!");
            enabled = false;
            yield break;
        }
        
        // Find IK system component
        FindIKSystem();
        
        // Initialize tracking variables
        if (ikTarget != null)
        {
            lastTargetPosition = ikTarget.position;
        }
        
        if (link4Transform != null)
        {
            lastLink4Rotation = useLocalRotation ? 
                link4Transform.localRotation : 
                link4Transform.rotation;
        }
        
        isInitialized = true;
        Debug.Log("[Link4RotationController] Initialization complete!");
    }
    
    bool AutoFindComponents()
    {
        // Find robot root
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            robot = GameObject.Find("RB10");
        }
        
        if (robot != null)
        {
            // Find link4
            if (link4Transform == null)
            {
                link4Transform = FindChildRecursive(robot.transform, "link4");
            }
            
            // Find link5
            if (link5Transform == null && link4Transform != null)
            {
                link5Transform = FindChildRecursive(robot.transform, "link5");
            }
        }
        
        // Find IK target
        if (ikTarget == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj == null)
            {
                targetObj = GameObject.Find("IKTarget");
            }
            if (targetObj != null)
            {
                ikTarget = targetObj.transform;
            }
        }
        
        // Validate
        bool success = (link4Transform != null && ikTarget != null);
        
        if (debugMode)
        {
            Debug.Log($"[Link4RotationController] Component search results:");
            Debug.Log($"  - Link4: {(link4Transform != null ? "Found" : "Not found")}");
            Debug.Log($"  - Link5: {(link5Transform != null ? "Found" : "Not found")}");
            Debug.Log($"  - IK Target: {(ikTarget != null ? "Found" : "Not found")}");
        }
        
        return success;
    }
    
    void FindIKSystem()
    {
        // Search for any IK system component
        Component[] allComponents = FindObjectsOfType<Component>();
        
        foreach (var comp in allComponents)
        {
            if (comp == null) continue;
            
            string typeName = comp.GetType().Name;
            if (typeName.Contains("HybridIK") || typeName.Contains("IK"))
            {
                // Check if it has required fields/methods
                var type = comp.GetType();
                var hasTarget = type.GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) != null ||
                               type.GetProperty("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) != null;
                
                if (hasTarget)
                {
                    ikSystem = comp;
                    targetTransformField = type.GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    
                    if (debugMode)
                    {
                        Debug.Log($"[Link4RotationController] Found IK system: {typeName}");
                    }
                    break;
                }
            }
        }
    }
    
    void Update()
    {
        if (!isInitialized || !enableInversion) return;
        if (updateMode != UpdateMode.Update) return;
        
        ProcessRotation();
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableInversion) return;
        if (updateMode != UpdateMode.LateUpdate) return;
        
        ProcessRotation();
    }
    
    void FixedUpdate()
    {
        if (!isInitialized || !enableInversion) return;
        if (updateMode != UpdateMode.FixedUpdate) return;
        
        ProcessRotation();
    }
    
    void ProcessRotation()
    {
        if (ikTarget == null || link4Transform == null) return;
        
        // Calculate target movement
        Vector3 currentTargetPos = ikTarget.position;
        Vector3 targetDelta = currentTargetPos - lastTargetPosition;
        
        // Focus on Y-axis movement for the inversion
        float yDelta = targetDelta.y;
        
        if (Mathf.Abs(yDelta) > 0.0001f)
        {
            // Calculate rotation adjustment
            Vector3 rotationAdjustment = Vector3.zero;
            
            // Apply inversion based on Y movement
            // When target goes up (Y+), we want link4 to look down (X+)
            // When target goes down (Y-), we want link4 to look up (X-)
            rotationAdjustment.x = yDelta * inversionMultiplier.x * responseSensitivity * 100f;
            rotationAdjustment.y = yDelta * inversionMultiplier.y * responseSensitivity * 100f;
            rotationAdjustment.z = yDelta * inversionMultiplier.z * responseSensitivity * 100f;
            
            // Get current rotation
            Quaternion currentRotation = useLocalRotation ? 
                link4Transform.localRotation : 
                link4Transform.rotation;
            
            // Apply adjustment
            Quaternion adjustedRotation = currentRotation * Quaternion.Euler(rotationAdjustment);
            
            // Apply smoothing
            Quaternion finalRotation = Quaternion.Slerp(currentRotation, adjustedRotation, 1f - smoothing);
            
            // Set rotation
            if (useLocalRotation)
            {
                link4Transform.localRotation = finalRotation;
            }
            else
            {
                link4Transform.rotation = finalRotation;
            }
            
            // Compensate child joints if needed
            if (compensateChildJoints && link5Transform != null)
            {
                CompensateChildRotation(rotationAdjustment * -0.5f);
            }
            
            if (debugMode)
            {
                Debug.Log($"[Link4RotationController] Y Delta: {yDelta:F4}, Rotation Adjustment X: {rotationAdjustment.x:F2}");
            }
        }
        
        // Update tracking variables
        lastTargetPosition = currentTargetPos;
        lastLink4Rotation = useLocalRotation ? 
            link4Transform.localRotation : 
            link4Transform.rotation;
    }
    
    void CompensateChildRotation(Vector3 compensation)
    {
        // Find link6 if needed
        Transform link6 = null;
        if (link5Transform != null)
        {
            link6 = FindChildRecursive(link5Transform.parent, "link6");
        }
        
        if (link6 != null)
        {
            Quaternion compensationRotation = Quaternion.Euler(compensation);
            if (useLocalRotation)
            {
                link6.localRotation = link6.localRotation * compensationRotation;
            }
            else
            {
                link6.rotation = link6.rotation * compensationRotation;
            }
        }
    }
    
    Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent == null) return null;
        
        foreach (Transform child in parent)
        {
            if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
            
            Transform found = FindChildRecursive(child, name);
            if (found != null)
            {
                return found;
            }
        }
        
        return null;
    }
    
    void OnDrawGizmos()
    {
        if (!showGizmos) return;
        
        // Draw link4 orientation
        if (link4Transform != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(link4Transform.position, 0.03f);
            
            // Draw axes
            DrawAxis(link4Transform, 0.15f);
        }
        
        // Draw target
        if (ikTarget != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(ikTarget.position, 0.04f);
            
            // Draw movement indicator
            if (Application.isPlaying && isInitialized)
            {
                Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
                Gizmos.DrawLine(lastTargetPosition, ikTarget.position);
            }
        }
        
        // Draw link5 if fixed
        if (link5Transform != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(link5Transform.position, Vector3.one * 0.02f);
        }
    }
    
    void DrawAxis(Transform t, float size)
    {
        if (t == null) return;
        
        // X axis - Red
        Gizmos.color = Color.red;
        Gizmos.DrawRay(t.position, t.right * size);
        
        // Y axis - Green
        Gizmos.color = Color.green;
        Gizmos.DrawRay(t.position, t.up * size);
        
        // Z axis - Blue
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(t.position, t.forward * size);
    }
    
    // Public methods for runtime control
    
    [ContextMenu("Toggle Inversion")]
    public void ToggleInversion()
    {
        enableInversion = !enableInversion;
        Debug.Log($"[Link4RotationController] Inversion: {enableInversion}");
    }
    
    [ContextMenu("Reset to Defaults")]
    public void ResetToDefaults()
    {
        inversionMultiplier = new Vector3(-1f, 0f, 0f);
        responseSensitivity = 1f;
        smoothing = 0.3f;
        Debug.Log("[Link4RotationController] Reset to default values");
    }
    
    [ContextMenu("Test Rotation")]
    public void TestRotation()
    {
        if (link4Transform != null)
        {
            Vector3 testRotation = new Vector3(10f, 0f, 0f);
            link4Transform.Rotate(testRotation);
            Debug.Log($"[Link4RotationController] Applied test rotation: {testRotation}");
        }
    }
    
    // Properties for external access
    
    public bool IsInitialized => isInitialized;
    
    public float YDelta
    {
        get
        {
            if (!isInitialized || ikTarget == null) return 0f;
            return ikTarget.position.y - lastTargetPosition.y;
        }
    }
    
    public Vector3 CurrentLink4Rotation
    {
        get
        {
            if (link4Transform == null) return Vector3.zero;
            return useLocalRotation ? 
                link4Transform.localEulerAngles : 
                link4Transform.eulerAngles;
        }
    }
}