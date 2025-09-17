using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;

/// <summary>
/// RB10 로봇의 link4 회전을 제어하는 유니버설 컨트롤러
/// _HybridIK와 MT_HybridIK 모두 지원
/// </summary>
[System.Serializable]
public class HybridIK_UniversalLink4Controller : MonoBehaviour
{
    [Header("=== IK System Detection ===")]
    [SerializeField] private string detectedIKType = "Not detected";
    [SerializeField] private bool ikSystemFound = false;
    
    [Header("=== Robot Links ===")]
    [Tooltip("Link4 Transform (회전을 반전시킬 대상)")]
    public Transform link4Transform;
    
    [Tooltip("Link5 Transform (고정된 조인트)")]
    public Transform link5Transform;
    
    [Tooltip("Link6 Transform (옵션)")]
    public Transform link6Transform;
    
    [Header("=== IK Target ===")]
    [Tooltip("IK Target Transform")]
    public Transform ikTarget;
    
    [Header("=== Rotation Inversion Settings ===")]
    [Tooltip("회전 반전 활성화")]
    public bool enableRotationInversion = true;
    
    [Tooltip("X축 반전 계수 (-1: 완전 반전, 0: 반전 없음)")]
    [Range(-2f, 2f)]
    public float inversionFactorX = -1f;
    
    [Tooltip("Y축 반전 계수")]
    [Range(-2f, 2f)]
    public float inversionFactorY = 0f;
    
    [Tooltip("Z축 반전 계수")]
    [Range(-2f, 2f)]
    public float inversionFactorZ = 0f;
    
    [Tooltip("반응 민감도")]
    [Range(0.1f, 10f)]
    public float sensitivity = 1f;
    
    [Tooltip("스무딩 (0: 즉시 반응, 1: 매우 부드러움)")]
    [Range(0f, 1f)]
    public float smoothing = 0.3f;
    
    [Header("=== Advanced Options ===")]
    [Tooltip("업데이트 타이밍")]
    public UpdateTiming updateTiming = UpdateTiming.LateUpdate;
    
    [Tooltip("로컬 회전 사용")]
    public bool useLocalRotation = true;
    
    [Tooltip("자식 조인트 보상")]
    public bool compensateChildJoints = false;
    
    [Header("=== Debug Information ===")]
    public bool showDebugInfo = true;
    public bool showGizmos = true;
    
    [SerializeField] private float lastTargetY;
    [SerializeField] private float currentTargetY;
    [SerializeField] private float deltaY;
    [SerializeField] private Vector3 originalRotation;
    [SerializeField] private Vector3 modifiedRotation;
    
    public enum UpdateTiming
    {
        Update,
        LateUpdate,
        FixedUpdate
    }
    
    // Private members
    private Component ikComponent;
    private System.Type ikType;
    private FieldInfo targetTransformField;
    private FieldInfo nodesField;
    private PropertyInfo targetTransformProperty;
    
    private Vector3 lastTargetPosition;
    private Quaternion lastLink4Rotation;
    private bool isInitialized = false;
    
    // Rotation smoothing
    private Quaternion smoothedRotation;
    
    void Awake()
    {
        // Try to find IK component on this GameObject first
        FindIKComponent();
        
        // Auto-find robot components
        AutoFindComponents();
    }
    
    void Start()
    {
        StartCoroutine(DelayedInitialize());
    }
    
    IEnumerator DelayedInitialize()
    {
        // Wait for IK system to initialize
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(0.1f);
        
        // Try to find IK component again if not found
        if (ikComponent == null)
        {
            FindIKComponent();
        }
        
        // Get IK target from IK system if not manually assigned
        if (ikTarget == null && ikComponent != null)
        {
            ExtractIKTarget();
        }
        
        // Final validation
        if (ValidateSetup())
        {
            // Initialize tracking variables
            if (ikTarget != null)
            {
                lastTargetPosition = ikTarget.position;
                lastTargetY = ikTarget.position.y;
                currentTargetY = lastTargetY;
            }
            
            if (link4Transform != null)
            {
                lastLink4Rotation = GetCurrentRotation(link4Transform);
                smoothedRotation = lastLink4Rotation;
            }
            
            isInitialized = true;
            Debug.Log($"[UniversalLink4Controller] Initialization complete! IK Type: {detectedIKType}");
        }
        else
        {
            Debug.LogError("[UniversalLink4Controller] Initialization failed! Check component assignments.");
        }
    }
    
