using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

/// <summary>
/// Motion_Tracking 프로젝트의 _Hybrid IK_rb10_1300e(CCD_PLUS_FABRIK) 구현
/// RB10 로봇을 위한 완전한 Hybrid IK 설정
/// </summary>
[System.Serializable]
public class HybridIK_RB10_Setup : MonoBehaviour
{
    [Header("=== RB10 Robot IK Configuration ===")]
    [Space(10)]
    
    [Header("IK Chain Setup")]
    [Tooltip("Root node of the IK chain (link0)")]
    public Transform rootNode;
    
    [Tooltip("End effector (TCP)")]
    public Transform endNode;
    
    [Tooltip("Target to follow")]
    public Transform targetTransform;
    
    [Header("IK Mode Settings")]
    [Tooltip("IK solving mode")]
    public IKMode mode = IKMode.CCD_PLUS_FABRIK;
    
    [Tooltip("Number of iterations per frame")]
    [Range(1, 50)]
    public int numIterations = 20;
    
    [Tooltip("Joint limit strength")]
    [Range(0f, 1f)]
    public float jointLimitStrength = 0.8f;
    
    [Header("Joint Configuration")]
    [Tooltip("Enable joint limits")]
    public bool enableJointLimits = true;
    
    [Tooltip("Use strict joint limits")]
    public bool useStrictLimits = true;
    
    [Tooltip("Enable stretch motion")]
    public bool enableStretch = false;
    
    [Header("Constraint Settings")]
    [Tooltip("Enable keyframe constraints")]
    public bool enableKeyframeConstraints = false;
    
    [Tooltip("Strictly project to keyframe space")]
    public bool strictlyProjectToKeyframeSpace = false;
    
    [Header("Motion Motor Constraints")]
    [Tooltip("Use angular motion motor constraints")]
    public bool useAngularMotionMotorConstraints = false;
    
    [Tooltip("Use stretch motion motor constraints")]
    public bool useStretchMotionMotorConstraints = false;
    
    [Header("ArticulationBody Integration")]
    [Tooltip("ArticulationBody joints for physics")]
    public ArticulationBody[] articulationJoints;
    
    [Tooltip("Drive stiffness for ArticulationBody")]
    public float driveStiffness = 20000f;
    
    [Tooltip("Drive damping for ArticulationBody")]
    public float driveDamping = 2000f;
    
    [Tooltip("Drive force limit")]
    public float driveForceLimit = 1000f;
    
    [Header("Runtime Settings")]
    [Tooltip("Enable IK solving")]
    public bool ikActive = true;
    
    [Tooltip("Smoothing factor for joint movement")]
    [Range(0f, 1f)]
    public float smoothingFactor = 0.3f;
    
    [Header("Debug")]
    [Tooltip("Show debug information")]
    public bool showDebugInfo = true;
    
    [Tooltip("Draw IK chain gizmos")]
    public bool drawGizmos = true;
    
    // Private members
    private Component hybridIK;
    private bool isInitialized = false;
    private List<Transform> jointTransforms = new List<Transform>();
    private float[] currentJointAngles;
    private float[] targetJointAngles;
    
    // IK Mode enum
    public enum IKMode
    {
        FABRIK = 0,
        CCD = 1,
        CCD_PLUS_FABRIK = 2  // Hybrid mode
    }
    
    void Awake()
    {
        InitializeRobot();
    }
    
    void InitializeRobot()
    {
        // Find or create HybridIK component
        FindOrCreateHybridIK();
        
        // Auto-find robot components if not assigned
        if (rootNode == null || endNode == null)
        {
            AutoFindRobotComponents();
        }
        
        // Find or create target
        if (targetTransform == null)
        {
            CreateOrFindTarget();
        }
        
        // Collect ArticulationBody joints
        if (articulationJoints == null || articulationJoints.Length == 0)
        {
            CollectArticulationJoints();
        }
        
        // Initialize arrays
        currentJointAngles = new float[6];
        targetJointAngles = new float[6];
    }
    
