using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System;

/// <summary>
/// Link4 회전 반전을 위한 커스텀 IK 컨트롤러
/// 상속 대신 컴포넌트 방식으로 작동하여 네임스페이스 문제 회피
/// </summary>
public class CustomHybridIK_Link4Inverted : MonoBehaviour
{
    [Header("Link4 Inversion Settings")]
    [Tooltip("Enable link4 rotation inversion")]
    public bool enableLink4Inversion = true;
    
    [Tooltip("Inversion factor for link4 X rotation")]
    [Range(-2f, 2f)]
    public float link4InversionFactorX = -1f;
    
    [Tooltip("Inversion factor for link4 Y rotation")]
    [Range(-2f, 2f)]
    public float link4InversionFactorY = 0f;
    
    [Tooltip("Inversion factor for link4 Z rotation")]
    [Range(-2f, 2f)]
    public float link4InversionFactorZ = 0f;
    
    [Tooltip("Link4 joint name to identify")]
    public string link4JointName = "link4";
    
    [Header("Debug Information")]
    [SerializeField] private bool debugMode = false;
    [SerializeField] private Transform link4Transform;
    [SerializeField] private bool link4Found = false;
    
    // Cache for link4 node
    private object link4Node;  // Will use reflection to access
    private int link4NodeIndex = -1;
    
    // IK Component reference
    private Component ikComponent;
    private Type ikType;
    private FieldInfo nodesField;
    private PropertyInfo nodeListProperty;
    
    void Awake()
    {
        FindIKComponent();
        Debug.Log("[CustomHybridIK_Link4Inverted] Initialized - link4 rotation will be inverted");
    }
    
