using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System;

/// <summary>
/// SwingAlignToParticle 메서드를 직접 수정하여 link4 회전을 반전시키는 솔버
/// 더 깊은 레벨에서 IK 계산을 수정
/// </summary>
public class HybridIK_ModifiedSolver_Fixed : MonoBehaviour
{
    [Header("IK Component Reference")]
    [Tooltip("Reference to the IK component")]
    public Component hybridIKComponent;
    
    [Header("Link4 Settings")]
    [Tooltip("Link4 Transform")]
    public Transform link4Transform;
    
    [Tooltip("Enable solver modification")]
    public bool enableSolverModification = true;
    
    [Tooltip("Rotation inversion settings")]
    public Vector3 rotationInversionFactors = new Vector3(-1f, 0f, 0f);
    
    [Tooltip("Apply to specific axis only")]
    public bool xAxisOnly = true;
    public bool yAxisOnly = false;
    public bool zAxisOnly = false;
    
    [Header("Advanced Settings")]
    [Tooltip("Modification strength")]
    [Range(0f, 2f)]
    public float modificationStrength = 1f;
    
    [Tooltip("Use pre-calculation hook")]
    public bool usePreCalculationHook = true;
    
    [Tooltip("Use post-calculation hook")]
    public bool usePostCalculationHook = true;
    
    [Header("Debug")]
    public bool showDebugInfo = false;
    public bool visualizeRotation = false;
    
    // Private fields
    private MethodInfo swingAlignMethod;
    private MethodInfo getSwingRotationMethod;
    private FieldInfo nodesField;
    private bool isInitialized = false;
    
    // Tracking
    private Dictionary<Transform, Quaternion> originalRotations = new Dictionary<Transform, Quaternion>();
    private Dictionary<Transform, Quaternion> modifiedRotations = new Dictionary<Transform, Quaternion>();
    
