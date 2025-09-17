using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

public class HybridIKController : MonoBehaviour
{
    [Header("IK Configuration")]
    public Transform rootNode; // link0
    public Transform endNode;  // tcp
    public Transform targetTransform; // TargetTransform
    
    [Header("IK Settings")]
    [Range(1, 50)]
    public int numIterations = 20;
    [Range(0f, 1f)]
    public float jointLimitStrength = 0.8f;
    [Range(0.001f, 0.1f)]
    public float positionTolerance = 0.01f;
    [Range(0.1f, 5f)]
    public float rotationTolerance = 1f;
    
    [Header("Debug")]
    public bool showDebugInfo = true;
    public bool showIKChain = true;
    public Color chainColor = Color.green;
    
    private Component hybridIK;
    private bool isInitialized = false;
    private List<Transform> jointChain;
    
    void Awake()
    {
        FindAndConfigureComponents();
    }
    
    void FindAndConfigureComponents()
    {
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
            Debug.LogError("_HybridIK component not found on " + gameObject.name);
            return;
        }
        
        // Auto-find nodes if not set
        if (rootNode == null)
        {
            rootNode = transform.Find("link0");
            if (rootNode == null) rootNode = transform.Find("base_link");
        }
        
        if (endNode == null)
        {
            Transform link6 = transform.Find("link0/link1/link2/link3/link4/link5/link6");
            if (link6 != null)
            {
                endNode = link6.Find("tcp");
            }
        }
        
        if (targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null) targetTransform = targetObj.transform;
        }
        
        // Build joint chain for visualization
        jointChain = new List<Transform>();
        if (rootNode != null)
        {
            Transform link0 = rootNode;
            Transform link1 = link0.Find("link1");
            Transform link2 = link1?.Find("link2");
            Transform link3 = link2?.Find("link3");
            Transform link4 = link3?.Find("link4");
            Transform link5 = link4?.Find("link5");
            Transform link6 = link5?.Find("link6");
            
            if (link0 != null) jointChain.Add(link0);
            if (link1 != null) jointChain.Add(link1);
            if (link2 != null) jointChain.Add(link2);
            if (link3 != null) jointChain.Add(link3);
            if (link4 != null) jointChain.Add(link4);
            if (link5 != null) jointChain.Add(link5);
            if (link6 != null) jointChain.Add(link6);
            if (endNode != null) jointChain.Add(endNode);
        }
        
        ConfigureHybridIK();
    }
    
    void ConfigureHybridIK()
    {
        if (hybridIK == null || rootNode == null || endNode == null)
        {
            Debug.LogError($"Cannot configure HybridIK - missing components");
            return;
        }
        
        System.Type ikType = hybridIK.GetType();
        
        // Set essential fields
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "positionTolerance", positionTolerance);
        SetField(ikType, hybridIK, "rotationTolerance", rotationTolerance);
        SetField(ikType, hybridIK, "mode", 0); // FABRIK mode
        SetField(ikType, hybridIK, "enableStretch", true);
        SetField(ikType, hybridIK, "ikActive", true);
        SetField(ikType, hybridIK, "nodes", null); // Force reprocessing
        
        // Position target at end effector initially
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
        }
        
        if (showDebugInfo)
        {
            Debug.Log($"HybridIK Configured - Root: {rootNode.name}, End: {endNode.name}, Target: {targetTransform?.name}");
        }
    }
    
    void Start()
    {
        if (hybridIK == null) return;
        
        System.Type ikType = hybridIK.GetType();
        
        // Initialize the IK chain
        InvokeMethod(ikType, hybridIK, "ResetAll");
        InvokeMethod(ikType, hybridIK, "ProcessChain");
        
        // Enable the component
        if (hybridIK is Behaviour)
        {
            ((Behaviour)hybridIK).enabled = true;
        }
        
        // Verify initialization
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                isInitialized = true;
                Debug.Log($"HybridIK initialized with {nodes.Count} nodes");
            }
            else
            {
                Debug.LogWarning("HybridIK nodes list is empty!");
            }
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || hybridIK == null || targetTransform == null) return;
        
        // Continuously update target position for the IK system
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
        
        // Update IK parameters in real-time
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "positionTolerance", positionTolerance);
        SetField(ikType, hybridIK, "rotationTolerance", rotationTolerance);
    }
    
    void OnDrawGizmos()
    {
        if (!showIKChain || jointChain == null) return;
        
        // Draw the kinematic chain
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
                Gizmos.color = Color.red;
                Gizmos.DrawLine(endNode.position, targetTransform.position);
            }
        }
    }
    
    // Helper methods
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
        
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
        }
    }
}