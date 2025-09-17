using UnityEngine;
using SmartTeaching.Motion;

/// <summary>
/// Helper script to set up the TargetTransform to Joint mapping system
/// </summary>
[RequireComponent(typeof(TargetTransformToJointMapper))]
public class TargetTransformMapperSetup : MonoBehaviour
{
    [Header("Auto Setup")]
    [Tooltip("Automatically configure on Start")]
    public bool autoSetup = true;
    
    [Header("Configuration")]
    [Tooltip("Enable debug logging during setup")]
    public bool debugSetup = true;
    
    void Start()
    {
        if (autoSetup)
        {
            SetupTargetTransformMapping();
        }
    }
    
    [ContextMenu("Setup Target Transform Mapping")]
    public void SetupTargetTransformMapping()
    {
        Debug.Log("[TargetTransformMapperSetup] Starting automatic setup...");
        
        // Get or add the mapper component
        TargetTransformToJointMapper mapper = GetComponent<TargetTransformToJointMapper>();
        if (mapper == null)
        {
            mapper = gameObject.AddComponent<TargetTransformToJointMapper>();
            Debug.Log("[TargetTransformMapperSetup] Added TargetTransformToJointMapper component");
        }
        
        // Find and assign TargetTransform
        if (mapper.targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
            {
                mapper.targetTransform = targetObj.transform;
                Debug.Log($"[TargetTransformMapperSetup] Found and assigned TargetTransform: {targetObj.name}");
            }
            else
            {
                Debug.LogWarning("[TargetTransformMapperSetup] TargetTransform GameObject not found in scene!");
            }
        }
        
        // Find robot and joints
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            // Try alternative robot names
            robot = GameObject.Find("RB10_1300E");
            if (robot == null)
            {
                robot = GameObject.Find("Robot");
            }
        }
        
        if (robot != null)
        {
            Debug.Log($"[TargetTransformMapperSetup] Found robot: {robot.name}");
            
            // Get all ArticulationBody components
            ArticulationBody[] joints = robot.GetComponentsInChildren<ArticulationBody>();
            mapper.jointBodies = joints;
            Debug.Log($"[TargetTransformMapperSetup] Found {joints.Length} joint bodies");
            
            // Assign specific joints
            if (joints.Length > 3)
            {
                mapper.link4Body = joints[3]; // Joint 4 (index 3)
                Debug.Log($"[TargetTransformMapperSetup] Assigned Link4: {joints[3].name}");
            }
            
            if (joints.Length > 5)
            {
                mapper.link6Body = joints[5]; // Joint 6 (index 5)
                Debug.Log($"[TargetTransformMapperSetup] Assigned Link6: {joints[5].name}");
            }
        }
        else
        {
            Debug.LogError("[TargetTransformMapperSetup] Robot GameObject not found in scene!");
        }
        
        // Configure default settings
        mapper.enableMapping = true;
        mapper.xAxisToLink4Scale = 1f;
        mapper.yAxisToLink6Scale = 1f;
        mapper.invertXAxis = false;
        mapper.invertYAxis = false;
        mapper.link4Limits = new Vector2(-360f, 360f);
        mapper.link6Limits = new Vector2(-360f, 360f);
        mapper.debugLogging = debugSetup;
        mapper.showGizmos = true;
        
        Debug.Log("[TargetTransformMapperSetup] Default settings configured");
        
        // Disable link6 fixed angle in all recorders
        DisableLink6FixedAngleInRecorders();
        
        Debug.Log("[TargetTransformMapperSetup] ✅ Setup completed successfully!");
        Debug.Log("[TargetTransformMapperSetup] TargetTransform X-axis rotation will now control Link4");
        Debug.Log("[TargetTransformMapperSetup] TargetTransform Y-axis rotation will now control Link6");
    }
    
    void DisableLink6FixedAngleInRecorders()
    {
        // Find all motion recorders
        var allMonoBehaviours = FindObjectsOfType<MonoBehaviour>();
        int disabledCount = 0;
        
        foreach (var mb in allMonoBehaviours)
        {
            System.Type type = mb.GetType();
            
            // Check if it's a recorder type
            if (type.Name.Contains("MotionRecorder") || 
                type.Name.Contains("UltimateMotionRecorder") ||
                type.Name.Contains("RobustMotionRecorder") ||
                type.Name.Contains("DirectJointRecorder"))
            {
                // Use reflection to find and disable forceLink6Angle
                var forceLink6Field = type.GetField("forceLink6Angle",
                    System.Reflection.BindingFlags.Public | 
                    System.Reflection.BindingFlags.Instance);
                
                if (forceLink6Field != null)
                {
                    bool currentValue = (bool)forceLink6Field.GetValue(mb);
                    if (currentValue)
                    {
                        forceLink6Field.SetValue(mb, false);
                        disabledCount++;
                        Debug.Log($"[TargetTransformMapperSetup] Disabled forceLink6Angle in {type.Name} on {mb.gameObject.name}");
                    }
                }
            }
        }
        
        if (disabledCount > 0)
        {
            Debug.Log($"[TargetTransformMapperSetup] Disabled link6 fixed angle in {disabledCount} recorder(s)");
        }
        else
        {
            Debug.Log("[TargetTransformMapperSetup] No active recorders with link6 fixed angle found");
        }
    }
    
    [ContextMenu("Test Current Configuration")]
    void TestConfiguration()
    {
        TargetTransformToJointMapper mapper = GetComponent<TargetTransformToJointMapper>();
        if (mapper == null)
        {
            Debug.LogError("[TargetTransformMapperSetup] TargetTransformToJointMapper component not found!");
            return;
        }
        
        Debug.Log("[TargetTransformMapperSetup] === Current Configuration ===");
        Debug.Log($"Target Transform: {(mapper.targetTransform != null ? mapper.targetTransform.name : "NOT SET")}");
        Debug.Log($"Link4 Body: {(mapper.link4Body != null ? mapper.link4Body.name : "NOT SET")}");
        Debug.Log($"Link6 Body: {(mapper.link6Body != null ? mapper.link6Body.name : "NOT SET")}");
        Debug.Log($"Mapping Enabled: {mapper.enableMapping}");
        Debug.Log($"X-Axis to Link4 Scale: {mapper.xAxisToLink4Scale}");
        Debug.Log($"Y-Axis to Link6 Scale: {mapper.yAxisToLink6Scale}");
        Debug.Log($"Invert X-Axis: {mapper.invertXAxis}");
        Debug.Log($"Invert Y-Axis: {mapper.invertYAxis}");
        
        if (mapper.targetTransform != null)
        {
            Vector3 rotation = mapper.targetTransform.rotation.eulerAngles;
            Debug.Log($"Current Target Rotation: X={rotation.x:F2}°, Y={rotation.y:F2}°, Z={rotation.z:F2}°");
            Debug.Log($"Current Link4 Angle: {mapper.GetCurrentLink4Angle():F2}°");
            Debug.Log($"Current Link6 Angle: {mapper.GetCurrentLink6Angle():F2}°");
        }
    }
}