    void FindIKComponent()
    {
        // Check for _HybridIK first
        ikComponent = GetComponent(System.Type.GetType("_HybridIK, Assembly-CSharp"));
        if (ikComponent != null)
        {
            detectedIKType = "_HybridIK";
            ikSystemFound = true;
            ikType = ikComponent.GetType();
            CacheReflectionInfo();
            return;
        }
        
        // Check for MT_HybridIK with namespace
        ikComponent = GetComponent(System.Type.GetType("_Motion_Tracking.MT_HybridIK, Assembly-CSharp"));
        if (ikComponent != null)
        {
            detectedIKType = "MT_HybridIK";
            ikSystemFound = true;
            ikType = ikComponent.GetType();
            CacheReflectionInfo();
            return;
        }
        
        // Generic search for any HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name.Contains("HybridIK"))
            {
                ikComponent = comp;
                detectedIKType = comp.GetType().Name;
                ikSystemFound = true;
                ikType = comp.GetType();
                CacheReflectionInfo();
                
                if (showDebugInfo)
                {
                    Debug.Log($"[UniversalLink4Controller] Found IK component: {detectedIKType}");
                }
                break;
            }
        }
        
        if (ikComponent == null)
        {
            // Try to find on parent or children
            Component[] allIKComponents = GetComponentsInParent<Component>()
                .Concat(GetComponentsInChildren<Component>())
                .Where(c => c != null && c.GetType().Name.Contains("HybridIK"))
                .ToArray();
                
            if (allIKComponents.Length > 0)
            {
                ikComponent = allIKComponents[0];
                detectedIKType = ikComponent.GetType().Name;
                ikSystemFound = true;
                ikType = ikComponent.GetType();
                CacheReflectionInfo();
                
                if (showDebugInfo)
                {
                    Debug.Log($"[UniversalLink4Controller] Found IK component in hierarchy: {detectedIKType}");
                }
            }
        }
    }
    
    void CacheReflectionInfo()
    {
        if (ikType == null) return;
        
        // Try to find targetTransform field or property
        targetTransformField = ikType.GetField("targetTransform", 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (targetTransformField == null)
        {
            targetTransformProperty = ikType.GetProperty("targetTransform", 
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        }
        
        // Find nodes field for accessing IK chain
        nodesField = ikType.GetField("nodes", 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (nodesField == null)
        {
            // Try nodeList property
            var nodeListProp = ikType.GetProperty("nodeList", 
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (nodeListProp != null)
            {
                // We can access nodes through nodeList
                if (showDebugInfo)
                {
                    Debug.Log("[UniversalLink4Controller] Found nodeList property");
                }
            }
        }
    }
    
    void ExtractIKTarget()
    {
        if (ikComponent == null) return;
        
        // Try field first
        if (targetTransformField != null)
        {
            ikTarget = targetTransformField.GetValue(ikComponent) as Transform;
        }
        // Try property
        else if (targetTransformProperty != null && targetTransformProperty.CanRead)
        {
            ikTarget = targetTransformProperty.GetValue(ikComponent) as Transform;
        }
        
        if (ikTarget != null && showDebugInfo)
        {
            Debug.Log($"[UniversalLink4Controller] Extracted IK target: {ikTarget.name}");
        }
    }
    
    void AutoFindComponents()
    {
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            robot = GameObject.Find("RB10");
            if (robot == null)
            {
                // Try to find robot as parent
                Transform parent = transform.parent;
                while (parent != null)
                {
                    if (parent.name.ToLower().Contains("rb10") || parent.name.ToLower().Contains("robot"))
                    {
                        robot = parent.gameObject;
                        break;
                    }
                    parent = parent.parent;
                }
            }
        }
        
        if (robot != null)
        {
            // Find links
            if (link4Transform == null)
                link4Transform = FindDeepChild(robot.transform, "link4");
            
            if (link5Transform == null)
                link5Transform = FindDeepChild(robot.transform, "link5");
                
            if (link6Transform == null)
                link6Transform = FindDeepChild(robot.transform, "link6");
        }
        
        // Find IK target if not found
        if (ikTarget == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj == null)
                targetObj = GameObject.Find("IKTarget");
            if (targetObj == null)
                targetObj = GameObject.Find("Target");
                
            if (targetObj != null)
                ikTarget = targetObj.transform;
        }
        
        if (showDebugInfo)
        {
            Debug.Log($"[UniversalLink4Controller] Auto-find results:");
            Debug.Log($"  Link4: {(link4Transform != null ? "Found" : "Not found")}");
            Debug.Log($"  Link5: {(link5Transform != null ? "Found" : "Not found")}");
            Debug.Log($"  Link6: {(link6Transform != null ? "Found" : "Not found")}");
            Debug.Log($"  IK Target: {(ikTarget != null ? "Found" : "Not found")}");
        }
    }
    
    bool ValidateSetup()
    {
        bool valid = true;
        
        if (link4Transform == null)
        {
            Debug.LogError("[UniversalLink4Controller] Link4 Transform not found!");
            valid = false;
        }
        
        if (ikTarget == null)
        {
            Debug.LogWarning("[UniversalLink4Controller] IK Target not found. Will try to find during runtime.");
            // Don't fail validation for this, we might find it later
        }
        
        if (!ikSystemFound)
        {
            Debug.LogWarning("[UniversalLink4Controller] IK system not detected. Controller will work in standalone mode.");
        }
        
        return valid;
    }
    
    void Update()
    {
        if (updateTiming == UpdateTiming.Update)
            ProcessRotationInversion();
    }
    
    void LateUpdate()
    {
        if (updateTiming == UpdateTiming.LateUpdate)
            ProcessRotationInversion();
    }
    
    void FixedUpdate()
    {
        if (updateTiming == UpdateTiming.FixedUpdate)
            ProcessRotationInversion();
    }
    
    void ProcessRotationInversion()
    {
        if (!isInitialized || !enableRotationInversion) return;
        if (link4Transform == null || ikTarget == null) return;
        
        // Update target position
        currentTargetY = ikTarget.position.y;
        deltaY = currentTargetY - lastTargetY;
        
        // Store original rotation for debug
        originalRotation = useLocalRotation ? 
            link4Transform.localEulerAngles : 
            link4Transform.eulerAngles;
        
        // Apply rotation inversion if there's significant Y movement
        if (Mathf.Abs(deltaY) > 0.0001f)
        {
            ApplyRotationInversion();
        }
        
        // Store modified rotation for debug
        modifiedRotation = useLocalRotation ? 
            link4Transform.localEulerAngles : 
            link4Transform.eulerAngles;
        
        // Update tracking variables
        lastTargetY = currentTargetY;
        lastTargetPosition = ikTarget.position;
        lastLink4Rotation = GetCurrentRotation(link4Transform);
    }
    
    void ApplyRotationInversion()
    {
        // Calculate rotation adjustment based on Y movement
        Vector3 rotationAdjustment = Vector3.zero;
        
        // Invert the rotation based on target Y movement
        // When Y goes up, apply positive X rotation (look down)
        // When Y goes down, apply negative X rotation (look up)
        rotationAdjustment.x = deltaY * inversionFactorX * sensitivity * 100f;
        rotationAdjustment.y = deltaY * inversionFactorY * sensitivity * 100f;
        rotationAdjustment.z = deltaY * inversionFactorZ * sensitivity * 100f;
        
        // Get current rotation
        Quaternion currentRot = GetCurrentRotation(link4Transform);
        
        // Apply adjustment
        Quaternion targetRot = currentRot * Quaternion.Euler(rotationAdjustment);
        
        // Apply smoothing
        smoothedRotation = Quaternion.Slerp(smoothedRotation, targetRot, 1f - smoothing);
        
        // Set the rotation
        SetRotation(link4Transform, smoothedRotation);
        
        // Compensate child joints if needed
        if (compensateChildJoints && link6Transform != null)
        {
            Vector3 compensation = rotationAdjustment * -0.5f;
            Quaternion link6Rot = GetCurrentRotation(link6Transform);
            SetRotation(link6Transform, link6Rot * Quaternion.Euler(compensation));
        }
        
        if (showDebugInfo && Mathf.Abs(deltaY) > 0.001f)
        {
            Debug.Log($"[UniversalLink4Controller] Y Delta: {deltaY:F4}, Rotation Adj X: {rotationAdjustment.x:F2}");
        }
    }
    
    Quaternion GetCurrentRotation(Transform t)
    {
        return useLocalRotation ? t.localRotation : t.rotation;
    }
    
    void SetRotation(Transform t, Quaternion rot)
    {
        if (useLocalRotation)
            t.localRotation = rot;
        else
            t.rotation = rot;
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
        if (!showGizmos) return;
        
        // Draw link4
        if (link4Transform != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(link4Transform.position, 0.03f);
            
            // Draw axes
            Gizmos.color = Color.red;
            Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.15f);
            Gizmos.color = Color.green;
            Gizmos.DrawRay(link4Transform.position, link4Transform.up * 0.15f);
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.15f);
            
            // Show rotation info
            #if UNITY_EDITOR
            if (Application.isPlaying && isInitialized)
            {
                UnityEditor.Handles.Label(link4Transform.position + Vector3.up * 0.1f, 
                    $"X: {modifiedRotation.x:F1}°");
            }
            #endif
        }
        
        // Draw IK target
        if (ikTarget != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(ikTarget.position, 0.04f);
            
            // Draw Y movement
            if (Application.isPlaying && isInitialized)
            {
                if (Mathf.Abs(deltaY) > 0.001f)
                {
                    Gizmos.color = deltaY > 0 ? Color.green : Color.red;
                    Gizmos.DrawLine(
                        new Vector3(ikTarget.position.x, lastTargetY, ikTarget.position.z),
                        ikTarget.position
                    );
                }
            }
        }
        
        // Draw link5 (fixed)
        if (link5Transform != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(link5Transform.position, Vector3.one * 0.02f);
        }
    }
    
    // Context menu functions for testing
    
    [ContextMenu("Toggle Inversion")]
    public void ToggleInversion()
    {
        enableRotationInversion = !enableRotationInversion;
        Debug.Log($"[UniversalLink4Controller] Rotation inversion: {enableRotationInversion}");
    }
    
    [ContextMenu("Reset to Defaults")]
    public void ResetToDefaults()
    {
        inversionFactorX = -1f;
        inversionFactorY = 0f;
        inversionFactorZ = 0f;
        sensitivity = 1f;
        smoothing = 0.3f;
        Debug.Log("[UniversalLink4Controller] Reset to default values");
    }
    
    [ContextMenu("Force Re-Initialize")]
    public void ForceReInitialize()
    {
        isInitialized = false;
        StartCoroutine(DelayedInitialize());
    }
    
    [ContextMenu("Print Debug Info")]
    public void PrintDebugInfo()
    {
        Debug.Log("=== Universal Link4 Controller Debug Info ===");
        Debug.Log($"IK System Found: {ikSystemFound}");
        Debug.Log($"IK Type: {detectedIKType}");
        Debug.Log($"Link4: {(link4Transform != null ? link4Transform.name : "NULL")}");
        Debug.Log($"Link5: {(link5Transform != null ? link5Transform.name : "NULL")}");
        Debug.Log($"IK Target: {(ikTarget != null ? ikTarget.name : "NULL")}");
        Debug.Log($"Is Initialized: {isInitialized}");
        Debug.Log($"Current Y Delta: {deltaY:F4}");
    }
}