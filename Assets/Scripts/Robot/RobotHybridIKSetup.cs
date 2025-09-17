using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;

public class RobotHybridIKSetup : MonoBehaviour
{
    [Header("IK Chain Configuration")]
    public Transform rootNode; // link0
    public Transform endNode;  // tcp
    public Transform targetTransform; // TargetTransform
    
    [Header("IK Settings")]
    [Range(1, 50)]
    public int numIterations = 20;
    [Range(0f, 1f)]
    public float jointLimitStrength = 0.8f;
    public bool ikActive = true;
    
    [Header("Debug")]
    public bool showDebugInfo = true;
    
    private Component hybridIK;
    private bool isInitialized = false;
    
    void Awake()
    {
        // Get the HybridIK component by name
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
            Debug.LogError("HybridIK component not found!");
            return;
        }
        
        // Auto-find components if not set
        if (rootNode == null)
        {
            rootNode = transform.Find("link0");
            if (rootNode == null) rootNode = transform.Find("base_link");
        }
        
        if (endNode == null)
        {
            // Navigate through the chain to find tcp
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
        
        // Configure HybridIK
        SetupHybridIK();
    }
    
    void SetupHybridIK()
    {
        if (hybridIK == null || rootNode == null || endNode == null)
        {
            Debug.LogError($"Cannot setup HybridIK - missing components. Root: {rootNode}, End: {endNode}, IK: {hybridIK}");
            return;
        }
        
        // Use reflection to set the fields
        System.Type ikType = hybridIK.GetType();
        
        // Set root and end nodes
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        
        // Set target
        if (targetTransform != null)
        {
            SetField(ikType, hybridIK, "targetTransform", targetTransform);
            
            // Position target at end effector initially
            targetTransform.position = endNode.position;
        }
        
        // Configure IK parameters
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "mode", 0); // 0 = FABRIK mode
        SetField(ikType, hybridIK, "enableStretch", true);
        SetField(ikType, hybridIK, "ikActive", ikActive);
        
        // Important: Set the nodeList to null to force reprocessing
        SetField(ikType, hybridIK, "nodes", null);
        
        if (showDebugInfo)
        {
            Debug.Log($"HybridIK Setup - Root: {rootNode.name}, End: {endNode.name}, Target: {targetTransform?.name}");
        }
    }
    
    void Start()
    {
        if (hybridIK == null) return;
        
        // Call ProcessChain to initialize the IK chain
        System.Type ikType = hybridIK.GetType();
        
        // First call ResetAll if it exists
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
            if (showDebugInfo) Debug.Log("Called ResetAll on HybridIK");
        }
        
        // Then call ProcessChain
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
            if (showDebugInfo) Debug.Log("Called ProcessChain on HybridIK");
        }
        
        // Check if nodes were created
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"HybridIK initialized with {nodes.Count} nodes in the chain");
                isInitialized = true;
            }
            else
            {
                Debug.LogWarning("HybridIK nodes list is empty after ProcessChain!");
            }
        }
        
        // Enable the HybridIK component
        if (hybridIK is Behaviour)
        {
            ((Behaviour)hybridIK).enabled = true;
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || hybridIK == null || !ikActive) return;
        
        // Ensure target is set
        if (targetTransform != null)
        {
            System.Type ikType = hybridIK.GetType();
            SetField(ikType, hybridIK, "targetTransform", targetTransform);
            SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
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
    
    void OnDrawGizmos()
    {
        if (!showDebugInfo) return;
        
        // Draw root node
        if (rootNode != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(rootNode.position, 0.05f);
        }
        
        // Draw end node
        if (endNode != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(endNode.position, 0.05f);
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.06f);
            
            // Draw line from end to target
            if (endNode != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(endNode.position, targetTransform.position);
            }
        }
    }
    
    public void ResetToInitialPose()
    {
        if (hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            var resetMethod = ikType.GetMethod("ResetToZeroPose", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (resetMethod != null)
            {
                resetMethod.Invoke(hybridIK, null);
            }
        }
        
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
        }
    }
}