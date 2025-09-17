using UnityEngine;
using System.Collections;
using System.Reflection;

/// <summary>
/// RB10 로봇용 Hybrid IK 설정 - Motion_Tracking 프로젝트와 동일
/// 카메라 움직임과 무관하게 작동
/// </summary>
public class HybridIK_RB10_Setup_Fixed : MonoBehaviour
{
    [Header("Auto Setup")]
    public bool autoSetupOnStart = true;
    
    [Header("IK Configuration")]
    private Transform rootNode;
    private Transform endNode;
    private GameObject targetTransform;
    
    private Component hybridIK;
    private bool isInitialized = false;
    
    void Start()
    {
        if (autoSetupOnStart)
        {
            StartCoroutine(SetupRobotIK());
        }
    }
    
    IEnumerator SetupRobotIK()
    {
        yield return null;
        
        Debug.Log("[HybridIK_RB10_Setup] Starting robot IK setup...");
        
        // Find HybridIK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name == "_HybridIK")
            {
                hybridIK = comp;
                Debug.Log("[HybridIK_RB10_Setup] Found _HybridIK component");
                break;
            }
        }
        
        if (hybridIK == null)
        {
            Debug.LogError("[HybridIK_RB10_Setup] No _HybridIK component found!");
            yield break;
        }
        
        // Find root node (link0)
        rootNode = transform.Find("link0");
        if (rootNode == null)
        {
            Debug.LogError("[HybridIK_RB10_Setup] Could not find link0!");
            yield break;
        }
        
        // Find TCP (end effector)
        Transform tcp = FindTCP();
        if (tcp == null)
        {
            Debug.LogError("[HybridIK_RB10_Setup] Could not find TCP!");
            yield break;
        }
        endNode = tcp;
        
        // Find or create TargetTransform (고정 위치)
        targetTransform = GameObject.Find("TargetTransform");
        if (targetTransform == null)
        {
            targetTransform = new GameObject("TargetTransform");
            // 고정된 위치에 타겟 생성
            targetTransform.transform.position = new Vector3(0.3f, 2.0f, 0.3f);
            
            // Visual indicator 추가
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(targetTransform.transform);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one * 0.1f;
            sphere.GetComponent<Renderer>().material.color = Color.yellow;
            Destroy(sphere.GetComponent<Collider>());
            
            Debug.Log("[HybridIK_RB10_Setup] Created TargetTransform");
        }
        
        // Configure HybridIK using reflection (Motion_Tracking 설정값)
        System.Type ikType = hybridIK.GetType();
        
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform.transform);
        SetField(ikType, hybridIK, "mode", 2); // CCD_PLUS_FABRIK
        SetField(ikType, hybridIK, "numIterations", 10);
        SetField(ikType, hybridIK, "jointLimitStrength", 0.8f);
        SetField(ikType, hybridIK, "enableJointLimits", true);
        SetField(ikType, hybridIK, "useStrictLimits", false);
        SetField(ikType, hybridIK, "enableStretch", true);
        SetField(ikType, hybridIK, "enableKeyframeConstraints", false);
        
        // Initialize IK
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
        
        // Verify initialization
        var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
            if (nodes != null && nodes.Count > 0)
            {
                isInitialized = true;
                Debug.Log($"[HybridIK_RB10_Setup] ✅ IK initialized with {nodes.Count} nodes");
                Debug.Log($"[HybridIK_RB10_Setup] Root: {rootNode.name}, End: {endNode.name}");
                Debug.Log("[HybridIK_RB10_Setup] Mode: CCD_PLUS_FABRIK, Iterations: 10");
            }
        }
        
        Debug.Log("[HybridIK_RB10_Setup] Robot IK setup complete!");
    }
    
    Transform FindTCP()
    {
        // Try to find TCP in the hierarchy
        Transform tcp = FindDeepChild(transform, "tcp");
        if (tcp != null) return tcp;
        
        tcp = FindDeepChild(transform, "tool0");
        if (tcp != null) return tcp;
        
        // If no TCP found, create one at link6
        Transform link6 = FindDeepChild(transform, "link6");
        if (link6 != null)
        {
            GameObject tcpObj = new GameObject("tcp");
            tcpObj.transform.SetParent(link6);
            tcpObj.transform.localPosition = new Vector3(0, 0, 0.1153f);
            tcpObj.transform.localRotation = Quaternion.identity;
            
            Debug.Log("[HybridIK_RB10_Setup] Created TCP as child of link6");
            return tcpObj.transform;
        }
        
        return null;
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
            if (child.name.ToLower() == name.ToLower())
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
        if (rootNode != null && endNode != null)
        {
            Gizmos.color = Color.cyan;
            Transform current = endNode;
            while (current != null && current != rootNode.parent)
            {
                if (current.parent != null)
                {
                    Gizmos.DrawLine(current.position, current.parent.position);
                    Gizmos.DrawWireSphere(current.position, 0.02f);
                }
                if (current == rootNode) break;
                current = current.parent;
            }
        }
        
        // Draw target
        if (targetTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.transform.position, 0.05f);
            
            // Draw line from end to target
            if (endNode != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(endNode.position, targetTransform.transform.position);
            }
        }
    }
}