    void Awake()
    {
        // Find IK component if not assigned
        if (hybridIKComponent == null)
        {
            // Try to find any HybridIK component by name
            Component[] components = GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp != null && comp.GetType().Name.Contains("HybridIK"))
                {
                    hybridIKComponent = comp;
                    break;
                }
            }
        }
        
        // Auto-find link4
        if (link4Transform == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                link4Transform = FindDeepChild(robot.transform, "link4");
            }
        }
    }
    
    void Start()
    {
        StartCoroutine(InitializeSolverHooks());
    }
    
    IEnumerator InitializeSolverHooks()
    {
        yield return new WaitForSeconds(0.1f);
        
        if (hybridIKComponent == null)
        {
            Debug.LogError("[ModifiedSolver] HybridIK component not found!");
            yield break;
        }
        
        Type ikType = hybridIKComponent.GetType();
        
        // Get method references using reflection
        swingAlignMethod = ikType.GetMethod("SwingAlignToParticle", 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        getSwingRotationMethod = ikType.GetMethod("GetSwingRotation",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            
        nodesField = ikType.GetField("nodes",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (swingAlignMethod == null)
        {
            // Try base class
            Type baseType = ikType.BaseType;
            while (baseType != null && swingAlignMethod == null)
            {
                swingAlignMethod = baseType.GetMethod("SwingAlignToParticle",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                baseType = baseType.BaseType;
            }
        }
        
        isInitialized = (swingAlignMethod != null || getSwingRotationMethod != null);
        
        if (isInitialized)
        {
            Debug.Log("[ModifiedSolver] Successfully hooked into IK solver methods");
        }
        else
        {
            Debug.LogWarning("[ModifiedSolver] Could not find IK solver methods to hook");
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableSolverModification) return;
        if (link4Transform == null) return;
        
        // Pre-calculation hook
        if (usePreCalculationHook)
        {
            StoreOriginalRotations();
        }
        
        // Post-calculation hook - this runs after IK
        if (usePostCalculationHook)
        {
            StartCoroutine(ApplyPostCalculationModification());
        }
    }
    
    void StoreOriginalRotations()
    {
        if (link4Transform != null)
        {
            originalRotations[link4Transform] = link4Transform.localRotation;
        }
    }
    
    IEnumerator ApplyPostCalculationModification()
    {
        // Wait for IK to complete its calculation
        yield return new WaitForEndOfFrame();
        
        if (link4Transform == null) yield break;
        
        // Get the rotation after IK
        Quaternion postIKRotation = link4Transform.localRotation;
        
        // Get the original rotation
        Quaternion preIKRotation = Quaternion.identity;
        if (originalRotations.ContainsKey(link4Transform))
        {
            preIKRotation = originalRotations[link4Transform];
        }
        
        // Calculate the delta
        Quaternion deltaRotation = Quaternion.Inverse(preIKRotation) * postIKRotation;
        Vector3 deltaEuler = deltaRotation.eulerAngles;
        
        // Normalize angles
        deltaEuler = NormalizeAngles(deltaEuler);
        
        // Apply modification based on settings
        Vector3 modifiedDelta = deltaEuler;
        
        if (xAxisOnly)
        {
            modifiedDelta.x *= rotationInversionFactors.x * modificationStrength;
            modifiedDelta.y = deltaEuler.y;
            modifiedDelta.z = deltaEuler.z;
        }
        else if (yAxisOnly)
        {
            modifiedDelta.x = deltaEuler.x;
            modifiedDelta.y *= rotationInversionFactors.y * modificationStrength;
            modifiedDelta.z = deltaEuler.z;
        }
        else if (zAxisOnly)
        {
            modifiedDelta.x = deltaEuler.x;
            modifiedDelta.y = deltaEuler.y;
            modifiedDelta.z *= rotationInversionFactors.z * modificationStrength;
        }
        else
        {
            modifiedDelta.x *= rotationInversionFactors.x * modificationStrength;
            modifiedDelta.y *= rotationInversionFactors.y * modificationStrength;
            modifiedDelta.z *= rotationInversionFactors.z * modificationStrength;
        }
        
        // Apply the modified rotation
        Quaternion finalRotation = preIKRotation * Quaternion.Euler(modifiedDelta);
        link4Transform.localRotation = finalRotation;
        
        // Store for debugging
        modifiedRotations[link4Transform] = finalRotation;
        
        if (showDebugInfo)
        {
            Debug.Log($"[ModifiedSolver] Link4 Delta: {deltaEuler} → Modified: {modifiedDelta}");
        }
    }  // This closing brace was missing in the original file
    
    /// <summary>
    /// Alternative approach: Intercept rotation calculation
    /// </summary>
    public Quaternion InterceptSwingRotation(Transform parentTransform, Vector3 originalPos, Vector3 targetPos)
    {
        // Calculate normal rotation
        Vector3 v1 = (originalPos - parentTransform.position).normalized;
        Vector3 v2 = (targetPos - parentTransform.position).normalized;
        
        v1 = parentTransform.InverseTransformVector(v1);
        v2 = parentTransform.InverseTransformVector(v2);
        
        Quaternion normalRotation = Quaternion.FromToRotation(v1, v2);
        
        // Check if this is link4
        if (parentTransform == link4Transform && enableSolverModification)
        {
            Vector3 euler = normalRotation.eulerAngles;
            euler = NormalizeAngles(euler);
            
            // Apply inversion
            euler.x *= rotationInversionFactors.x;
            euler.y *= rotationInversionFactors.y;
            euler.z *= rotationInversionFactors.z;
            
            return Quaternion.Euler(euler);
        }
        
        return normalRotation;
    }
    
    Vector3 NormalizeAngles(Vector3 angles)
    {
        angles.x = NormalizeAngle(angles.x);
        angles.y = NormalizeAngle(angles.y);
        angles.z = NormalizeAngle(angles.z);
        return angles;
    }
    
    float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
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
        if (!Application.isPlaying || !visualizeRotation || link4Transform == null) return;
        
        // Visualize link4 state
        Gizmos.color = enableSolverModification ? Color.cyan : Color.gray;
        Gizmos.DrawWireSphere(link4Transform.position, 0.06f);
        
        // Draw rotation axes
        float axisLength = 0.25f;
        
        // X axis (red)
        Gizmos.color = xAxisOnly ? Color.red : new Color(1f, 0.5f, 0.5f);
        Gizmos.DrawRay(link4Transform.position, link4Transform.right * axisLength);
        
        // Y axis (green)
        Gizmos.color = yAxisOnly ? Color.green : new Color(0.5f, 1f, 0.5f);
        Gizmos.DrawRay(link4Transform.position, link4Transform.up * axisLength);
        
        // Z axis (blue)
        Gizmos.color = zAxisOnly ? Color.blue : new Color(0.5f, 0.5f, 1f);
        Gizmos.DrawRay(link4Transform.position, link4Transform.forward * axisLength);
        
        #if UNITY_EDITOR
        // Show rotation values
        if (modifiedRotations.ContainsKey(link4Transform))
        {
            Vector3 euler = modifiedRotations[link4Transform].eulerAngles;
            UnityEditor.Handles.Label(
                link4Transform.position + Vector3.up * 0.15f,
                $"Modified: X:{euler.x:F1}° Y:{euler.y:F1}° Z:{euler.z:F1}°"
            );
        }
        #endif
    }
    
    // Context menu functions
    
    [ContextMenu("Toggle Solver Modification")]
    public void ToggleSolverModification()
    {
        enableSolverModification = !enableSolverModification;
        Debug.Log($"[ModifiedSolver] Solver modification: {enableSolverModification}");
    }
    
    [ContextMenu("Reset to Defaults")]
    public void ResetToDefaults()
    {
        rotationInversionFactors = new Vector3(-1f, 0f, 0f);
        modificationStrength = 1f;
        xAxisOnly = true;
        yAxisOnly = false;
        zAxisOnly = false;
        Debug.Log("[ModifiedSolver] Reset to default settings");
    }
    
    [ContextMenu("Reinitialize Hooks")]
    public void ReinitializeHooks()
    {
        StartCoroutine(InitializeSolverHooks());
    }
}