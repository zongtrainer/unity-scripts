using UnityEngine;
using System.Collections;
using System.Reflection;

/// <summary>
/// Proper IK Setup matching Motion_Tracking project
/// </summary>
public class ProperIKSetup : MonoBehaviour
{
    [Header("IK Configuration - Motion_Tracking Default Values")]
    public int mode = 2; // CCD_PLUS_FABRIK
    public int numIterations = 10;
    public float jointLimitStrength = 0.75f;
    public bool enableJointLimits = true;
    public bool useStrictLimits = false;
    public bool enableStretch = true;
    public bool enableKeyframeConstraints = false;
    
    private Component hybridIK;
    private Transform rootNode;
    private Transform endNode;
    private Transform targetTransform;
    
    void Start()
    {
        StartCoroutine(SetupIK());
    }
    
    IEnumerator SetupIK()
    {
        yield return null;
        
        Debug.Log("[ProperIKSetup] Starting IK setup matching Motion_Tracking project...");
        
        // Find HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name == "_HybridIK")
            {
                hybridIK = comp;
                Debug.Log("[ProperIKSetup] Found _HybridIK component");
                break;
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogError("[ProperIKSetup] _HybridIK component not found!");
            yield break;
        }
        
        // Find root node (link0)
        rootNode = transform.Find("link0");
        if (rootNode == null)
        {
            Debug.LogError("[ProperIKSetup] link0 not found!");
            yield break;
        }
        
        // Find end node (tcp or link6)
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
                // Create TCP as Motion_Tracking does
                GameObject tcpObj = new GameObject("tcp");
                tcpObj.transform.SetParent(link6);
                tcpObj.transform.localPosition = new Vector3(0, 0, 0.1153f); // RB10 TCP offset
                tcpObj.transform.localRotation = Quaternion.identity;
                endNode = tcpObj.transform;
                Debug.Log("[ProperIKSetup] Created TCP at link6");
            }
        }
        
        // Find or create target
        GameObject targetObj = GameObject.Find("IKTarget");
        if (targetObj == null)
        {
            targetObj = new GameObject("IKTarget");
            targetObj.transform.position = endNode ? endNode.position : transform.position + Vector3.forward * 0.5f;
            
            // Add static target component
            targetObj.AddComponent<StaticIKTarget>();
            
            // Add visual
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(targetObj.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * 0.1f;
            
            var renderer = sphere.GetComponent<Renderer>();
            renderer.material.color = Color.yellow;
            
            // Remove collider
            Destroy(sphere.GetComponent<Collider>());
            
            Debug.Log("[ProperIKSetup] Created IKTarget");
        }
        targetTransform = targetObj.transform;
        
        // Configure HybridIK with Motion_Tracking values
        System.Type ikType = hybridIK.GetType();
        
        // Set nodes
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        
        // Set configuration matching Motion_Tracking
        SetField(ikType, hybridIK, "mode", mode);
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "enableJointLimits", enableJointLimits);
        SetField(ikType, hybridIK, "useStrictLimits", useStrictLimits);
        SetField(ikType, hybridIK, "enableStretch", enableStretch);
        SetField(ikType, hybridIK, "enableKeyframeConstraints", enableKeyframeConstraints);
        
        // Initialize IK
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
            Debug.Log("[ProperIKSetup] Called ResetAll()");
        }
        
        // Process chain
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
            Debug.Log("[ProperIKSetup] Called ProcessChain()");
        }
        
        // Check nodes
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"[ProperIKSetup] ✅ IK chain initialized with {nodes.Count} nodes");
                Debug.Log($"[ProperIKSetup] Root: {rootNode.name}, End: {endNode.name}, Target: {targetTransform.name}");
                Debug.Log($"[ProperIKSetup] Mode: {mode} (CCD_PLUS_FABRIK), Iterations: {numIterations}");
            }
            else
            {
                Debug.LogWarning("[ProperIKSetup] ⚠️ Node list is empty!");
            }
        }
        
        Debug.Log("[ProperIKSetup] Setup complete - matching Motion_Tracking configuration");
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
        // Draw IK chain visualization
        if (rootNode != null && endNode != null)
        {
            Gizmos.color = Color.cyan;
            
            // Draw from root to end
            Transform current = endNode;
            while (current != null && current != rootNode.parent)
            {
                if (current.parent != null)
                {
                    Gizmos.DrawLine(current.position, current.parent.position);
                    Gizmos.DrawWireSphere(current.position, 0.02f);
                }
                
                if (current == rootNode)
                    break;
                    
                current = current.parent;
            }
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
            
            // Draw line from end to target
            if (endNode != null)
            {
                Gizmos.color = new Color(1, 0, 0, 0.5f);
                Gizmos.DrawLine(endNode.position, targetTransform.position);
            }
        }
    }
}