using UnityEngine;
using System.Reflection;

/// <summary>
/// Simple script to setup and test the Hybrid IK on RB10 robot
/// </summary>
public class SimpleIKSetup : MonoBehaviour
{
    private Component hybridIK;
    private Transform targetTransform;
    private bool isSetup = false;
    
    void Start()
    {
        SetupIK();
    }
    
    void SetupIK()
    {
        // Get HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && (comp.GetType().Name == "HybridIK_Ex" || comp.GetType().Name.Contains("HybridIK")))
            {
                hybridIK = comp;
                break;
            }
        }
        if (hybridIK == null)
        {
            Debug.LogError("No HybridIK component found on " + gameObject.name);
            return;
        }
        
        // Find link0 (root)
        Transform link0 = transform.Find("link0");
        if (link0 == null)
        {
            Debug.LogError("Could not find link0!");
            return;
        }
        
        // Find link6 (near end effector)
        Transform link6 = FindDeepChild(transform, "link6");
        if (link6 == null)
        {
            Debug.LogError("Could not find link6!");
            return;
        }
        
        // Find or create TCP
        Transform tcp = link6.Find("tcp");
        if (tcp == null)
        {
            tcp = link6.Find("tool0");
            if (tcp == null)
            {
                // Create TCP
                GameObject tcpObj = new GameObject("tcp");
                tcpObj.transform.SetParent(link6);
                tcpObj.transform.localPosition = new Vector3(0, 0, 0.1f);
                tcpObj.transform.localRotation = Quaternion.identity;
                tcp = tcpObj.transform;
                Debug.Log("Created TCP at link6");
            }
        }
        
        // Find or create target
        GameObject targetObj = GameObject.Find("TargetTransform");
        if (targetObj == null)
        {
            targetObj = new GameObject("TargetTransform");
            targetObj.transform.position = tcp.position;
            
            // Add visual
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(targetObj.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * 0.05f;
            sphere.GetComponent<Renderer>().material.color = Color.yellow;
            Destroy(sphere.GetComponent<Collider>());
            
            Debug.Log("Created TargetTransform");
        }
        targetTransform = targetObj.transform;
        
        // Make sure target is active
        targetObj.SetActive(true);
        
        // Configure HybridIK using reflection
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "rootNode", link0);
        SetField(ikType, hybridIK, "endNode", tcp);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
        SetField(ikType, hybridIK, "numIterations", 10);
        SetField(ikType, hybridIK, "jointLimitStrength", 0.8f);
        SetField(ikType, hybridIK, "mode", 2); // 2 = Hybrid mode
        SetField(ikType, hybridIK, "enableJointLimits", true);
        SetField(ikType, hybridIK, "useStrictLimits", true);
        
        // Clear nodes to force reinitialization
        SetField(ikType, hybridIK, "nodes", null);
        
        // Initialize IK chain
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
            resetMethod.Invoke(hybridIK, null);
        
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
            processMethod.Invoke(hybridIK, null);
        
        isSetup = true;
        Debug.Log("IK Setup complete! Root: " + link0.name + ", End: " + tcp.name);
        
        // Log node count using reflection
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null)
            {
                Debug.Log("IK chain has " + nodes.Count + " nodes");
            }
        }
    }
    
    void Update()
    {
        if (!isSetup || hybridIK == null || targetTransform == null) return;
        
        // Update target position using reflection
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "targetPosition", targetTransform.position);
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
        if (!isSetup) return;
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
        }
        
        // Draw end effector
        if (hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            var endNodeField = ikType.GetField("endNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (endNodeField != null)
            {
                Transform endNode = endNodeField.GetValue(hybridIK) as Transform;
                if (endNode != null)
                {
                    Gizmos.color = Color.blue;
                    Gizmos.DrawWireSphere(endNode.position, 0.04f);
            
                    // Draw line to target
                    if (targetTransform != null)
                    {
                        Gizmos.color = Color.red;
                        Gizmos.DrawLine(endNode.position, targetTransform.position);
                    }
                }
            }
        }
    }
}
// Force Unity recompile
