using UnityEngine;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;

/// <summary>
/// Initializes and manages the Hybrid IK system for RB10 robot
/// Replicates Motion_Tracking project's CCD_PLUS_FABRIK implementation
/// </summary>
public class HybridIKInitializer : MonoBehaviour
{
    [Header("IK Configuration")]
    [Tooltip("IK Mode: 0=FABRIK, 1=CCD, 2=CCD_PLUS_FABRIK")]
    public int ikMode = 2; // CCD_PLUS_FABRIK
    
    [Header("IK Parameters")]
    public int numIterations = 10;
    public float jointLimitStrength = 0.8f;
    public bool enableJointLimits = true;
    public bool useStrictLimits = true;
    public bool enableStretch = true;
    
    [Header("References")]
    public Transform rootNode;
    public Transform endNode;
    public Transform targetTransform;
    
    private Component hybridIK;
    private bool isInitialized = false;
    
    void Awake()
    {
        // Get HybridIK component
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
            Debug.LogError("[HybridIKInitializer] _HybridIK component not found!");
            enabled = false;
            return;
        }
        
        // Auto-find references if not assigned
        if (rootNode == null)
        {
            rootNode = transform.Find("link0");
            if (rootNode == null)
            {
                Debug.LogError("[HybridIKInitializer] Could not find link0!");
            }
        }
        
        if (endNode == null)
        {
            Transform link6 = FindDeepChild(transform, "link6");
            if (link6 != null)
            {
                endNode = link6.Find("tcp");
                if (endNode == null)
                    endNode = link6.Find("tool0");
            }
            
            if (endNode == null)
            {
                Debug.LogError("[HybridIKInitializer] Could not find TCP!");
            }
        }
        
