using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;

public class SimpleIKConfigurator : MonoBehaviour
{
    void Start()
    {
        ConfigureHybridIK();
    }
    
    void ConfigureHybridIK()
    {
        // Find the HybridIK component
        Component hybridIK = null;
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
            Debug.LogError("HybridIK component not found on " + gameObject.name);
            return;
        }
        
        // Find root node (link0)
        Transform rootNode = transform.Find("link0");
        if (rootNode == null) rootNode = transform.Find("base_link");
        
        // Find end node (tcp) by navigating through the chain
        Transform endNode = null;
        Transform link6 = transform.Find("link0/link1/link2/link3/link4/link5/link6");
        if (link6 != null)
        {
            endNode = link6.Find("tcp");
        }
        
        // Find target
        GameObject targetObj = GameObject.Find("TargetTransform");
        Transform targetTransform = targetObj != null ? targetObj.transform : null;
        
        if (rootNode == null || endNode == null)
        {
            Debug.LogError($"Cannot setup HybridIK - missing nodes. Root: {rootNode}, End: {endNode}");
            return;
        }
        
        // Configure using reflection
        System.Type ikType = hybridIK.GetType();
        
        // Set fields
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "numIterations", 20);
        SetField(ikType, hybridIK, "jointLimitStrength", 0.8f);
        SetField(ikType, hybridIK, "mode", 0); // FABRIK
        SetField(ikType, hybridIK, "enableStretch", true);
        SetField(ikType, hybridIK, "ikActive", true);
        SetField(ikType, hybridIK, "nodes", null); // Force reprocess
        
        // Position target at end effector
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
        }
        
        // Call initialization methods
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
        }
        
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
        }
        
        // Enable the component
        if (hybridIK is Behaviour)
        {
            ((Behaviour)hybridIK).enabled = true;
        }
        
        // Check nodes
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"HybridIK configured successfully with {nodes.Count} nodes");
            }
            else
            {
                Debug.LogWarning("HybridIK nodes list is empty after configuration!");
            }
        }
        
        Debug.Log($"HybridIK Setup Complete - Root: {rootNode.name}, End: {endNode.name}, Target: {targetTransform?.name}");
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
}