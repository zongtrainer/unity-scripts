using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

/// <summary>
/// RB10 로봇을 위한 Hybrid IK 컨트롤러
/// ArticulationBody와 HybridIK를 연동하여 TargetTransform을 따라가도록 구현
/// </summary>
public class RB10HybridIKController : MonoBehaviour
{
    [Header("Robot Configuration")]
    [Tooltip("Robot root GameObject with ArticulationBody components")]
    public GameObject robotRoot;
    
    [Tooltip("ArticulationBody joints (link1 to link6)")]
    public ArticulationBody[] articulationJoints;
    
    [Tooltip("Transform chain from root to end effector")]
    public Transform[] transformChain;
    
    [Header("IK Configuration")]
    [Tooltip("Root of IK chain (usually link0 or base_link)")]
    public Transform ikRootNode;
    
    [Tooltip("End effector (TCP)")]
    public Transform ikEndNode;
    
    [Tooltip("Target to follow")]
    public Transform targetTransform;
    
    [Header("IK Settings")]
    [Range(1, 50)]
    public int numIterations = 10;
    
    [Range(0f, 1f)]
    public float jointLimitStrength = 0.8f;
    
    [Range(0f, 1f)]
    public float smoothingFactor = 0.3f;
    
    public bool enableIK = true;
    public bool useConstraints = true;
    public bool enableDebugVisualization = true;
    
    [Header("Joint Limits (Degrees)")]
    public float[] minJointAngles = new float[] { -180, -130, -162, -180, -180, -180 };
    public float[] maxJointAngles = new float[] { 180, 130, 162, 180, 180, 180 };
    
    [Header("Drive Settings")]
    public float driveStiffness = 10000000f;  // Increased for better response
    public float driveDamping = 1000000f;     // Increased for stability
    public float driveForceLimit = float.MaxValue;  // Maximum force for immediate response
    
    // Private members
    private Component hybridIK;
    private bool isInitialized = false;
    private float[] currentJointAngles;
    private float[] targetJointAngles;
    private List<Transform> nodeTransforms = new List<Transform>();
    
