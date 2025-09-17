using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;

public class RobotIKController : MonoBehaviour
{
    [Header("Robot Joint Configuration")]
    public Transform robotBase;
    public Transform link0;
    public Transform link1;
    public Transform link2;
    public Transform link3;
    public Transform link4;
    public Transform link5;
    public Transform link6;
    public Transform endEffector; // tcp
    
    [Header("IK Target")]
    public Transform targetTransform;
    
    [Header("IK Settings")]
    [Range(0.001f, 0.1f)]
    public float positionTolerance = 0.01f;
    [Range(0.1f, 5f)]
    public float rotationTolerance = 1f;
    [Range(5, 50)]
    public int maxIterations = 20;
    [Range(0f, 1f)]
    public float jointLimitStrength = 0.8f;
    [Range(0.1f, 10f)]
    public float smoothingSpeed = 5f;
    
    [Header("Debug")]
    public bool showDebugLines = true;
    public Color chainColor = Color.green;
    public Color targetLineColor = Color.red;
    
    private Component hybridIK;
    private List<Transform> jointChain;
    private bool isInitialized = false;
    
    void Start()
    {
        InitializeRobotChain();
        SetupHybridIK();
        AlignTargetWithEndEffector();
    }
    
    void InitializeRobotChain()
    {
        // Build the joint chain from base to end effector
        jointChain = new List<Transform>();
        
        // Find robot components automatically if not assigned
        if (robotBase == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null) robotBase = robot.transform;
        }
        
        if (robotBase != null)
        {
            // Find links in the robot hierarchy
            link0 = robotBase.Find("link0") ?? robotBase.Find("base_link");
            if (link0 != null) link1 = link0.Find("link1");
            if (link1 != null) link2 = link1.Find("link2");
            if (link2 != null) link3 = link2.Find("link3");
            if (link3 != null) link4 = link3.Find("link4");
            if (link4 != null) link5 = link4.Find("link5");
            if (link5 != null) link6 = link5.Find("link6");
            if (link6 != null) endEffector = link6.Find("tcp");
        }
        
        // Build the chain
        if (link0 != null) jointChain.Add(link0);
        if (link1 != null) jointChain.Add(link1);
        if (link2 != null) jointChain.Add(link2);
        if (link3 != null) jointChain.Add(link3);
        if (link4 != null) jointChain.Add(link4);
        if (link5 != null) jointChain.Add(link5);
        if (link6 != null) jointChain.Add(link6);
        
