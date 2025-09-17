using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

/// <summary>
/// RB10 로봇을 위한 커스텀 IK 회전 솔버
/// link4의 회전 방향을 반전시키고 전체 IK 체인의 동작을 조정
/// </summary>
public class HybridIK_CustomRotationSolver : MonoBehaviour
{
    [Header("Robot Configuration")]
    [Tooltip("Robot root GameObject")]
    public GameObject robotRoot;
    
    [Tooltip("Link transforms")]
    public Transform link3Transform;
    public Transform link4Transform;
    public Transform link5Transform;
    public Transform link6Transform;
    
    [Header("IK Settings")]
    [Tooltip("IK Target Transform")]
    public Transform ikTarget;
    
    [Tooltip("Enable custom rotation solving")]
    public bool enableCustomSolver = true;
    
    [Tooltip("Rotation inversion settings for link4")]
    public RotationInversionSettings link4Settings = new RotationInversionSettings
    {
        invertX = true,
        invertY = false,
        invertZ = false,
        inversionStrength = 1f
    };
    
    [Header("Advanced Settings")]
    [Tooltip("Smoothing factor for rotation changes")]
    [Range(0f, 1f)]
    public float smoothingFactor = 0.3f;
    
    [Tooltip("Compensation mode")]
    public CompensationMode compensationMode = CompensationMode.PostProcess;
    
    [Tooltip("Debug visualization")]
    public bool debugVisualization = false;
    
    [System.Serializable]
    public class RotationInversionSettings
    {
        public bool invertX = true;
        public bool invertY = false;
        public bool invertZ = false;
        [Range(0f, 2f)]
        public float inversionStrength = 1f;
    }
    
    public enum CompensationMode
    {
        None,
        PreProcess,  // Modify before IK solving
        PostProcess, // Modify after IK solving
        Hybrid       // Both pre and post processing
    }
    
    [Header("Runtime Debug Info")]
    [SerializeField] private Vector3 targetDelta;
    [SerializeField] private Vector3 link4OriginalRotation;
    [SerializeField] private Vector3 link4CorrectedRotation;
    [SerializeField] private float targetYDelta;
    
    private Component hybridIK;  // Will find MT_HybridIK at runtime
    private Vector3 lastTargetPosition;
    private Quaternion[] originalRotations;
    private Quaternion[] targetRotations;
    private bool isInitialized = false;
    
    // Rotation history for smoothing
    private Queue<Quaternion> link4RotationHistory = new Queue<Quaternion>();
    private const int HISTORY_SIZE = 5;
    
    void Awake()
    {
        // Auto-find components if not assigned
        if (robotRoot == null)
        {
            robotRoot = GameObject.Find("rb10_1300e");
        }
        
        if (robotRoot != null)
        {
            AutoFindLinks();
        }
        
        // Get HybridIK component using reflection to avoid namespace issues
        System.Type hybridIKType = System.Type.GetType("_Motion_Tracking.MT_HybridIK, Assembly-CSharp");
        if (hybridIKType != null)
        {
            hybridIK = GetComponent(hybridIKType);
            if (hybridIK == null && robotRoot != null)
            {
                hybridIK = robotRoot.GetComponentInChildren(hybridIKType);
            }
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
            
            // Also search in robot root
            if (hybridIK == null && robotRoot != null)
            {
                components = robotRoot.GetComponentsInChildren<Component>();
                foreach (var comp in components)
                {
                    if (comp != null && comp.GetType().Name.Contains("HybridIK"))
                    {
                        hybridIK = comp;
                        break;
                    }
                }
            }
        }
        
        // Initialize arrays
        originalRotations = new Quaternion[4]; // link3 to link6
        targetRotations = new Quaternion[4];
    }
    
    void AutoFindLinks()
    {
        if (link3Transform == null)
            link3Transform = FindDeepChild(robotRoot.transform, "link3");
        if (link4Transform == null)
            link4Transform = FindDeepChild(robotRoot.transform, "link4");
        if (link5Transform == null)
            link5Transform = FindDeepChild(robotRoot.transform, "link5");
        if (link6Transform == null)
            link6Transform = FindDeepChild(robotRoot.transform, "link6");
            
        if (ikTarget == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
                ikTarget = targetObj.transform;
        }
    }
    
