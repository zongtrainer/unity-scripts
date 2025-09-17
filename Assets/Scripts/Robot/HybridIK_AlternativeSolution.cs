using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System;

/// <summary>
/// Alternative solution that works WITHOUT inheriting from _HybridIK
/// Uses reflection and component manipulation to achieve link4 rotation inversion
/// This is the safest approach that doesn't require modifying base classes
/// </summary>
[DefaultExecutionOrder(999)] // Execute after IK
public class HybridIK_AlternativeSolution : MonoBehaviour
{
    [Header("=== IK Component Reference ===")]
    [Tooltip("The IK component (will be auto-detected if not set)")]
    public Component ikComponent;
    
    [Header("=== Link4 Settings ===")]
    [Tooltip("Link4 Transform")]
    public Transform link4Transform;
    
    [Tooltip("Enable link4 rotation inversion")]
    public bool enableInversion = true;
    
    [Tooltip("Inversion strength for X axis")]
    [Range(-2f, 2f)]
    public float inversionFactorX = -1f;
    
    [Tooltip("Response multiplier")]
    [Range(0.1f, 10f)]
    public float responseMultiplier = 1f;
    
    [Header("=== Target Settings ===")]
    [Tooltip("IK Target Transform")]
    public Transform ikTarget;
    
    [Tooltip("Dead zone for Y movement")]
    public float deadZone = 0.0001f;
    
    [Header("=== Advanced Options ===")]
    [Tooltip("Use accumulated rotation")]
    public bool useAccumulatedRotation = true;
    
    [Tooltip("Max rotation per frame")]
    public float maxRotationPerFrame = 5f;
    
    [Tooltip("Smoothing factor")]
    [Range(0f, 1f)]
    public float smoothing = 0.2f;
    
    [Header("=== Debug ===")]
    public bool showDebugInfo = false;
    public bool visualizeInScene = true;
    
    // Private tracking
    private bool isInitialized = false;
    private float lastTargetY;
    private float accumulatedRotation;
    private Vector3 initialLink4Rotation;
    private Quaternion smoothedRotation;
    
    // Performance tracking
    private float yDelta;
    private Vector3 originalRotation;
    private Vector3 patchedRotation;
    
    void Awake()
    {
        // Auto-detect IK component
        if (ikComponent == null)
        {
            DetectIKComponent();
        }
        
        // Auto-find link4
        if (link4Transform == null)
        {
            AutoFindLink4();
        }
        
        // Auto-find target
        if (ikTarget == null)
        {
            AutoFindTarget();
        }
    }
    
    void DetectIKComponent()
    {
        // Look for any IK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null)
            {
                string typeName = comp.GetType().Name;
                if (typeName.Contains("HybridIK") || typeName == "_HybridIK")
                {
                    ikComponent = comp;
                    Debug.Log($"[AlternativeSolution] Found IK component: {typeName}");
                    break;
                }
            }
        }
        
