using UnityEngine;
using System.Reflection;
using System.Collections;

/// <summary>
/// Automatically sets up IK references on Start
/// </summary>
public class AutoIKSetup : MonoBehaviour
{
    void Start()
    {
        StartCoroutine(SetupIK());
    }
    
    IEnumerator SetupIK()
    {
        // Wait one frame for everything to initialize
        yield return null;
        
        Debug.Log("[AutoIKSetup] Starting automatic IK setup...");
        
        // Find HybridIK component
        Component hybridIK = null;
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && (comp.GetType().Name == "HybridIK_Ex" || comp.GetType().Name.Contains("HybridIK")))
            {
                hybridIK = comp;
                Debug.Log($"[AutoIKSetup] Found HybridIK component: {comp.GetType().Name}");
                break;
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogError("[AutoIKSetup] No HybridIK component found!");
            yield break;
        }
        
        // Find link0 (root)
        Transform link0 = transform.Find("link0");
        if (link0 == null)
        {
            Debug.LogError("[AutoIKSetup] Could not find link0!");
            yield break;
        }
        
        // Find TCP (end effector)
        Transform tcp = null;
        Transform link6 = FindDeepChild(transform, "link6");
        if (link6 != null)
        {
            tcp = link6.Find("tcp");
            if (tcp == null)
                tcp = link6.Find("tool0");
        }
        
        if (tcp == null)
        {
            Debug.LogError("[AutoIKSetup] Could not find TCP!");
            yield break;
        }
        
        // Find TargetTransform
        GameObject targetObj = GameObject.Find("TargetTransform");
        if (targetObj == null)
        {
            Debug.LogError("[AutoIKSetup] Could not find TargetTransform!");
            yield break;
        }
        
        // Set up HybridIK using reflection
        System.Type ikType = hybridIK.GetType();
        
        // Set rootNode
        SetField(ikType, hybridIK, "rootNode", link0);
        Debug.Log($"[AutoIKSetup] Set rootNode to: {link0.name}");
        
        // Set endNode
        SetField(ikType, hybridIK, "endNode", tcp);
        Debug.Log($"[AutoIKSetup] Set endNode to: {tcp.name}");
        
        // Set targetTransform
        SetField(ikType, hybridIK, "targetTransform", targetObj.transform);
        Debug.Log($"[AutoIKSetup] Set targetTransform to: {targetObj.name}");
        
        // Set mode to CCD_PLUS_FABRIK (2)
        SetField(ikType, hybridIK, "mode", 2);
        Debug.Log("[AutoIKSetup] Set mode to: CCD_PLUS_FABRIK (2)");
        
        // Set other parameters
        SetField(ikType, hybridIK, "numIterations", 10);
        SetField(ikType, hybridIK, "jointLimitStrength", 0.8f);
        SetField(ikType, hybridIK, "useStrictLimits", true);
        SetField(ikType, hybridIK, "enableKeyframeConstraints", false);
        
        // Initialize IK
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
        {
            resetMethod.Invoke(hybridIK, null);
            Debug.Log("[AutoIKSetup] Called ResetAll()");
        }
        
        var processMethod = ikType.GetMethod("ProcessChain", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (processMethod != null)
        {
            processMethod.Invoke(hybridIK, null);
            Debug.Log("[AutoIKSetup] Called ProcessChain()");
        }
        
        // Check if nodes are created
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"[AutoIKSetup] ✅ IK setup complete! Chain has {nodes.Count} nodes");
            }
            else
            {
                Debug.LogWarning("[AutoIKSetup] ⚠️ Nodes list is empty or null!");
            }
        }
        
        // Position target at TCP initially
        targetObj.transform.position = tcp.position;
        targetObj.transform.rotation = tcp.rotation;
        Debug.Log($"[AutoIKSetup] Positioned target at TCP: {tcp.position}");
        
        Debug.Log("[AutoIKSetup] 🎯 Automatic IK setup completed!");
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
}