    void Start()
    {
        StartCoroutine(Initialize());
    }
    
    IEnumerator Initialize()
    {
        // Wait for IK system to initialize
        yield return new WaitForSeconds(0.2f);
        
        if (hybridIK != null && ikTarget == null)
        {
            // Get target transform using reflection
            var targetField = hybridIK.GetType().GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (targetField != null)
            {
                ikTarget = targetField.GetValue(hybridIK) as Transform;
            }
        }
        
        if (ikTarget != null)
        {
            lastTargetPosition = ikTarget.position;
        }
        
        // Validate all required components
        if (link4Transform == null)
        {
            Debug.LogError("[CustomRotationSolver] link4 not found! Disabling solver.");
            enabled = false;
            yield break;
        }
        
        isInitialized = true;
        Debug.Log("[CustomRotationSolver] Initialization complete!");
    }
    
    void Update()
    {
        if (!isInitialized || !enableCustomSolver) return;
        
        // Pre-process if needed
        if (compensationMode == CompensationMode.PreProcess || 
            compensationMode == CompensationMode.Hybrid)
        {
            PreProcessRotations();
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableCustomSolver) return;
        
        // Post-process rotations
        if (compensationMode == CompensationMode.PostProcess || 
            compensationMode == CompensationMode.Hybrid)
        {
            PostProcessRotations();
        }
        
        // Update target position tracking
        if (ikTarget != null)
        {
            targetDelta = ikTarget.position - lastTargetPosition;
            targetYDelta = targetDelta.y;
            lastTargetPosition = ikTarget.position;
        }
    }
    
    void PreProcessRotations()
    {
        // Store original rotations
        StoreOriginalRotations();
        
        // Apply pre-compensation to influence IK solving
        if (link4Transform != null && Mathf.Abs(targetYDelta) > 0.0001f)
        {
            // Pre-rotate link4 in the opposite direction to counteract IK
            Vector3 preCompensation = Vector3.zero;
            
            if (link4Settings.invertX)
                preCompensation.x = -targetYDelta * 50f * link4Settings.inversionStrength;
                
            Quaternion preRotation = Quaternion.Euler(preCompensation);
            link4Transform.localRotation = link4Transform.localRotation * preRotation;
        }
    }
    
    void PostProcessRotations()
    {
        if (link4Transform == null) return;
        
        // Store original IK result
        link4OriginalRotation = link4Transform.localEulerAngles;
        
        // Calculate and apply rotation inversion
        Quaternion correctedRotation = CalculateCorrectedRotation(link4Transform);
        
        // Apply smoothing
        correctedRotation = ApplySmoothing(correctedRotation);
        
        // Apply the corrected rotation
        link4Transform.localRotation = correctedRotation;
        
        // Store corrected rotation for debug
        link4CorrectedRotation = link4Transform.localEulerAngles;
        
        // Compensate child joints if needed
        CompensateChildJoints();
    }
    
    Quaternion CalculateCorrectedRotation(Transform joint)
    {
        Quaternion currentRotation = joint.localRotation;
        Vector3 currentEuler = currentRotation.eulerAngles;
        Vector3 correctedEuler = currentEuler;
        
        // Apply inversion based on target Y movement
        if (Mathf.Abs(targetYDelta) > 0.0001f)
        {
            // Invert rotation based on settings
            if (link4Settings.invertX)
            {
                // When target Y goes up, we want link4 X rotation to increase (look down)
                // When target Y goes down, we want link4 X rotation to decrease (look up)
                float rotationCorrection = targetYDelta * 100f * link4Settings.inversionStrength;
                correctedEuler.x = currentEuler.x - rotationCorrection * 2f;
            }
            
            if (link4Settings.invertY)
            {
                float rotationCorrection = targetYDelta * 100f * link4Settings.inversionStrength;
                correctedEuler.y = currentEuler.y - rotationCorrection * 2f;
            }
            
            if (link4Settings.invertZ)
            {
                float rotationCorrection = targetYDelta * 100f * link4Settings.inversionStrength;
                correctedEuler.z = currentEuler.z - rotationCorrection * 2f;
            }
            
            // Normalize angles
            correctedEuler = NormalizeAngles(correctedEuler);
        }
        
        return Quaternion.Euler(correctedEuler);
    }
    
