using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

/// <summary>
/// RB10 로봇의 link4 회전 방향을 반전시키는 컴포넌트
/// IK Target Y축 이동에 대한 link4의 회전 방향을 반전
/// </summary>
public class HybridIK_Link4RotationInverter : MonoBehaviour
{
    [Header("Configuration")]
    [Tooltip("link4 Transform reference")]
    public Transform link4Transform;
    
    [Tooltip("link5 Transform reference (fixed joint)")]
    public Transform link5Transform;
    
    [Tooltip("Enable rotation inversion for link4")]
    public bool enableRotationInversion = true;
    
    [Tooltip("Inversion multiplier for X rotation (-1 for complete inversion)")]
    [Range(-2f, 2f)]
    public float inversionMultiplierX = -1f;
    
    [Tooltip("Debug mode to visualize rotation changes")]
    public bool debugMode = false;
    
    [Header("Runtime Info")]
    [SerializeField] private float lastTargetY;
    [SerializeField] private float currentTargetY;
    [SerializeField] private Vector3 originalLink4Rotation;
    [SerializeField] private Vector3 correctedLink4Rotation;
    
    private Component hybridIK;  // Will find MT_HybridIK at runtime
    private Transform targetTransform;
    private bool isInitialized = false;
    private Quaternion previousLink4Rotation;
    
    // Cache for reflection
    private FieldInfo nodesField;
    private System.Type nodeType;
    private PropertyInfo jointTransformProperty;
    
    void Awake()
    {
        // Get HybridIK component using reflection to avoid namespace issues
        System.Type hybridIKType = System.Type.GetType("_Motion_Tracking.MT_HybridIK, Assembly-CSharp");
        if (hybridIKType != null)
        {
            hybridIK = GetComponent(hybridIKType);
        }
        
        if (hybridIK == null)
        {
            // Try alternative search
            Component[] components = GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp != null && comp.GetType().Name.Contains("HybridIK"))
                {
                    hybridIK = comp;
                    break;
                }
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogError("[Link4RotationInverter] HybridIK component not found!");
            enabled = false;
            return;
        }
        