    void Awake()
    {
        // Get HybridIK component
        hybridIK = GetComponent(System.Type.GetType("HybridIK_Ex"));
        if (hybridIK == null)
        {
            // Try alternative name
            Component[] components = GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp != null && (comp.GetType().Name == "HybridIK_Ex" || comp.GetType().Name.Contains("HybridIK")))
                {
                    hybridIK = comp;
                    break;
                }
            }
        }
        if (hybridIK == null)
        {
            Debug.LogError("[RB10HybridIKController] HybridIK component not found!");
            enabled = false;
            return;
        }
        
        // Auto-find robot components if not assigned
        if (robotRoot == null)
        {
            robotRoot = GameObject.Find("rb10_1300e");
            if (robotRoot == null)
            {
                // Try alternative names
                robotRoot = GameObject.Find("RB10");
                if (robotRoot == null)
                    robotRoot = GameObject.Find("Robot");
            }
        }
        
        // Auto-find root and end nodes
        if (ikRootNode == null && robotRoot != null)
        {
            ikRootNode = robotRoot.transform.Find("link0");
            if (ikRootNode == null)
                ikRootNode = robotRoot.transform.Find("base_link");
        }
        
        if (ikEndNode == null && robotRoot != null)
        {
            // Navigate through hierarchy to find TCP
            Transform link6 = FindDeepChild(robotRoot.transform, "link6");
            if (link6 != null)
            {
                ikEndNode = link6.Find("tcp");
                if (ikEndNode == null)
                    ikEndNode = link6.Find("tool0");
                if (ikEndNode == null)
                    ikEndNode = link6; // Use link6 itself as fallback
            }
        }
        
        // Auto-find target
        if (targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
                targetTransform = targetObj.transform;
        }
        
        // Initialize arrays
        currentJointAngles = new float[6];
        targetJointAngles = new float[6];
    }
    
    void Start()
    {
        StartCoroutine(InitializeIKSystem());
    }
    
    IEnumerator InitializeIKSystem()
    {
        // Wait a frame to ensure all components are ready
        yield return null;
        
        // Collect ArticulationBody joints
        if (articulationJoints == null || articulationJoints.Length == 0)
        {
            CollectArticulationBodies();
        }
        
        // Build transform chain
        if (transformChain == null || transformChain.Length == 0)
        {
            BuildTransformChain();
        }
        
        // Configure HybridIK
        ConfigureHybridIK();
        
        // Initialize the IK chain
        InitializeIKChain();
        
        // Set initial target position
        if (targetTransform != null && ikEndNode != null)
        {
            targetTransform.position = ikEndNode.position;
            targetTransform.rotation = ikEndNode.rotation;
        }
        
        isInitialized = true;
        Debug.Log("[RB10HybridIKController] Initialization complete!");
    }
    
    void CollectArticulationBodies()
    {
        List<ArticulationBody> joints = new List<ArticulationBody>();
        
        // Find link1 through link6
        for (int i = 1; i <= 6; i++)
        {
            string linkName = $"link{i}";
            Transform linkTransform = FindDeepChild(robotRoot.transform, linkName);
            
            if (linkTransform != null)
            {
                ArticulationBody ab = linkTransform.GetComponent<ArticulationBody>();
                if (ab != null)
                {
                    joints.Add(ab);
                    Debug.Log($"[RB10HybridIKController] Found ArticulationBody: {linkName}");
                }
            }
        }
        
        articulationJoints = joints.ToArray();
    }
    
    void BuildTransformChain()
    {
        List<Transform> chain = new List<Transform>();
        
        // Start from root
        if (ikRootNode != null)
        {
            chain.Add(ikRootNode);
            
            // Add all links in order
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                Transform link = FindDeepChild(ikRootNode, linkName);
                if (link != null)
                {
                    chain.Add(link);
                    nodeTransforms.Add(link);
                }
            }
            
            // Add end effector
            if (ikEndNode != null && !chain.Contains(ikEndNode))
            {
                chain.Add(ikEndNode);
            }
        }
        
        transformChain = chain.ToArray();
        Debug.Log($"[RB10HybridIKController] Built transform chain with {transformChain.Length} nodes");
    }
    
    void ConfigureHybridIK()
    {
        if (hybridIK == null) return;
        
        // Set basic configuration using reflection
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "rootNode", ikRootNode);
        SetField(ikType, hybridIK, "endNode", ikEndNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "useStrictLimits", true);
        SetField(ikType, hybridIK, "mode", 2); // 2 = Hybrid mode
        
        // Enable constraints
        SetField(ikType, hybridIK, "enableKeyframeConstraints", useConstraints);
        
        Debug.Log("[RB10HybridIKController] HybridIK configured");
    }
    
    void InitializeIKChain()
    {
        if (hybridIK == null) return;
        
        // Reset and process chain using reflection
        System.Type ikType = hybridIK.GetType();
        
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
            resetMethod.Invoke(hybridIK, null);
        
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
            processMethod.Invoke(hybridIK, null);
        
        // Check nodes
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"[RB10HybridIKController] IK chain initialized with {nodes.Count} nodes");
            }
        }
    }
    
    void Update()
    {
        if (!isInitialized || !enableIK) return;
        
        // Update target position in HybridIK using reflection
        if (targetTransform != null && hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            SetField(ikType, hybridIK, "targetTransform", targetTransform);
            SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || !enableIK) return;
        
        // After IK solving, apply the results to ArticulationBodies
        ApplyIKToArticulation();
    }
    
    void FixedUpdate()
    {
        if (!isInitialized || !enableIK) return;
        
        // Apply physics updates in FixedUpdate for better physics simulation
        ApplyIKToArticulation();
        
        // Force physics simulation step if needed
        if (articulationJoints != null && articulationJoints.Length > 0)
        {
            // Ensure solver iterations are high enough
            foreach (var joint in articulationJoints)
            {
                if (joint != null)
                {
                    joint.solverIterations = 20;
                    joint.solverVelocityIterations = 10;
                }
            }
        }
    }
    
    void ApplyIKToArticulation()
    {
        if (articulationJoints == null || transformChain == null) return;
        
        // Extract angles from transform rotations and apply to ArticulationBodies
        for (int i = 0; i < articulationJoints.Length && i < nodeTransforms.Count; i++)
        {
            var joint = articulationJoints[i];
            var transform = nodeTransforms[i];
            
            if (joint != null && transform != null)
            {
                // Get the local rotation
                Quaternion localRot = transform.localRotation;
                
                // Convert to angle based on joint axis
                float angle = GetJointAngle(localRot, i);
                
                // Smooth the angle
                targetJointAngles[i] = angle;
                currentJointAngles[i] = Mathf.Lerp(currentJointAngles[i], targetJointAngles[i], smoothingFactor);
                
                // Apply to ArticulationBody with improved physics response
                var drive = joint.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.driveType = ArticulationDriveType.Target;
                drive.target = currentJointAngles[i]; // ArticulationBody expects degrees
                joint.xDrive = drive;
                
                // Force immediate update using SetDriveTarget
                joint.SetDriveTarget(ArticulationDriveAxis.X, currentJointAngles[i]);
                
                // For critical joints (link4 and link6), also set joint position directly
                if (joint.name.ToLower().Contains("link4") || joint.name.ToLower().Contains("link6"))
                {
                    float radians = currentJointAngles[i] * Mathf.Deg2Rad;
                    joint.jointPosition = new ArticulationReducedSpace(radians);
                }
            }
        }
    }
    
    float GetJointAngle(Quaternion localRotation, int jointIndex)
    {
        // Extract angle based on joint axis configuration
        // RB10 joint axes: base Z, shoulder Y, elbow Y, wrist1 Y, wrist2 Z, wrist3 Y
        Vector3 axis = Vector3.up; // Default Y axis
        
        if (jointIndex == 0 || jointIndex == 4) // Base and wrist2 use Z axis
        {
            axis = Vector3.forward;
        }
        
        // Get angle from quaternion
        localRotation.ToAngleAxis(out float angle, out Vector3 rotAxis);
        
        // Determine sign based on axis alignment
        float sign = Vector3.Dot(rotAxis, axis) >= 0 ? 1f : -1f;
        angle *= sign;
        
        // Clamp to joint limits
        angle = Mathf.Clamp(angle, minJointAngles[jointIndex], maxJointAngles[jointIndex]);
        
        return angle;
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
        if (!enableDebugVisualization) return;
        
        // Draw IK chain
        if (transformChain != null && transformChain.Length > 1)
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < transformChain.Length - 1; i++)
            {
                if (transformChain[i] != null && transformChain[i + 1] != null)
                {
                    Gizmos.DrawLine(transformChain[i].position, transformChain[i + 1].position);
                    Gizmos.DrawWireSphere(transformChain[i].position, 0.02f);
                }
            }
        }
        
        // Draw end effector
        if (ikEndNode != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(ikEndNode.position, 0.03f);
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.04f);
            Gizmos.DrawWireCube(targetTransform.position, Vector3.one * 0.05f);
            
            // Draw line from end to target
            if (ikEndNode != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
                Gizmos.DrawLine(ikEndNode.position, targetTransform.position);
            }
        }
    }
    
    [ContextMenu("Reset IK")]
    public void ResetIK()
    {
        if (hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (resetMethod != null)
                resetMethod.Invoke(hybridIK, null);
        }
        
        // Reset joint angles
        for (int i = 0; i < currentJointAngles.Length; i++)
        {
            currentJointAngles[i] = 0f;
            targetJointAngles[i] = 0f;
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
        if (targetTransform != null && ikEndNode != null)
        {
            targetTransform.position = ikEndNode.position;
            targetTransform.rotation = ikEndNode.rotation;
        }
    }
}