        if (targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("IKTarget");
            if (targetObj != null)
            {
                targetTransform = targetObj.transform;
            }
            else
            {
                Debug.LogWarning("[HybridIKInitializer] IKTarget not found, creating one...");
                targetObj = new GameObject("IKTarget");
                targetObj.transform.position = endNode ? endNode.position : transform.position + Vector3.forward;
                targetTransform = targetObj.transform;
                
                // Add visual
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.SetParent(targetObj.transform);
                sphere.transform.localPosition = Vector3.zero;
                sphere.transform.localScale = Vector3.one * 0.1f;
                sphere.GetComponent<Renderer>().material.color = Color.yellow;
                Destroy(sphere.GetComponent<Collider>());
            }
        }
    }
    
    void Start()
    {
        StartCoroutine(InitializeIK());
    }
    
    IEnumerator InitializeIK()
    {
        // Wait for everything to be ready
        yield return new WaitForFixedUpdate();
        
        Debug.Log("[HybridIKInitializer] Starting IK initialization...");
        
        // Configure HybridIK using reflection
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "mode", ikMode);
        SetField(ikType, hybridIK, "numIterations", numIterations);
        SetField(ikType, hybridIK, "jointLimitStrength", jointLimitStrength);
        SetField(ikType, hybridIK, "enableJointLimits", enableJointLimits);
        SetField(ikType, hybridIK, "useStrictLimits", useStrictLimits);
        SetField(ikType, hybridIK, "enableStretch", enableStretch);
        SetField(ikType, hybridIK, "enableKeyframeConstraints", false);
        
        // Initialize the IK chain
        var resetMethod = ikType.GetMethod("ResetAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (resetMethod != null)
            resetMethod.Invoke(hybridIK, null);
        
        // Process the chain to build nodes
        ProcessIKChain();
        
        // Wait a frame for processing
        yield return null;
        
        // Verify initialization
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                Debug.Log($"[HybridIKInitializer] ✅ IK initialized with {nodes.Count} nodes");
                isInitialized = true;
            }
            else
            {
                Debug.LogError("[HybridIKInitializer] ❌ Failed to initialize IK nodes!");
            }
        }
        else
        {
            Debug.LogError("[HybridIKInitializer] ❌ Failed to initialize IK nodes!");
        }
        
        // Position target at end effector initially
        if (targetTransform != null && endNode != null)
        {
            targetTransform.position = endNode.position;
            targetTransform.rotation = endNode.rotation;
            Debug.Log($"[HybridIKInitializer] Target positioned at: {endNode.position}");
        }
    }
    
    void ProcessIKChain()
    {
        // Build the IK chain from root to end
        if (rootNode == null || endNode == null)
        {
            Debug.LogError("[HybridIKInitializer] Cannot process chain - missing nodes!");
            return;
        }
        
        // Clear existing nodes using reflection
        System.Type ikType = hybridIK.GetType();
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            // Create new list using reflection
            var listType = typeof(List<>).MakeGenericType(System.Type.GetType("_HybridIKJoint"));
            var newList = System.Activator.CreateInstance(listType);
            nodesField.SetValue(hybridIK, newList);
        }
        
        // Build chain from end to root
        List<Transform> chain = new List<Transform>();
        Transform current = endNode;
        
        while (current != null && current != rootNode.parent)
        {
            chain.Add(current);
            if (current == rootNode)
                break;
            current = current.parent;
        }
        
        // Reverse to get root->end order
        chain.Reverse();
        
        Debug.Log($"[HybridIKInitializer] Building IK chain with {chain.Count} transforms");
        
        // Create IK joints using reflection
        var jointType = System.Type.GetType("_HybridIKJoint");
        if (jointType != null && nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null)
            {
                object previousJoint = null;
                for (int i = chain.Count - 1; i >= 0; i--)
                {
                    var joint = System.Activator.CreateInstance(jointType, new object[] { chain[i], previousJoint, 0.1f });
                    nodes.Insert(0, joint);
                    previousJoint = joint;
                }
                Debug.Log($"[HybridIKInitializer] Created {nodes.Count} IK joints");
            }
        }
    }
    
    void Update()
    {
        if (!isInitialized || hybridIK == null) return;
        
        // Update target position
        if (targetTransform != null)
        {
            System.Type ikType = hybridIK.GetType();
            SetField(ikType, hybridIK, "targetTransform", targetTransform);
        }
    }
    
    void LateUpdate()
    {
        if (!isInitialized || hybridIK == null) return;
        
        // The HybridIK component should handle the solving automatically
        // We just need to ensure the target is set
        if (targetTransform != null && endNode != null)
        {
            float distance = Vector3.Distance(endNode.position, targetTransform.position);
            if (distance > 0.001f)
            {
                // IK should be solving automatically
            }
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
        if (!isInitialized) return;
        
        // Draw IK chain
        if (hybridIK != null)
        {
            System.Type ikType = hybridIK.GetType();
            var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (nodesField != null)
            {
                var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
                if (nodes != null && nodes.Count > 0)
                {
                    Gizmos.color = Color.cyan;
                    // Draw connections between nodes
                    for (int i = 0; i < nodes.Count - 1; i++)
                    {
                        // Use reflection to get jointTransform from each node
                        var node1 = nodes[i];
                        var node2 = nodes[i + 1];
                        if (node1 != null && node2 != null)
                        {
                            var jointTransformField = node1.GetType().GetField("jointTransform", BindingFlags.Public | BindingFlags.Instance);
                            if (jointTransformField != null)
                            {
                                var transform1 = jointTransformField.GetValue(node1) as Transform;
                                var transform2 = jointTransformField.GetValue(node2) as Transform;
                                if (transform1 != null && transform2 != null)
                                {
                                    Gizmos.DrawLine(transform1.position, transform2.position);
                                    Gizmos.DrawWireSphere(transform1.position, 0.02f);
                                }
                            }
                        }
                    }
                }
            }
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
        }
        
        // Draw end effector
        if (endNode != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(endNode.position, 0.03f);
            
            if (targetTransform != null)
            {
                Gizmos.color = new Color(1, 0, 0, 0.5f);
                Gizmos.DrawLine(endNode.position, targetTransform.position);
            }
        }
    }
}