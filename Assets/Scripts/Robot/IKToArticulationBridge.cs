using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// Bridges HybridIK solver output to ArticulationBody joints
/// Converts IK joint rotations to ArticulationBody drive targets
/// </summary>
public class IKToArticulationBridge : MonoBehaviour
{
    [Header("Robot Configuration")]
    public GameObject robotRoot;
    public List<ArticulationBody> articulationJoints = new List<ArticulationBody>();
    
    [Header("Drive Settings")]
    public float driveStiffness = 10000f;
    public float driveDamping = 1000f;
    public float driveForceLimit = 1000f;
    public float smoothingFactor = 0.5f;
    
    [Header("Joint Mapping")]
    [Tooltip("Maps IK joint transforms to ArticulationBody components")]
    public List<JointMapping> jointMappings = new List<JointMapping>();
    
    [System.Serializable]
    public class JointMapping
    {
        public string jointName;
        public Transform ikTransform;
        public ArticulationBody articulationBody;
        public int axisIndex = 0; // 0=X, 1=Y, 2=Z
        public float angleOffset = 0f;
        public float angleMultiplier = 1f;
    }
    
    private Component hybridIK;
    private bool isInitialized = false;
    private float[] targetAngles;
    private float[] currentAngles;
    
    void Start()
    {
        StartCoroutine(Initialize());
    }
    
    IEnumerator Initialize()
    {
        // Wait for IK to initialize
        yield return new WaitForSeconds(0.5f);
        
        // Find HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name == "_HybridIK")
            {
                hybridIK = comp;
                break;
            }
        }
        if (hybridIK == null)
        {
            Debug.LogError("[IKToArticulationBridge] No _HybridIK component found!");
            enabled = false;
            yield break;
        }
        
        // Auto-find robot root if not assigned
        if (robotRoot == null)
        {
            robotRoot = gameObject;
        }
        
        // Auto-find ArticulationBody joints
        if (articulationJoints.Count == 0)
        {
            FindArticulationJoints();
        }
        
        // Auto-create joint mappings
        if (jointMappings.Count == 0)
        {
            CreateJointMappings();
        }
        
        // Initialize angle arrays
        targetAngles = new float[articulationJoints.Count];
        currentAngles = new float[articulationJoints.Count];
        
        // Configure ArticulationBody drives
        ConfigureArticulationDrives();
        
        isInitialized = true;
        Debug.Log($"[IKToArticulationBridge] Initialized with {articulationJoints.Count} joints");
    }
    
    void FindArticulationJoints()
    {
        articulationJoints.Clear();
        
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
                    articulationJoints.Add(ab);
                    Debug.Log($"[IKToArticulationBridge] Found ArticulationBody: {linkName}");
                }
            }
        }
    }
    
    void CreateJointMappings()
    {
        jointMappings.Clear();
        
        // Create mappings for each ArticulationBody
        for (int i = 0; i < articulationJoints.Count; i++)
        {
            var ab = articulationJoints[i];
            if (ab != null)
            {
                JointMapping mapping = new JointMapping();
                mapping.jointName = ab.name;
                mapping.ikTransform = ab.transform;
                mapping.articulationBody = ab;
                
                // RB10 joint axis configuration
                // link1: Z axis (base rotation)
                // link2: Y axis (shoulder)
                // link3: Y axis (elbow)
                // link4: Y axis (wrist1)
                // link5: Z axis (wrist2)
                // link6: Y axis (wrist3)
                if (i == 0 || i == 4) // link1 or link5
                {
                    mapping.axisIndex = 2; // Z axis
                }
                else
                {
                    mapping.axisIndex = 1; // Y axis
                }
                
                jointMappings.Add(mapping);
            }
        }
        
        Debug.Log($"[IKToArticulationBridge] Created {jointMappings.Count} joint mappings");
    }
    
    void ConfigureArticulationDrives()
    {
        foreach (var ab in articulationJoints)
        {
            if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                var drive = ab.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                ab.xDrive = drive;
                
                Debug.Log($"[IKToArticulationBridge] Configured drive for {ab.name}");
            }
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || hybridIK == null) return;
        
        // Apply IK results to ArticulationBodies
        ApplyIKToArticulation();
    }
    
    void ApplyIKToArticulation()
    {
        // Get IK joint rotations and apply to ArticulationBodies
        for (int i = 0; i < jointMappings.Count; i++)
        {
            var mapping = jointMappings[i];
            if (mapping.articulationBody == null || mapping.ikTransform == null)
                continue;
            
            // Get the local rotation from IK
            Quaternion localRotation = mapping.ikTransform.localRotation;
            
            // Convert to angle based on axis
            float angle = GetAngleFromRotation(localRotation, mapping.axisIndex);
            
            // Apply offset and multiplier
            angle = (angle + mapping.angleOffset) * mapping.angleMultiplier;
            
            // Smooth the angle
            targetAngles[i] = angle;
            currentAngles[i] = Mathf.Lerp(currentAngles[i], targetAngles[i], smoothingFactor);
            
            // Apply to ArticulationBody
            if (mapping.articulationBody.jointType == ArticulationJointType.RevoluteJoint)
            {
                var drive = mapping.articulationBody.xDrive;
                drive.target = currentAngles[i];
                mapping.articulationBody.xDrive = drive;
            }
        }
    }
    
    float GetAngleFromRotation(Quaternion rotation, int axisIndex)
    {
        Vector3 euler = rotation.eulerAngles;
        
        // Convert from Unity's euler angles to joint angles
        float angle = 0f;
        switch (axisIndex)
        {
            case 0: // X axis
                angle = NormalizeAngle(euler.x);
                break;
            case 1: // Y axis
                angle = NormalizeAngle(euler.y);
                break;
            case 2: // Z axis
                angle = NormalizeAngle(euler.z);
                break;
        }
        
        return angle;
    }
    
    float NormalizeAngle(float angle)
    {
        // Normalize angle to -180 to 180 range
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
    
    void OnDrawGizmosSelected()
    {
        if (!isInitialized) return;
        
        // Draw joint angles
        for (int i = 0; i < jointMappings.Count; i++)
        {
            var mapping = jointMappings[i];
            if (mapping.ikTransform != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(mapping.ikTransform.position, 0.03f);
                
                // Draw axis
                Vector3 axis = Vector3.up;
                switch (mapping.axisIndex)
                {
                    case 0: axis = mapping.ikTransform.right; break;
                    case 1: axis = mapping.ikTransform.up; break;
                    case 2: axis = mapping.ikTransform.forward; break;
                }
                
                Gizmos.color = Color.blue;
                Gizmos.DrawRay(mapping.ikTransform.position, axis * 0.2f);
            }
        }
    }
}