    Quaternion ApplySmoothing(Quaternion targetRotation)
    {
        // Add to history
        link4RotationHistory.Enqueue(targetRotation);
        while (link4RotationHistory.Count > HISTORY_SIZE)
        {
            link4RotationHistory.Dequeue();
        }
        
        // Calculate average rotation
        if (link4RotationHistory.Count > 0)
        {
            Quaternion avgRotation = Quaternion.identity;
            float weight = 1f / link4RotationHistory.Count;
            
            foreach (var rot in link4RotationHistory)
            {
                avgRotation = Quaternion.Slerp(avgRotation, rot, weight);
            }
            
            // Blend with target based on smoothing factor
            return Quaternion.Slerp(avgRotation, targetRotation, 1f - smoothingFactor);
        }
        
        return targetRotation;
    }
    
    void CompensateChildJoints()
    {
        // Since link5 is fixed, we might need to adjust link6
        // to maintain end effector position
        if (link6Transform != null && link4Settings.inversionStrength > 0)
        {
            // Calculate compensation for link6
            float compensationAngle = -targetYDelta * 50f * link4Settings.inversionStrength * 0.5f;
            
            if (link4Settings.invertX)
            {
                Vector3 link6Euler = link6Transform.localEulerAngles;
                link6Euler.x += compensationAngle;
                link6Transform.localRotation = Quaternion.Euler(link6Euler);
            }
        }
    }
    
    void StoreOriginalRotations()
    {
        if (link3Transform != null) originalRotations[0] = link3Transform.localRotation;
        if (link4Transform != null) originalRotations[1] = link4Transform.localRotation;
        if (link5Transform != null) originalRotations[2] = link5Transform.localRotation;
        if (link6Transform != null) originalRotations[3] = link6Transform.localRotation;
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
        if (!debugVisualization || !Application.isPlaying) return;
        
        // Draw link4 axes
        if (link4Transform != null)
        {
            DrawTransformAxes(link4Transform, 0.15f);
            
            // Draw rotation info
            if (isInitialized)
            {
                Vector3 pos = link4Transform.position + Vector3.up * 0.1f;
                DrawLabel(pos, $"Original: {link4OriginalRotation.x:F1}°", Color.red);
                DrawLabel(pos - Vector3.up * 0.05f, $"Corrected: {link4CorrectedRotation.x:F1}°", Color.green);
            }
        }
        
        // Draw target movement
        if (ikTarget != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(ikTarget.position, 0.05f);
            
            // Draw Y movement indicator
            if (Mathf.Abs(targetYDelta) > 0.001f)
            {
                Gizmos.color = targetYDelta > 0 ? Color.green : Color.red;
                Vector3 start = ikTarget.position;
                Vector3 end = start + Vector3.up * targetYDelta * 10f;
                Gizmos.DrawLine(start, end);
                Gizmos.DrawWireCube(end, Vector3.one * 0.02f);
            }
        }
    }
    
    void DrawTransformAxes(Transform t, float size)
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(t.position, t.right * size);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(t.position, t.up * size);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(t.position, t.forward * size);
    }
    
    void DrawLabel(Vector3 position, string text, Color color)
    {
        #if UNITY_EDITOR
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.Label(position, text);
        #endif
    }
    
    [ContextMenu("Test Rotation Inversion")]
    public void TestRotationInversion()
    {
        if (link4Transform != null)
        {
            // Apply test rotation
            Vector3 testRotation = link4Transform.localEulerAngles;
            testRotation.x += 10f;
            link4Transform.localRotation = Quaternion.Euler(testRotation);
            
            Debug.Log($"[CustomRotationSolver] Test rotation applied. New rotation: {testRotation}");
        }
    }
    
    [ContextMenu("Reset Settings")]
    public void ResetSettings()
    {
        link4Settings = new RotationInversionSettings
        {
            invertX = true,
            invertY = false,
            invertZ = false,
            inversionStrength = 1f
        };
        smoothingFactor = 0.3f;
        compensationMode = CompensationMode.PostProcess;
        link4RotationHistory.Clear();
        
        Debug.Log("[CustomRotationSolver] Settings reset to defaults");
    }
}