using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

/// <summary>
/// _HybridIK의 회전 계산을 직접 패치하는 컴포넌트
/// LateUpdate보다 늦게 실행되어 IK 계산 결과를 수정
/// </summary>
[DefaultExecutionOrder(1000)] // Execute after IK
public class HybridIK_DirectPatcher : MonoBehaviour
{
    [Header("=== Target Settings ===")]
    [Tooltip("Link4 Transform to patch")]
    public Transform link4Transform;
    
    [Tooltip("IK Target Transform")]
    public Transform ikTarget;
    
    [Header("=== Inversion Settings ===")]
    [Tooltip("Enable rotation patching")]
    public bool enablePatching = true;
    
    [Tooltip("Inversion strength for X axis")]
    [Range(-2f, 2f)]
    public float inversionStrengthX = -1f;
    
    [Tooltip("Response multiplier")]
    [Range(0.1f, 10f)]
    public float responseMultiplier = 1f;
    
    [Tooltip("Smoothing")]
    [Range(0f, 1f)]
    public float smoothing = 0.2f;
    
    [Header("=== Advanced Options ===")]
    [Tooltip("Use accumulated rotation")]
    public bool useAccumulatedRotation = true;
    
    [Tooltip("Max rotation per frame")]
    public float maxRotationPerFrame = 5f;
    
    [Tooltip("Dead zone for Y movement")]
    public float deadZone = 0.0001f;
    
    [Header("=== Debug Info ===")]
    [SerializeField] private bool showDebugInfo = true;
    [SerializeField] private float lastTargetY;
    [SerializeField] private float currentTargetY;
    [SerializeField] private float yDelta;
    [SerializeField] private float accumulatedRotation;
    [SerializeField] private Vector3 originalRotation;
    [SerializeField] private Vector3 patchedRotation;
    
    // Private members
    private Component ikComponent;
    private bool isInitialized = false;
    private Quaternion targetRotation;
    private Quaternion smoothedRotation;
    private float rotationVelocity = 0f;
    
    // Tracking for proper delta calculation
    private bool firstFrame = true;
    private Vector3 initialLink4Rotation;
    