        if (ikComponent == null)
        {
            Debug.LogWarning("[AlternativeSolution] No IK component found on GameObject!");
        }
    }
    
    void AutoFindLink4()
    {
        // Try to find robot GameObject
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            robot = GameObject.Find("RB10");
        }
        
        if (robot != null)
        {
            link4Transform = FindDeepChild(robot.transform, "link4");
            if (link4Transform != null)
            {
                Debug.Log("[AlternativeSolution] Found link4 automatically");
            }
        }
        
        if (link4Transform == null)
        {
            Debug.LogWarning("[AlternativeSolution] Could not find link4 automatically!");
        }
    }
    
    void AutoFindTarget()
    {
        // Try to get target from IK component using reflection
        if (ikComponent != null)
        {
            Type ikType = ikComponent.GetType();
            
            // Try common field names
            string[] fieldNames = { "targetTransform", "target", "ikTarget", "endEffectorTarget" };
            
            foreach (string fieldName in fieldNames)
            {
                FieldInfo field = ikType.GetField(fieldName, 
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    
                if (field != null && field.FieldType == typeof(Transform))
                {
                    ikTarget = field.GetValue(ikComponent) as Transform;
                    if (ikTarget != null)
                    {
                        Debug.Log($"[AlternativeSolution] Found target via field: {fieldName}");
                        break;
                    }
                }
            }
        }
        
        // Fallback: try to find by name
        if (ikTarget == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
            {
                ikTarget = targetObj.transform;
                Debug.Log("[AlternativeSolution] Found target by name");
            }
        }
        
        if (ikTarget == null)
        {
            Debug.LogWarning("[AlternativeSolution] Could not find IK target!");
        }
    }
    
    void Start()
    {
        StartCoroutine(Initialize());
    }
    
    IEnumerator Initialize()
    {
        // Wait for IK to initialize
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(0.1f);
        
        // Store initial values
        if (link4Transform != null)
        {
            initialLink4Rotation = link4Transform.localEulerAngles;
            smoothedRotation = link4Transform.localRotation;
        }
        
        if (ikTarget != null)
        {
            lastTargetY = ikTarget.position.y;
        }
        
        isInitialized = true;
        
        LogStatus();
    }
    
    void LogStatus()
    {
        Debug.Log("=== HybridIK Alternative Solution Status ===");
        Debug.Log($"IK Component: {(ikComponent != null ? "Found" : "Missing")}");
        Debug.Log($"Link4: {(link4Transform != null ? "Found" : "Missing")}");
        Debug.Log($"Target: {(ikTarget != null ? "Found" : "Missing")}");
        Debug.Log($"Inversion: {(enableInversion ? "Enabled" : "Disabled")}");
        Debug.Log("==========================================");
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableInversion) return;
        if (link4Transform == null || ikTarget == null) return;
        
        // Calculate Y delta
        float currentTargetY = ikTarget.position.y;
        yDelta = currentTargetY - lastTargetY;
        
        // Store original rotation
        originalRotation = link4Transform.localEulerAngles;
        
        // Apply inversion if there's movement
        if (Mathf.Abs(yDelta) > deadZone)
        {
            ApplyRotationInversion();
        }
        
        // Store patched rotation
        patchedRotation = link4Transform.localEulerAngles;
        
        // Update tracking
        lastTargetY = currentTargetY;
        
        // Debug output
        if (showDebugInfo && Mathf.Abs(yDelta) > 0.001f)
        {
            Debug.Log($"[AlternativeSolution] Y Delta: {yDelta:F4}, Rotation Applied: {accumulatedRotation:F2}°");
        }
    }
    
    void ApplyRotationInversion()
    {
        // Calculate rotation change
        // Positive Y delta (target going up) → link4 looks down (positive X rotation)
        // Negative Y delta (target going down) → link4 looks up (negative X rotation)
        float rotationChange = yDelta * inversionFactorX * responseMultiplier * 100f;
        
        // Clamp rotation change
        rotationChange = Mathf.Clamp(rotationChange, -maxRotationPerFrame, maxRotationPerFrame);
        
        // Update accumulated rotation
        if (useAccumulatedRotation)
        {
            accumulatedRotation += rotationChange;
            accumulatedRotation = Mathf.Clamp(accumulatedRotation, -90f, 90f);
        }
        
        // Get current rotation
        Vector3 currentEuler = link4Transform.localEulerAngles;
        
        // Apply the inversion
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
        Quaternion targetRotation = Quaternion.Euler(currentEuler);
        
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
    }
    
    Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return child;
            
            Transform found = FindDeepChild(child, name);
            if (found != null)
                return found;
        }
        return null;
    }
    
    void OnDrawGizmos()
    {
        if (!Application.isPlaying || !visualizeInScene) return;
        
        // Draw link4 state
        if (link4Transform != null)
        {
            // Status indicator
            Gizmos.color = enableInversion ? Color.green : Color.red;
            Gizmos.DrawWireSphere(link4Transform.position, 0.06f);
            
            // Direction indicator
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.25f);
            
            // Axis indicators
            Gizmos.color = Color.red;
            Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.15f);
            Gizmos.color = Color.green;
            Gizmos.DrawRay(link4Transform.position, link4Transform.up * 0.15f);
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.15f);
            
            #if UNITY_EDITOR
            // Show rotation value
            if (isInitialized)
            {
                UnityEditor.Handles.Label(
                    link4Transform.position + Vector3.up * 0.15f,
                    $"Link4 X: {patchedRotation.x:F1}° (Δ: {accumulatedRotation:F1}°)"
                );
            }
            #endif
        }
        
        // Draw target movement
        if (ikTarget != null && isInitialized && Mathf.Abs(yDelta) > 0.001f)
        {
            Gizmos.color = yDelta > 0 ? Color.cyan : Color.magenta;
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
        Debug.Log("[AlternativeSolution] Accumulated rotation reset");
    }
    
    [ContextMenu("Toggle Inversion")]
    public void ToggleInversion()
    {
        enableInversion = !enableInversion;
        Debug.Log($"[AlternativeSolution] Inversion: {enableInversion}");
    }
    
    [ContextMenu("Auto-Detect Components")]
    public void AutoDetectComponents()
    {
        DetectIKComponent();
        AutoFindLink4();
        AutoFindTarget();
        LogStatus();
    }
    
    [ContextMenu("Test Rotation Up")]
    public void TestRotationUp()
    {
        if (link4Transform != null)
        {
            Vector3 rot = link4Transform.localEulerAngles;
            rot.x += 10f;
            link4Transform.localRotation = Quaternion.Euler(rot);
            Debug.Log($"[AlternativeSolution] Test: +10° (now {rot.x:F1}°)");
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
            Debug.Log($"[AlternativeSolution] Test: -10° (now {rot.x:F1}°)");
        }
    }
}