    void FindIKComponent()
    {
        // Find IK component on this GameObject
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name.Contains("HybridIK"))
            {
                ikComponent = comp;
                ikType = comp.GetType();
                Debug.Log($"[CustomHybridIK_Link4Inverted] Found IK component: {ikType.Name}");
                break;
            }
        }
    }
    
    void Start()
    {
        StartCoroutine(FindLink4Node());
        StartCoroutine(InitializeTarget());
    }
    
    IEnumerator FindLink4Node()
    {
        yield return new WaitForSeconds(0.1f);
        
        // Find link4 in the node list using reflection
        if (ikComponent != null)
        {
            try
            {
                // Try to get nodeList property
                nodeListProperty = ikType.GetProperty("nodeList");
                if (nodeListProperty == null)
                {
                    // Try to get nodes field directly
                    nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                }
                
                object nodesList = null;
                if (nodeListProperty != null)
                {
                    nodesList = nodeListProperty.GetValue(ikComponent);
                }
                else if (nodesField != null)
                {
                    nodesList = nodesField.GetValue(ikComponent);
                }
                
                if (nodesList != null && nodesList is IList)
                {
                    IList nodes = (IList)nodesList;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var node = nodes[i];
                        if (node != null)
                        {
                            // Get jointTransform via reflection
                            var jointTransformField = node.GetType().GetField("jointTransform");
                            if (jointTransformField != null)
                            {
                                Transform joint = jointTransformField.GetValue(node) as Transform;
                                if (joint != null && joint.name.ToLower().Contains(link4JointName.ToLower()))
                                {
                                    link4Node = node;
                                    link4NodeIndex = i;
                                    link4Transform = joint;
                                    link4Found = true;
                                    Debug.Log($"[CustomHybridIK_Link4Inverted] Found link4 at index {i}: {joint.name}");
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CustomHybridIK_Link4Inverted] Error finding link4: {e.Message}");
            }
        }
        
        if (!link4Found)
        {
            Debug.LogWarning("[CustomHybridIK_Link4Inverted] link4 not found in IK chain!");
        }
    }
    
    // Private tracking
    private Transform ikTarget;
    private float lastTargetY;
    private float accumulatedRotation;
    private Vector3 initialLink4Rotation;
    private bool isInitialized = false;
    
    
    
    // Apply rotation inversion after IK calculations
    void LateUpdate()
    {
        if (!isInitialized || !enableLink4Inversion || !link4Found) return;
        if (link4Transform == null || ikTarget == null) return;
        
        // Calculate Y delta
        float currentTargetY = ikTarget.position.y;
        float yDelta = currentTargetY - lastTargetY;
        
        // Apply inversion if there's movement
        if (Mathf.Abs(yDelta) > 0.0001f)
        {
            ApplyTargetBasedInversion(yDelta);
        }
        
        // Update tracking
        lastTargetY = currentTargetY;
    }
    
    void ApplyTargetBasedInversion(float yDelta)
    {
        // Calculate rotation change based on target Y movement
        float rotationChange = yDelta * link4InversionFactorX * 100f;
        rotationChange = Mathf.Clamp(rotationChange, -5f, 5f);
        
        // Update accumulated rotation
        accumulatedRotation += rotationChange;
        accumulatedRotation = Mathf.Clamp(accumulatedRotation, -90f, 90f);
        
        // Apply rotation
        Vector3 currentEuler = link4Transform.localEulerAngles;
        currentEuler.x = initialLink4Rotation.x + accumulatedRotation;
        link4Transform.localRotation = Quaternion.Euler(currentEuler);
        
        if (debugMode)
        {
            Debug.Log($"[CustomHybridIK_Link4Inverted] Y Delta: {yDelta:F4}, Rotation: {accumulatedRotation:F2}");
        }
    }
    
    IEnumerator InitializeTarget()
    {
        yield return new WaitForSeconds(0.2f);
        
        // Find IK target
        if (ikComponent != null)
        {
            try
            {
                // Try to get target transform
                FieldInfo targetField = ikType.GetField("targetTransform", 
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (targetField != null)
                {
                    ikTarget = targetField.GetValue(ikComponent) as Transform;
                }
            }
            catch { }
        }
        
        // Fallback: find by name
        if (ikTarget == null)
        {
            GameObject targetObj = GameObject.Find("TargetTransform");
            if (targetObj != null)
            {
                ikTarget = targetObj.transform;
            }
        }
        
        // Initialize tracking
        if (link4Transform != null)
        {
            initialLink4Rotation = link4Transform.localEulerAngles;
        }
        
        if (ikTarget != null)
        {
            lastTargetY = ikTarget.position.y;
        }
        
        isInitialized = true;
        
        Debug.Log($"[CustomHybridIK_Link4Inverted] Initialization complete. Target: {(ikTarget != null ? "Found" : "Missing")}");
    }
    
    
    /// <summary>
    /// Public method to manually trigger link4 search
    /// </summary>
    [ContextMenu("Find Link4 Node")]
    public void RefindLink4Node()
    {
        StartCoroutine(FindLink4Node());
    }
    
    /// <summary>
    /// Toggle inversion at runtime
    /// </summary>
    [ContextMenu("Toggle Link4 Inversion")]
    public void ToggleLink4Inversion()
    {
        enableLink4Inversion = !enableLink4Inversion;
        Debug.Log($"[CustomHybridIK] Link4 inversion: {enableLink4Inversion}");
    }
    
    void OnDrawGizmos()
    {
        if (!Application.isPlaying || !link4Found || link4Transform == null) return;
        
        // Draw link4 position
        Gizmos.color = enableLink4Inversion ? Color.green : Color.red;
        Gizmos.DrawWireSphere(link4Transform.position, 0.05f);
        
        // Draw axes
        Gizmos.color = Color.red;
        Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.2f);
        Gizmos.color = Color.green;
        Gizmos.DrawRay(link4Transform.position, link4Transform.up * 0.2f);
        Gizmos.color = Color.blue;
        Gizmos.DrawRay(link4Transform.position, link4Transform.forward * 0.2f);
    }
}