    void FindOrCreateHybridIK()
    {
        // Try to find existing HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && (comp.GetType().Name == "HybridIK_Ex" || 
                                  comp.GetType().Name == "_HybridIK" ||
                                  comp.GetType().Name.Contains("HybridIK")))
            {
                hybridIK = comp;
                Debug.Log($"[HybridIK_RB10] Found existing HybridIK component: {comp.GetType().Name}");
                break;
            }
        }
        
        // If not found, try to add it
        if (hybridIK == null)
        {
            Debug.LogWarning("[HybridIK_RB10] HybridIK component not found! Please add HybridIK_Ex component manually.");
        }
    }
    
    void AutoFindRobotComponents()
    {
        // Find root node (link0)
        if (rootNode == null)
        {
            rootNode = transform.Find("link0");
            if (rootNode == null)
            {
                rootNode = transform.Find("base_link");
            }
            
            if (rootNode != null)
            {
                Debug.Log($"[HybridIK_RB10] Found root node: {rootNode.name}");
            }
        }
        
        // Find end node (TCP)
        if (endNode == null)
        {
            // Navigate through hierarchy to find TCP
            Transform link6 = FindDeepChild(transform, "link6");
            if (link6 != null)
            {
                endNode = link6.Find("tcp");
                if (endNode == null)
                {
                    endNode = link6.Find("tool0");
                }
                if (endNode == null)
                {
                    // Create TCP as child of link6
                    GameObject tcpObj = new GameObject("tcp");
                    tcpObj.transform.SetParent(link6);
                    tcpObj.transform.localPosition = new Vector3(0, 0, 0.1f);
                    tcpObj.transform.localRotation = Quaternion.identity;
                    endNode = tcpObj.transform;
                    Debug.Log("[HybridIK_RB10] Created TCP at link6");
                }
                
                if (endNode != null)
                {
                    Debug.Log($"[HybridIK_RB10] Found end node: {endNode.name}");
                }
            }
        }
        
        // Collect joint transforms
        jointTransforms.Clear();
        for (int i = 1; i <= 6; i++)
        {
            Transform joint = FindDeepChild(transform, $"link{i}");
            if (joint != null)
            {
                jointTransforms.Add(joint);
            }
        }
        Debug.Log($"[HybridIK_RB10] Found {jointTransforms.Count} joint transforms");
    }
    
    void CreateOrFindTarget()
    {
        GameObject targetObj = GameObject.Find("TargetTransform");
        if (targetObj == null)
        {
            targetObj = GameObject.Find("IKTarget");
        }
        
        if (targetObj == null)
        {
            // Create target with visual indicator
            targetObj = new GameObject("TargetTransform");
            
            // Add visual sphere
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(targetObj.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * 0.05f;
            
            // Set material color
            Renderer renderer = sphere.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(1f, 0.8f, 0f, 0.8f);
            
            // Remove collider
            Destroy(sphere.GetComponent<Collider>());
            
            Debug.Log("[HybridIK_RB10] Created TargetTransform with visual indicator");
        }
        
        targetTransform = targetObj.transform;
        
        // Position target at end effector initially
        if (endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
        }
    }
    
    void CollectArticulationJoints()
    {
        List<ArticulationBody> joints = new List<ArticulationBody>();
        
        // Find ArticulationBody components in joint transforms
        foreach (Transform joint in jointTransforms)
        {
            ArticulationBody ab = joint.GetComponent<ArticulationBody>();
            if (ab != null)
            {
                joints.Add(ab);
                
                // Configure drive parameters
                var drive = ab.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                ab.xDrive = drive;
            }
        }
        
        articulationJoints = joints.ToArray();
        Debug.Log($"[HybridIK_RB10] Found {articulationJoints.Length} ArticulationBody joints");
    }
    
    void Start()
    {
        StartCoroutine(InitializeIKSystem());
    }
    
    IEnumerator InitializeIKSystem()
    {
        // Wait a frame to ensure all components are ready
        yield return null;
        
        if (hybridIK != null)
        {
            ConfigureHybridIK();
            InitializeIKChain();
            isInitialized = true;
            Debug.Log("[HybridIK_RB10] IK system initialized successfully!");
        }
        else
        {
            Debug.LogError("[HybridIK_RB10] Cannot initialize - HybridIK component missing!");
        }
    }
    
    void ConfigureHybridIK()
    {
        if (hybridIK == null) return;
        
        System.Type ikType = hybridIK.GetType();
        
        // Set basic configuration
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
        
        // Set IK parameters
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "mode", (int)mode);
        
        // Set joint limits
        SetField(ikType, hybridIK, "enableJointLimits", enableJointLimits);
        SetField(ikType, hybridIK, "useStrictLimits", useStrictLimits);
        
        // Set constraints
        SetField(ikType, hybridIK, "enableKeyframeConstraints", enableKeyframeConstraints);
        SetField(ikType, hybridIK, "strictlyProjectToKeyframeSpace", strictlyProjectToKeyframeSpace);
        
        // Set motion constraints
        SetField(ikType, hybridIK, "useAngularMotionMotorConstraints", useAngularMotionMotorConstraints);
        SetField(ikType, hybridIK, "useStretchMotionMotorConstraints", useStretchMotionMotorConstraints);
        SetField(ikType, hybridIK, "enableStretch", enableStretch);
        
        // Set IK as active
        SetField(ikType, hybridIK, "ikActive", ikActive);
        
        Debug.Log("[HybridIK_RB10] HybridIK configured with CCD_PLUS_FABRIK mode");
    }
    
    void InitializeIKChain()
    {
        if (hybridIK == null) return;
        
        System.Type ikType = hybridIK.GetType();
        
        // Clear existing nodes
        SetField(ikType, hybridIK, "nodes", null);
        
        // Reset and process chain
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
            Debug.Log("[HybridIK_RB10] Called ResetAll");
        }
        
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
            Debug.Log("[HybridIK_RB10] Called ProcessChain");
        }
        
        // Check if nodes were created
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"[HybridIK_RB10] IK chain initialized with {nodes.Count} nodes");
            }
        }
    }
    
    void Update()
    {
        if (!isInitialized || !ikActive || hybridIK == null) return;
        
        // Update target position in HybridIK
        if (targetTransform != null)
        {
            System.Type ikType = hybridIK.GetType();
            SetField(ikType, hybridIK, "targetTransform", targetTransform);
            SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
        }
        
        // Simple mouse control for testing
        HandleMouseInput();
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !ikActive) return;
        
        // Apply IK results to ArticulationBodies
        ApplyIKToArticulation();
    }
    
    void ApplyIKToArticulation()
    {
        if (articulationJoints == null || jointTransforms == null) return;
        
        for (int i = 0; i < articulationJoints.Length && i < jointTransforms.Count; i++)
        {
            var joint = articulationJoints[i];
            var transform = jointTransforms[i];
            
            if (joint != null && transform != null)
            {
                // Get local rotation and convert to angle
                Quaternion localRot = transform.localRotation;
                float angle = GetJointAngle(localRot, i);
                
                // Smooth the angle
                targetJointAngles[i] = angle;
                currentJointAngles[i] = Mathf.Lerp(currentJointAngles[i], targetJointAngles[i], smoothingFactor);
                
                // Apply to ArticulationBody
                var drive = joint.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.target = currentJointAngles[i];
                joint.xDrive = drive;
            }
        }
    }
    
    float GetJointAngle(Quaternion localRotation, int jointIndex)
    {
        // RB10 joint axes: base Z, shoulder Y, elbow Y, wrist1 Y, wrist2 Z, wrist3 Y
        Vector3 axis = (jointIndex == 0 || jointIndex == 4) ? Vector3.forward : Vector3.up;
        
        localRotation.ToAngleAxis(out float angle, out Vector3 rotAxis);
        float sign = Vector3.Dot(rotAxis, axis) >= 0 ? 1f : -1f;
        angle *= sign;
        
        // Joint limits for RB10
        float[] minLimits = { -180, -130, -162, -180, -180, -180 };
        float[] maxLimits = { 180, 130, 162, 180, 180, 180 };
        
        return Mathf.Clamp(angle, minLimits[jointIndex], maxLimits[jointIndex]);
    }
    
    void HandleMouseInput()
    {
        if (targetTransform == null) return;
        
        // Left mouse button - drag in XZ plane
        if (Input.GetMouseButton(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, targetTransform.position);
            
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 hitPoint = ray.GetPoint(distance);
                Vector3 newPos = new Vector3(hitPoint.x, targetTransform.position.y, hitPoint.z);
                targetTransform.position = Vector3.Lerp(targetTransform.position, newPos, 0.1f);
            }
        }
        
        // Right mouse button - adjust height
        if (Input.GetMouseButton(1))
        {
            float mouseY = Input.GetAxis("Mouse Y");
            targetTransform.position += Vector3.up * mouseY * 0.01f;
        }
        
        // Scroll wheel - move forward/backward
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            Vector3 forward = Camera.main.transform.forward;
            forward.y = 0;
            forward.Normalize();
            targetTransform.position += forward * scroll * 0.5f;
        }
        
        // R key - reset to TCP position
        if (Input.GetKeyDown(KeyCode.R) && endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
        }
    }
    
    void SetField(System.Type type, object obj, string fieldName, object value)
    {
        var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (field != null)
        {
            field.SetValue(obj, value);
        }
        else
        {
            var property = type.GetProperty(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(obj, value);
            }
        }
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
        if (!drawGizmos) return;
        
        // Draw IK chain
        if (jointTransforms != null && jointTransforms.Count > 0)
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < jointTransforms.Count - 1; i++)
            {
                if (jointTransforms[i] != null && jointTransforms[i + 1] != null)
                {
                    Gizmos.DrawLine(jointTransforms[i].position, jointTransforms[i + 1].position);
                    Gizmos.DrawWireSphere(jointTransforms[i].position, 0.02f);
                }
            }
        }
        
        // Draw root node
        if (rootNode != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(rootNode.position, 0.03f);
        }
        
        // Draw end effector
        if (endNode != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(endNode.position, 0.03f);
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.04f);
            
            // Draw line from end to target
            if (endNode != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
                Gizmos.DrawLine(endNode.position, targetTransform.position);
                
                // Draw distance text
                float dist = Vector3.Distance(endNode.position, targetTransform.position);
                if (showDebugInfo && dist > 0.01f)
                {
                    Vector3 midPoint = (endNode.position + targetTransform.position) / 2f;
                    // Distance will be shown in Scene view
                }
            }
        }
    }
    
    [ContextMenu("Reset IK System")]
    public void ResetIKSystem()
    {
        if (hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (resetMethod != null)
            {
                resetMethod.Invoke(hybridIK, null);
            }
        }
        
        // Reset angles
        if (currentJointAngles != null)
        {
            for (int i = 0; i < currentJointAngles.Length; i++)
            {
                currentJointAngles[i] = 0f;
                targetJointAngles[i] = 0f;
            }
        }
        
        // Reset ArticulationBodies
        if (articulationJoints != null)
        {
            foreach (var joint in articulationJoints)
            {
                if (joint != null)
                {
                    var drive = joint.xDrive;
                    drive.target = 0f;
                    joint.xDrive = drive;
                }
            }
        }
        
        // Reset target position
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
        }
        
        Debug.Log("[HybridIK_RB10] IK system reset complete");
    }
    
    [ContextMenu("Reinitialize IK")]
    public void ReinitializeIK()
    {
        isInitialized = false;
        InitializeRobot();
        StartCoroutine(InitializeIKSystem());
    }
}