using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;

/// <summary>
/// 런타임 디버그 도구 - 실시간으로 IK 시스템과 회전 상태를 모니터링
/// </summary>
public class HybridIK_RuntimeDebugger : MonoBehaviour
{
    [Header("=== Real-Time Monitoring ===")]
    [SerializeField] private bool enableMonitoring = true;
    [SerializeField] private float updateInterval = 0.1f;
    
    [Header("=== IK System Status ===")]
    [SerializeField] private bool ikSystemActive = false;
    [SerializeField] private string ikComponentType = "";
    [SerializeField] private bool targetIsMoving = false;
    [SerializeField] private float targetYMovement = 0f;
    
    [Header("=== Link4 Status ===")]
    [SerializeField] private Vector3 link4LocalRotation;
    [SerializeField] private Vector3 link4WorldRotation;
    [SerializeField] private float link4RotationChangeX = 0f;
    [SerializeField] private bool link4IsRotating = false;
    
    [Header("=== Controller Status ===")]
    [SerializeField] private bool controllerFound = false;
    [SerializeField] private bool controllerEnabled = false;
    [SerializeField] private bool inversionActive = false;
    [SerializeField] private float inversionFactorX = 0f;
    
    [Header("=== Live Values ===")]
    [SerializeField] private Vector3 currentTargetPos;
    [SerializeField] private Vector3 lastTargetPos;
    [SerializeField] private float deltaY;
    
    [Header("=== Components References ===")]
    public Transform link4Transform;
    public Transform ikTarget;
    public Component ikComponent;
    public Component rotationController;
    
    // Private tracking
    private Vector3 previousLink4Rotation;
    private float monitorTimer = 0f;
    
    void Start()
    {
        StartCoroutine(InitializeDebugger());
    }
    
    IEnumerator InitializeDebugger()
    {
        yield return new WaitForSeconds(0.2f);
        
        FindComponents();
        
        if (ikTarget != null)
        {
            lastTargetPos = ikTarget.position;
        }
        
        if (link4Transform != null)
        {
            previousLink4Rotation = link4Transform.localEulerAngles;
        }
        
        Debug.Log("[RuntimeDebugger] Initialization complete");
        PrintInitialStatus();
    }
    
    void FindComponents()
    {
        // Find IK Component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name.Contains("HybridIK"))
            {
                ikComponent = comp;
                ikComponentType = comp.GetType().Name;
                ikSystemActive = (comp as MonoBehaviour)?.enabled ?? false;
                break;
            }
        }
        
        // Find rotation controller
        string[] controllerNames = {
            "HybridIK_UniversalLink4Controller",
            "HybridIK_Link4RotationController",
            "HybridIK_Link4RotationInverter",
            "HybridIK_CustomRotationSolver"
        };
        
        foreach (var name in controllerNames)
        {
            var comp = GetComponent(name);
            if (comp != null)
            {
                rotationController = comp;
                controllerFound = true;
                controllerEnabled = (comp as MonoBehaviour)?.enabled ?? false;
                
                // Get inversion settings
                ExtractControllerSettings(comp);
                break;
            }
        }
        