        // Auto-find link4 if not assigned
        if (link4Transform == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                link4Transform = FindDeepChild(robot.transform, "link4");
            }
        }
        
        // Auto-find link5 if not assigned
        if (link5Transform == null && link4Transform != null)
        {
            link5Transform = FindDeepChild(link4Transform.parent, "link5");
        }
        
        // Cache reflection info for performance
        CacheReflectionInfo();
    }
    
    void Start()
    {
        StartCoroutine(Initialize());
    }
    
    IEnumerator Initialize()
    {
        // Wait for HybridIK to initialize
        yield return new WaitForSeconds(0.1f);
        
        // Get target transform from HybridIK using reflection
        if (hybridIK != null)
        {
            var targetField = hybridIK.GetType().GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (targetField != null)
            {
                targetTransform = targetField.GetValue(hybridIK) as Transform;
            }
        }
        
        if (targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
                targetTransform = targetObj.transform;
        }
        
        if (link4Transform == null)
        {
            Debug.LogError("[Link4RotationInverter] link4 Transform not found!");
            enabled = false;
            yield break;
        }
        
        // Store initial target Y position
        if (targetTransform != null)
        {
            lastTargetY = targetTransform.position.y;
            currentTargetY = lastTargetY;
        }
        
        isInitialized = true;
        Debug.Log("[Link4RotationInverter] Initialization complete!");
    }
    
    void CacheReflectionInfo()
    {
        if (hybridIK == null) return;
        
        // Cache reflection info for accessing nodes
        System.Type ikType = hybridIK.GetType();
        nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (nodesField != null)
        {
            // Get the type of the node
            var tempNodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (tempNodes != null && tempNodes.Count > 0)
            {
                nodeType = tempNodes[0].GetType();
                jointTransformProperty = nodeType.GetProperty("jointTransform", BindingFlags.Public | BindingFlags.Instance);
            }
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableRotationInversion) return;
        if (targetTransform == null || link4Transform == null) return;
        
        // Track target Y position changes
        currentTargetY = targetTransform.position.y;
        float deltaY = currentTargetY - lastTargetY;
        
        // Store original rotation for debugging
        originalLink4Rotation = link4Transform.localEulerAngles;
        
        // Apply rotation inversion after IK solving
        ApplyLink4RotationInversion();
        
        // Store corrected rotation for debugging
        correctedLink4Rotation = link4Transform.localEulerAngles;
        
        // Update last target Y
        lastTargetY = currentTargetY;
        
        if (debugMode && Mathf.Abs(deltaY) > 0.001f)
        {
            Debug.Log($"[Link4RotationInverter] Target Y Delta: {deltaY:F3}, " +
                     $"Original Rot: {originalLink4Rotation}, " +
                     $"Corrected Rot: {correctedLink4Rotation}");
        }
    }
    
    void ApplyLink4RotationInversion()
    {
        // Method 1: Direct rotation inversion on link4
        ApplyDirectRotationInversion();
        
        // Method 2: Compensate through child joints if needed
        // ApplyCompensationThroughChildJoints();
    }
    
    void ApplyDirectRotationInversion()
    {
        // Get current local rotation
        Quaternion currentRotation = link4Transform.localRotation;
        Vector3 currentEuler = currentRotation.eulerAngles;
        
        // Calculate the rotation difference from the previous frame
        if (previousLink4Rotation != Quaternion.identity)
        {
            Quaternion deltaRotation = Quaternion.Inverse(previousLink4Rotation) * currentRotation;
            Vector3 deltaEuler = deltaRotation.eulerAngles;
            
            // Normalize angles to -180 to 180 range
            deltaEuler = NormalizeAngles(deltaEuler);
            
            // Check if we need to invert based on target Y movement
            float targetDeltaY = currentTargetY - lastTargetY;
            
            // Apply inversion to X rotation component
            // When target Y goes up (positive), we want link4 to rotate down (positive X rotation)
            // When target Y goes down (negative), we want link4 to rotate up (negative X rotation)
            if (Mathf.Abs(targetDeltaY) > 0.0001f)
            {
                // Create inverted rotation
                Vector3 invertedEuler = currentEuler;
                
                // Invert the X rotation based on Y movement
                // The inversion logic: when IK makes it rotate one way, we force it the opposite way
                float rotationAdjustment = deltaEuler.x * inversionMultiplierX;
                invertedEuler.x = previousLink4Rotation.eulerAngles.x - rotationAdjustment * 2f;
                
                // Apply the inverted rotation
                link4Transform.localRotation = Quaternion.Euler(invertedEuler);
                
                if (debugMode)
                {
                    Debug.Log($"[Link4RotationInverter] Rotation Adjustment: {rotationAdjustment:F3}, " +
                             $"Delta Euler X: {deltaEuler.x:F3}");
                }
            }
        }
        
        // Store current rotation for next frame
        previousLink4Rotation = link4Transform.localRotation;
    }
    
    void ApplyCompensationThroughChildJoints()
    {
        // Alternative method: Compensate through link5 and link6
        if (link5Transform != null)
        {
            // Since link5 is fixed, we might need to adjust link6 or the end effector
            // This is a placeholder for more complex compensation logic
            
            // Get the IK nodes
            var nodes = GetIKNodes();
            if (nodes != null)
            {
                // Find link4 node and modify its rotation constraint
                foreach (var node in nodes)
                {
                    Transform jointTransform = GetJointTransform(node);
                    if (jointTransform == link4Transform)
                    {
                        // Apply custom rotation logic here
                        // This would require modifying the IK solver's internal state
                        break;
                    }
                }
            }
        }
    }
    
    System.Collections.IList GetIKNodes()
    {
        if (nodesField != null && hybridIK != null)
        {
            return nodesField.GetValue(hybridIK) as System.Collections.IList;
        }
        return null;
    }
    
    Transform GetJointTransform(object node)
    {
        if (jointTransformProperty != null && node != null)
        {
            return jointTransformProperty.GetValue(node) as Transform;
        }
        return null;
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
            if (child.name == name)
                return child;
            
            Transform result = FindDeepChild(child, name);
            if (result != null)
                return result;
        }
        return null;
    }
    
    void OnDrawGizmos()
    {
        if (!debugMode || !isInitialized) return;
        
        // Draw link4 orientation
        if (link4Transform != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(link4Transform.position, 0.05f);
            
            // Draw rotation axes
            Gizmos.color = Color.red;
            Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.2f);
            
            Gizmos.color = Color.green;
            Gizmos.DrawRay(link4Transform.position, link4Transform.up * 0.2f);
            
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.2f);
        }
        
        // Draw target Y level
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Vector3 targetPos = targetTransform.position;
            Gizmos.DrawLine(targetPos - Vector3.right * 0.1f, targetPos + Vector3.right * 0.1f);
            
            // Draw Y difference indicator
            Gizmos.color = new Color(1f, 1f, 0f, 0.3f);
            Vector3 lastPos = new Vector3(targetPos.x, lastTargetY, targetPos.z);
            Gizmos.DrawLine(lastPos, targetPos);
        }
    }
    
    [ContextMenu("Toggle Rotation Inversion")]
    public void ToggleRotationInversion()
    {
        enableRotationInversion = !enableRotationInversion;
        Debug.Log($"[Link4RotationInverter] Rotation inversion: {enableRotationInversion}");
    }
    
    [ContextMenu("Reset Inversion Settings")]
    public void ResetInversionSettings()
    {
        inversionMultiplierX = -1f;
        previousLink4Rotation = Quaternion.identity;
        Debug.Log("[Link4RotationInverter] Settings reset");
    }
}