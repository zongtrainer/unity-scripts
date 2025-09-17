using UnityEngine;
using System.Reflection;

/// <summary>
/// Debug tool to verify IK setup is working
/// </summary>
public class IKDebugger : MonoBehaviour
{
    private Component hybridIK;
    private Transform rootNode;
    private Transform endNode;
    private Transform targetTransform;
    private bool setupComplete = false;
    
    void Start()
    {
        Debug.Log("[IKDebugger] Starting IK verification...");
        
        // Find HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && (comp.GetType().Name == "HybridIK_Ex" || comp.GetType().Name.Contains("HybridIK")))
            {
                hybridIK = comp;
                Debug.Log($"[IKDebugger] Found HybridIK component: {comp.GetType().Name}");
                break;
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogError("[IKDebugger] No HybridIK component found!");
            return;
        }
        
        // Check configuration using reflection
        System.Type ikType = hybridIK.GetType();
        
        // Get rootNode
        var rootField = ikType.GetField("rootNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (rootField != null)
        {
            rootNode = rootField.GetValue(hybridIK) as Transform;
            Debug.Log($"[IKDebugger] Root node: {(rootNode != null ? rootNode.name : "NULL")}");
        }
        
        // Get endNode
        var endField = ikType.GetField("endNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (endField != null)
        {
            endNode = endField.GetValue(hybridIK) as Transform;
            Debug.Log($"[IKDebugger] End node: {(endNode != null ? endNode.name : "NULL")}");
        }
        
        // Get targetTransform
        var targetField = ikType.GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (targetField != null)
        {
            targetTransform = targetField.GetValue(hybridIK) as Transform;
            Debug.Log($"[IKDebugger] Target transform: {(targetTransform != null ? targetTransform.name : "NULL")}");
        }
        
        // Get mode
        var modeField = ikType.GetField("mode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (modeField != null)
        {
            var mode = modeField.GetValue(hybridIK);
            Debug.Log($"[IKDebugger] IK Mode: {mode}");
        }
        
        // Get iterations
        var iterField = ikType.GetField("numIterations", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (iterField != null)
        {
            var iter = iterField.GetValue(hybridIK);
            Debug.Log($"[IKDebugger] Iterations: {iter}");
        }
        
        // Check nodes
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null)
            {
                Debug.Log($"[IKDebugger] IK chain has {nodes.Count} nodes");
            }
            else
            {
                Debug.LogWarning("[IKDebugger] Nodes list is null - IK may not be initialized!");
            }
        }
        
        // Check if initialized
        var initField = ikType.GetField("isInitialized", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (initField != null)
        {
            var isInit = initField.GetValue(hybridIK);
            Debug.Log($"[IKDebugger] Is initialized: {isInit}");
        }
        
        setupComplete = rootNode != null && endNode != null && targetTransform != null;
        
        if (setupComplete)
        {
            Debug.Log("[IKDebugger] ✅ IK setup looks correct!");
        }
        else
        {
            Debug.LogError("[IKDebugger] ❌ IK setup is incomplete!");
        }
    }
    
    void Update()
    {
        if (!setupComplete || hybridIK == null) return;
        
        // Monitor target position
        if (targetTransform != null && endNode != null)
        {
            float distance = Vector3.Distance(endNode.position, targetTransform.position);
            if (distance > 0.01f)
            {
                Debug.Log($"[IKDebugger] Distance to target: {distance:F3}m");
            }
        }
    }
    
    void OnDrawGizmos()
    {
        if (!setupComplete) return;
        
        // Draw debug visualization
        if (rootNode != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(rootNode.position, 0.05f);
        }
        
        if (endNode != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(endNode.position, 0.05f);
        }
        
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.06f);
            
            if (endNode != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(endNode.position, targetTransform.position);
            }
        }
    }
}