        // Auto-find transforms if not assigned
        if (link4Transform == null)
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                link4Transform = FindDeepChild(robot.transform, "link4");
            }
        }
        
        if (ikTarget == null)
        {
            if (ikComponent != null)
            {
                var field = ikComponent.GetType().GetField("targetTransform", 
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    ikTarget = field.GetValue(ikComponent) as Transform;
                }
            }
            
            if (ikTarget == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    ikTarget = targetObj.transform;
                }
            }
        }
    }
    
    void ExtractControllerSettings(Component controller)
    {
        if (controller == null) return;
        
        System.Type type = controller.GetType();
        
        // Get inversion enabled status
        var inversionEnabledField = type.GetField("enableRotationInversion", 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (inversionEnabledField != null)
        {
            inversionActive = (bool)inversionEnabledField.GetValue(controller);
        }
        
        // Get inversion factor
        var inversionFactorField = type.GetField("inversionFactorX", 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (inversionFactorField != null)
        {
            inversionFactorX = (float)inversionFactorField.GetValue(controller);
        }
        else
        {
            inversionFactorField = type.GetField("inversionMultiplierX", 
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (inversionFactorField != null)
            {
                inversionFactorX = (float)inversionFactorField.GetValue(controller);
            }
        }
    }
    
    void Update()
    {
        if (!enableMonitoring) return;
        
        monitorTimer += Time.deltaTime;
        if (monitorTimer >= updateInterval)
        {
            monitorTimer = 0f;
            UpdateMonitoring();
        }
    }
    
    void UpdateMonitoring()
    {
        // Monitor IK Target
        if (ikTarget != null)
        {
            currentTargetPos = ikTarget.position;
            Vector3 targetDelta = currentTargetPos - lastTargetPos;
            deltaY = targetDelta.y;
            targetYMovement = deltaY;
            targetIsMoving = targetDelta.magnitude > 0.001f;
            
            lastTargetPos = currentTargetPos;
        }
        
        // Monitor Link4
        if (link4Transform != null)
        {
            link4LocalRotation = link4Transform.localEulerAngles;
            link4WorldRotation = link4Transform.eulerAngles;
            
            // Calculate rotation change
            float rotDiff = Mathf.DeltaAngle(previousLink4Rotation.x, link4LocalRotation.x);
            link4RotationChangeX = rotDiff;
            link4IsRotating = Mathf.Abs(rotDiff) > 0.01f;
            
            previousLink4Rotation = link4LocalRotation;
        }
        
        // Re-check controller status
        if (rotationController != null)
        {
            controllerEnabled = (rotationController as MonoBehaviour)?.enabled ?? false;
            ExtractControllerSettings(rotationController);
        }
        
        // Log significant changes
        if (targetIsMoving && Mathf.Abs(deltaY) > 0.001f)
        {
            LogStatus();
        }
    }
    
    void LogStatus()
    {
        string status = "[RuntimeDebugger] ";
        status += $"Target Y Delta: {deltaY:F4} | ";
        status += $"Link4 X Rot: {link4LocalRotation.x:F1}° | ";
        status += $"Link4 Change: {link4RotationChangeX:F2}° | ";
        status += $"Controller: {(controllerEnabled ? "ON" : "OFF")} | ";
        status += $"Inversion: {(inversionActive ? $"ON ({inversionFactorX:F1})" : "OFF")}";
        
        Debug.Log(status);
    }
    
    void PrintInitialStatus()
    {
        Debug.Log("=== HYBRID IK RUNTIME STATUS ===");
        Debug.Log($"IK Component: {(ikComponent != null ? ikComponentType : "NOT FOUND")}");
        Debug.Log($"IK Active: {ikSystemActive}");
        Debug.Log($"Link4: {(link4Transform != null ? "Found" : "NOT FOUND")}");
        Debug.Log($"IK Target: {(ikTarget != null ? ikTarget.name : "NOT FOUND")}");
        Debug.Log($"Controller: {(controllerFound ? rotationController.GetType().Name : "NOT FOUND")}");
        Debug.Log($"Controller Enabled: {controllerEnabled}");
        Debug.Log($"Inversion Active: {inversionActive}");
        Debug.Log($"Inversion Factor X: {inversionFactorX}");
    }
    
    Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                return child;
            
            Transform found = FindDeepChild(child, name);
            if (found != null)
                return found;
        }
        return null;
    }
    
    // GUI for real-time display
    void OnGUI()
    {
        if (!enableMonitoring) return;
        
        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.alignment = TextAnchor.MiddleLeft;
        style.fontSize = 12;
        
        GUILayout.BeginArea(new Rect(10, 10, 400, 300));
        GUILayout.Box("=== HYBRID IK RUNTIME MONITOR ===", style);
        
        GUILayout.Label($"IK System: {(ikSystemActive ? "ACTIVE" : "INACTIVE")} ({ikComponentType})");
        GUILayout.Label($"Controller: {(controllerEnabled ? "ENABLED" : "DISABLED")}");
        GUILayout.Label($"Inversion: {(inversionActive ? $"ON (Factor: {inversionFactorX:F1})" : "OFF")}");
        GUILayout.Space(10);
        
        GUILayout.Label($"Target Y Movement: {targetYMovement:F4}");
        GUILayout.Label($"Link4 Local Rotation X: {link4LocalRotation.x:F1}°");
        GUILayout.Label($"Link4 Rotation Change X: {link4RotationChangeX:F2}°");
        GUILayout.Space(10);
        
        if (targetIsMoving)
        {
            GUILayout.Label("STATUS: Target is moving", style);
        }
        
        if (link4IsRotating)
        {
            GUILayout.Label("STATUS: Link4 is rotating", style);
        }
        
        if (!controllerEnabled && controllerFound)
        {
            GUI.color = Color.red;
            GUILayout.Label("WARNING: Controller is DISABLED!", style);
            GUI.color = Color.white;
        }
        
        if (!inversionActive && controllerEnabled)
        {
            GUI.color = Color.yellow;
            GUILayout.Label("WARNING: Inversion is OFF!", style);
            GUI.color = Color.white;
        }
        
        GUILayout.EndArea();
    }
    
    [ContextMenu("Force Refresh")]
    public void ForceRefresh()
    {
        FindComponents();
        PrintInitialStatus();
    }
    
    [ContextMenu("Enable Controller")]
    public void EnableController()
    {
        if (rotationController != null)
        {
            (rotationController as MonoBehaviour).enabled = true;
            Debug.Log("[RuntimeDebugger] Controller enabled");
        }
    }
    
    [ContextMenu("Test Target Movement")]
    public void TestTargetMovement()
    {
        if (ikTarget != null)
        {
            ikTarget.position += Vector3.up * 0.1f;
            Debug.Log("[RuntimeDebugger] Moved target up by 0.1");
        }
    }
}