    void Awake()
    {
        // Find IK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && 
                (comp.GetType().Name == "_HybridIK" || 
                 comp.GetType().Name.Contains("HybridIK")))
            {
                ikComponent = comp;
                break;
            }
        }
        
        // Auto-find components
        AutoFindComponents();
    }
    
    void Start()
    {
        StartCoroutine(DelayedInitialize());
    }
    
    IEnumerator DelayedInitialize()
    {
        // Wait for IK to initialize
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(0.1f);
        
        // Final setup
        if (link4Transform != null)
        {
            initialLink4Rotation = link4Transform.localEulerAngles;
            smoothedRotation = link4Transform.localRotation;
        }
        
        if (ikTarget != null)
        {
            lastTargetY = ikTarget.position.y;
            currentTargetY = lastTargetY;
        }
        
        isInitialized = true;
        firstFrame = true;
        
        Debug.Log($"[DirectPatcher] Initialized. Link4: {(link4Transform != null ? "Found" : "Missing")}, Target: {(ikTarget != null ? "Found" : "Missing")}");
    }
    
    void AutoFindComponents()
    {
        // Find robot
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            robot = GameObject.Find("RB10");
        }
        
        // Find link4
        if (link4Transform == null && robot != null)
        {
            link4Transform = FindDeepChild(robot.transform, "link4");
        }
        
        // Find IK target
        if (ikTarget == null)
        {
            // Try to get from IK component
            if (ikComponent != null)
            {
                var field = ikComponent.GetType().GetField("targetTransform",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    ikTarget = field.GetValue(ikComponent) as Transform;
                }
            }
            
            // Try to find manually
            if (ikTarget == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    ikTarget = targetObj.transform;
                }
            }
        }
    }
    
    // Execute after all other updates
    void LateUpdate()
    {
        if (!isInitialized || !enablePatching) return;
        if (link4Transform == null || ikTarget == null) return;
        
        // Skip first frame to establish baseline
        if (firstFrame)
        {
            firstFrame = false;
            lastTargetY = ikTarget.position.y;
            return;
        }
        
        // Calculate Y delta
        currentTargetY = ikTarget.position.y;
        yDelta = currentTargetY - lastTargetY;
        
        // Store original rotation
        originalRotation = link4Transform.localEulerAngles;
        
        // Apply patching if there's significant Y movement
        if (Mathf.Abs(yDelta) > deadZone)
        {
            ApplyRotationPatch();
        }
        
        // Store patched rotation
        patchedRotation = link4Transform.localEulerAngles;
        
        // Update tracking
        lastTargetY = currentTargetY;
    }
    
    void ApplyRotationPatch()
    {
        // Calculate desired rotation change
        // When target goes UP (positive Y), we want link4 to look DOWN (positive X rotation)
        // When target goes DOWN (negative Y), we want link4 to look UP (negative X rotation)
        float rotationChange = yDelta * inversionStrengthX * responseMultiplier * 100f;
        
        // Clamp rotation change
        rotationChange = Mathf.Clamp(rotationChange, -maxRotationPerFrame, maxRotationPerFrame);
        
        // Update accumulated rotation if using it
        if (useAccumulatedRotation)
        {
            accumulatedRotation += rotationChange;
            accumulatedRotation = Mathf.Clamp(accumulatedRotation, -90f, 90f);
        }
        
        // Get current rotation
        Vector3 currentEuler = link4Transform.localEulerAngles;
        
        // Apply the patch
        if (useAccumulatedRotation)
        {
            // Use accumulated rotation from initial position
            currentEuler.x = initialLink4Rotation.x + accumulatedRotation;
        }
        else
        {
            // Direct application
            currentEuler.x += rotationChange;
        }
        
        // Create target rotation
        targetRotation = Quaternion.Euler(currentEuler);
        
        // Apply smoothing
        if (smoothing > 0)
        {
            smoothedRotation = Quaternion.Slerp(
                link4Transform.localRotation,
                targetRotation,
                1f - smoothing
            );
            link4Transform.localRotation = smoothedRotation;
        }
        else
        {
            link4Transform.localRotation = targetRotation;
        }
        
        // Debug output
        if (showDebugInfo && Mathf.Abs(yDelta) > 0.001f)
        {
            Debug.Log($"[DirectPatcher] Y Delta: {yDelta:F4}, Rotation Change: {rotationChange:F2}, Accumulated: {accumulatedRotation:F2}");
        }
    }
    
    Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                return child;
            
            Transform found = FindDeepChild(child, name);
            if (found != null)
                return found;
        }
        return null;
    }
    
    void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;
        
        // Draw link4 state
        if (link4Transform != null)
        {
            Gizmos.color = enablePatching ? Color.green : Color.red;
            Gizmos.DrawWireSphere(link4Transform.position, 0.05f);
            
            // Draw rotation direction
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.2f);
            
            #if UNITY_EDITOR
            // Show rotation info
            UnityEditor.Handles.Label(
                link4Transform.position + Vector3.up * 0.1f,
                $"X: {patchedRotation.x:F1}° (Δ: {accumulatedRotation:F1}°)"
            );
            #endif
        }
        
        // Draw target Y movement
        if (ikTarget != null && Mathf.Abs(yDelta) > 0.001f)
        {
            Gizmos.color = yDelta > 0 ? Color.green : Color.red;
            Vector3 start = new Vector3(ikTarget.position.x, lastTargetY, ikTarget.position.z);
            Gizmos.DrawLine(start, ikTarget.position);
        }
    }
    
    // Context menu functions
    
    [ContextMenu("Reset Accumulated Rotation")]
    public void ResetAccumulatedRotation()
    {
        accumulatedRotation = 0f;
        if (link4Transform != null)
        {
            initialLink4Rotation = link4Transform.localEulerAngles;
        }
        Debug.Log("[DirectPatcher] Accumulated rotation reset");
    }
    
    [ContextMenu("Toggle Patching")]
    public void TogglePatching()
    {
        enablePatching = !enablePatching;
        Debug.Log($"[DirectPatcher] Patching: {enablePatching}");
    }
    
    [ContextMenu("Test Rotation Up")]
    public void TestRotationUp()
    {
        if (link4Transform != null)
        {
            Vector3 rot = link4Transform.localEulerAngles;
            rot.x += 10f;
            link4Transform.localRotation = Quaternion.Euler(rot);
            Debug.Log($"[DirectPatcher] Test rotation applied: +10° (now {rot.x:F1}°)");
        }
    }
    
    [ContextMenu("Test Rotation Down")]
    public void TestRotationDown()
    {
        if (link4Transform != null)
        {
            Vector3 rot = link4Transform.localEulerAngles;
            rot.x -= 10f;
            link4Transform.localRotation = Quaternion.Euler(rot);
            Debug.Log($"[DirectPatcher] Test rotation applied: -10° (now {rot.x:F1}°)");
        }
    }
}