        Debug.Log($"Robot chain initialized with {jointChain.Count} joints");
    }
    
    void SetupHybridIK()
    {
        if (robotBase == null || endEffector == null)
        {
            Debug.LogError("Robot base or end effector not found!");
            return;
        }
        
        // Find or add the HybridIK component
        Component[] components = robotBase.GetComponents<Component>();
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
            // Try to add the component dynamically
            System.Type ikType = FindTypeByName("_HybridIK");
            if (ikType != null)
            {
                hybridIK = robotBase.gameObject.AddComponent(ikType);
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogWarning("Could not find or add _HybridIK component!");
            return;
        }
        
        // Configure HybridIK using reflection
        ConfigureHybridIK();
        
        isInitialized = true;
        Debug.Log("HybridIK setup completed");
    }
    
    void ConfigureHybridIK()
    {
        if (hybridIK == null) return;
        
        var ikType = hybridIK.GetType();
        
        // Enable the component
        if (hybridIK is Behaviour)
        {
            ((Behaviour)hybridIK).enabled = true;
        }
        
        // Set root and end nodes
        SetFieldValue(ikType, hybridIK, "rootNode", link0);
        SetFieldValue(ikType, hybridIK, "endNode", endEffector);
        
        // Set target
        if (targetTransform == null)
        {
            targetTransform = GameObject.Find("TargetTransform")?.transform;
        }
        SetFieldValue(ikType, hybridIK, "targetTransform", targetTransform);
        
        // Configure IK settings
        SetFieldValue(ikType, hybridIK, "ikActive", true);
        SetFieldValue(ikType, hybridIK, "positionTolerance", positionTolerance);
        SetFieldValue(ikType, hybridIK, "rotationTolerance", rotationTolerance);
        SetFieldValue(ikType, hybridIK, "numIterations", maxIterations);
        SetFieldValue(ikType, hybridIK, "maxIterations", maxIterations);
        SetFieldValue(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        
        // Set mode to FABRIK for smooth 6-axis movement
        SetFieldValue(ikType, hybridIK, "mode", 0); // 0 = FABRIK mode
        
        // Initialize the chain
        InvokeMethod(ikType, hybridIK, "ResetAll");
        InvokeMethod(ikType, hybridIK, "ProcessChain");
    }
    
    void AlignTargetWithEndEffector()
    {
        if (targetTransform != null && endEffector != null)
        {
            targetTransform.position = endEffector.position;
            targetTransform.rotation = endEffector.rotation;
            
            // Update IKTargetController initial position if it exists
            var targetController = targetTransform.GetComponent<IKTargetController>();
            if (targetController != null)
            {
                // Set movement limits around the robot workspace
                targetController.minPosition = new Vector3(-0.8f, 0.2f, -0.8f);
                targetController.maxPosition = new Vector3(0.8f, 2.5f, 0.8f);
                targetController.moveSpeed = 1.5f;
                targetController.rotationSpeed = 30f;
            }
            
            Debug.Log($"Target aligned with end effector at {endEffector.position}");
        }
    }
    
    void Update()
    {
        if (!isInitialized || hybridIK == null) return;
        
        // Update IK settings in real-time
        if (Application.isPlaying)
        {
            var ikType = hybridIK.GetType();
            SetFieldValue(ikType, hybridIK, "positionTolerance", positionTolerance);
            SetFieldValue(ikType, hybridIK, "rotationTolerance", rotationTolerance);
            SetFieldValue(ikType, hybridIK, "numIterations", maxIterations);
            SetFieldValue(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        }
    }
    
    void LateUpdate()
    {
        // Smooth the IK movement
        if (isInitialized && hybridIK != null && targetTransform != null)
        {
            // The HybridIK component will handle the actual IK solving
            // We can add smoothing or additional constraints here if needed
        }
    }
    
    void OnDrawGizmos()
    {
        if (!showDebugLines) return;
        
        // Draw the kinematic chain
        if (jointChain != null && jointChain.Count > 1)
        {
            Gizmos.color = chainColor;
            for (int i = 0; i < jointChain.Count - 1; i++)
            {
                if (jointChain[i] != null && jointChain[i + 1] != null)
                {
                    Gizmos.DrawLine(jointChain[i].position, jointChain[i + 1].position);
                    Gizmos.DrawWireSphere(jointChain[i].position, 0.02f);
                }
            }
            
            // Draw end effector
            if (endEffector != null)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(endEffector.position, 0.03f);
            }
        }
        
        // Draw line to target
        if (endEffector != null && targetTransform != null)
        {
            Gizmos.color = targetLineColor;
            Gizmos.DrawLine(endEffector.position, targetTransform.position);
            
            // Draw target
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.04f);
        }
    }
    
    // Helper methods
    System.Type FindTypeByName(string typeName)
    {
        foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType(typeName);
            if (type != null) return type;
        }
        return null;
    }
    
    void SetFieldValue(System.Type type, object obj, string fieldName, object value)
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
    
    void InvokeMethod(System.Type type, object obj, string methodName)
    {
        var method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (method != null)
        {
            method.Invoke(obj, null);
        }
    }
    
    public void ResetToHome()
    {
        if (hybridIK != null)
        {
            InvokeMethod(hybridIK.GetType(), hybridIK, "ResetToZeroPose");
        }
        
        if (targetTransform != null && endEffector != null)
        {
            AlignTargetWithEndEffector();
        }
    }
}