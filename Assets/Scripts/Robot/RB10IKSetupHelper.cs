using UnityEngine;
using System.Reflection;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Helper script to setup RB10 robot with Hybrid IK
/// Run this in the Unity Editor to automatically configure the robot
/// </summary>
public class RB10IKSetupHelper : MonoBehaviour
{
    [Header("Auto Setup")]
    public bool autoSetupOnStart = true;
    public bool createTargetIfMissing = true;
    
    [Header("References (Auto-populated)")]
    public GameObject robotRoot;
    public Transform targetTransform;
    
    void Start()
    {
        if (autoSetupOnStart)
        {
            SetupRobotIK();
        }
    }
    
    [ContextMenu("Setup Robot IK")]
    public void SetupRobotIK()
    {
        Debug.Log("[RB10IKSetupHelper] Starting robot IK setup...");
        
        // Find robot root
        if (robotRoot == null)
        {
            // Try different possible names
            string[] possibleNames = { "rb10_1300e", "RB10", "Robot", "rb10" };
            foreach (string name in possibleNames)
            {
                robotRoot = GameObject.Find(name);
                if (robotRoot != null)
                {
                    Debug.Log($"[RB10IKSetupHelper] Found robot root: {name}");
                    break;
                }
            }
            
            // If still not found, try to find by component
            if (robotRoot == null)
            {
                // Try to find by any robot-related component (Unity 2023 이상에서 권장되는 새로운 API 사용)
                Component[] allComponents = FindObjectsByType<Component>(FindObjectsSortMode.None);
                foreach (var comp in allComponents)
                {
                    if (comp != null && comp.GetType().Name.Contains("UrdfRobot"))
                    {
                        robotRoot = comp.gameObject;
                        Debug.Log($"[RB10IKSetupHelper] Found robot by UrdfRobot component: {robotRoot.name}");
                        break;
                    }
                }
            }
        }
        
        if (robotRoot == null)
        {
            Debug.LogError("[RB10IKSetupHelper] Could not find robot root! Please assign manually.");
            return;
        }
        
        // Find or create target transform
        if (targetTransform == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj == null && createTargetIfMissing)
            {
                targetObj = new GameObject("TargetTransform");
                
                // Add visual representation
                var targetVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                targetVisual.transform.SetParent(targetObj.transform);
                targetVisual.transform.localScale = Vector3.one * 0.05f;
                targetVisual.GetComponent<Renderer>().material.color = Color.yellow;
                
                // Remove collider
                Destroy(targetVisual.GetComponent<Collider>());
                
                Debug.Log("[RB10IKSetupHelper] Created TargetTransform with visual");
            }
            
            if (targetObj != null)
            {
                targetTransform = targetObj.transform;
            }
        }
        
        // Find Hybrid IK component
        Component hybridIK = null;
        Component[] components = robotRoot.GetComponents<Component>();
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
            Debug.LogError("[RB10IKSetupHelper] HybridIK component not found on robot! Please add HybridIK_Ex component manually.");
            return;
        }
        
        // Add RB10HybridIKController if missing
        RB10HybridIKController ikController = robotRoot.GetComponent<RB10HybridIKController>();
        if (ikController == null)
        {
            ikController = robotRoot.AddComponent<RB10HybridIKController>();
            Debug.Log("[RB10IKSetupHelper] Added RB10HybridIKController");
        }
        
        // Configure the controller
        ConfigureIKController(ikController, hybridIK);
        
        // Position target at TCP initially
        PositionTargetAtTCP();
        
        Debug.Log("[RB10IKSetupHelper] Robot IK setup complete!");
    }
    
    void ConfigureIKController(RB10HybridIKController controller, Component hybridIK)
    {
        if (controller == null || robotRoot == null) return;
        
        // Set robot root
        controller.robotRoot = robotRoot;
        controller.targetTransform = targetTransform;
        
        // Find and set root node (link0 or base_link)
        Transform rootNode = robotRoot.transform.Find("link0");
        if (rootNode == null)
        {
            rootNode = robotRoot.transform.Find("base_link");
        }
        controller.ikRootNode = rootNode;
        
        // Find and set end node (TCP)
        Transform endNode = FindTCP();
        controller.ikEndNode = endNode;
        
        // Configure HybridIK component using reflection
        System.Type ikType = hybridIK.GetType();
        SetField(ikType, hybridIK, "rootNode", rootNode);
        SetField(ikType, hybridIK, "endNode", endNode);
        SetField(ikType, hybridIK, "targetTransform", targetTransform);
        SetField(ikType, hybridIK, "numIterations", 10);
        SetField(ikType, hybridIK, "jointLimitStrength", 0.8f);
        SetField(ikType, hybridIK, "mode", 2); // 2 = Hybrid mode
        
        Debug.Log($"[RB10IKSetupHelper] Configured IK - Root: {rootNode?.name}, End: {endNode?.name}");
    }
    
    Transform FindTCP()
    {
        if (robotRoot == null) return null;
        
        // Try to find TCP in the hierarchy
        Transform tcp = FindDeepChild(robotRoot.transform, "tcp");
        if (tcp != null) return tcp;
        
        tcp = FindDeepChild(robotRoot.transform, "tool0");
        if (tcp != null) return tcp;
        
        tcp = FindDeepChild(robotRoot.transform, "TCP");
        if (tcp != null) return tcp;
        
        // If no TCP found, use link6 as fallback
        Transform link6 = FindDeepChild(robotRoot.transform, "link6");
        if (link6 != null)
        {
            // Create TCP as child of link6
            GameObject tcpObj = new GameObject("tcp");
            tcpObj.transform.SetParent(link6);
            tcpObj.transform.localPosition = new Vector3(0, 0, 0.1f); // Offset forward
            tcpObj.transform.localRotation = Quaternion.identity;
            
            Debug.Log("[RB10IKSetupHelper] Created TCP as child of link6");
            return tcpObj.transform;
        }
        
        return null;
    }
    
    void PositionTargetAtTCP()
    {
        if (targetTransform == null) return;
        
        Transform tcp = FindTCP();
        if (tcp != null)
        {
            targetTransform.position = tcp.position;
            targetTransform.rotation = tcp.rotation;
            Debug.Log($"[RB10IKSetupHelper] Positioned target at TCP: {tcp.position}");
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
            if (child.name.ToLower() == name.ToLower())
                return child;
            
            Transform result = FindDeepChild(child, name);
            if (result != null)
                return result;
        }
        return null;
    }
    
#if UNITY_EDITOR
    [CustomEditor(typeof(RB10IKSetupHelper))]
    public class RB10IKSetupHelperEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            
            RB10IKSetupHelper helper = (RB10IKSetupHelper)target;
            
            EditorGUILayout.Space();
            
            if (GUILayout.Button("Setup Robot IK", GUILayout.Height(30)))
            {
                helper.SetupRobotIK();
            }
            
            if (GUILayout.Button("Position Target at TCP"))
            {
                helper.PositionTargetAtTCP();
            }
            
            if (GUILayout.Button("Find Robot Components"))
            {
                helper.robotRoot = GameObject.Find("rb10_1300e");
                if (helper.robotRoot == null)
                    helper.robotRoot = GameObject.Find("RB10");
                
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                    helper.targetTransform = targetObj.transform;
                
                EditorUtility.SetDirty(helper);
            }
        }
    }
#endif
}
// Force recompile 2
