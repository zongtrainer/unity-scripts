using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Reflection;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Hybrid IK 시스템 진단 도구
/// 현재 설정과 문제점을 분석
/// </summary>
public class HybridIK_DiagnosticTool : MonoBehaviour
{
    [Header("=== Diagnostic Results ===")]
    [TextArea(10, 20)]
    public string diagnosticReport = "Click 'Run Diagnostics' to analyze...";
    
    [Header("=== Found Components ===")]
    public Component foundIKComponent;
    public Transform foundLink4;
    public Transform foundLink5;
    public Transform foundIKTarget;
    
    [Header("=== IK System Info ===")]
    public string ikComponentType = "";
    public bool hasTargetTransform = false;
    public bool hasNodes = false;
    public int nodeCount = 0;
    
    [Header("=== Robot Structure ===")]
    public List<Transform> robotLinks = new List<Transform>();
    public List<string> linkNames = new List<string>();
    
    [Header("=== Settings Check ===")]
    public bool link5IsFixed = false;
    public Vector3 link4CurrentRotation;
    public Vector3 targetCurrentPosition;
    
    [ContextMenu("Run Full Diagnostics")]
    public void RunDiagnostics()
    {
        diagnosticReport = "=== HYBRID IK DIAGNOSTIC REPORT ===\n";
        diagnosticReport += $"Time: {System.DateTime.Now}\n\n";
        
        // 1. Find IK Component
        DiagnoseIKComponent();
        
        // 2. Find Robot Structure
        DiagnoseRobotStructure();
        
        // 3. Check IK Target
        DiagnoseIKTarget();
        
        // 4. Check Link States
        DiagnoseLinkStates();
        
        // 5. Check for Controllers
        DiagnoseControllers();
        
        // 6. Provide Recommendations
        ProvideRecommendations();
        
        Debug.Log(diagnosticReport);
    }
    
    void DiagnoseIKComponent()
    {
        diagnosticReport += "=== IK COMPONENT ANALYSIS ===\n";
        
        // Find any IK component
        Component[] components = GetComponents<Component>();
        foreach (var comp in components)
        {
            if (comp != null && comp.GetType().Name.Contains("HybridIK"))
            {
                foundIKComponent = comp;
                ikComponentType = comp.GetType().FullName;
                diagnosticReport += $"✓ Found IK Component: {ikComponentType}\n";
                
                // Analyze IK component
                AnalyzeIKComponent(comp);
                break;
            }
        }
        
        if (foundIKComponent == null)
        {
            // Search in hierarchy
            var allComps = GetComponentsInParent<Component>()
                .Concat(GetComponentsInChildren<Component>())
                .Where(c => c != null && c.GetType().Name.Contains("HybridIK"))
                .ToArray();
                
            if (allComps.Length > 0)
            {
                foundIKComponent = allComps[0];
                ikComponentType = allComps[0].GetType().FullName;
                diagnosticReport += $"✓ Found IK Component in hierarchy: {ikComponentType}\n";
                diagnosticReport += $"  Location: {foundIKComponent.gameObject.name}\n";
                AnalyzeIKComponent(foundIKComponent);
            }
            else
            {
                diagnosticReport += "✗ No IK Component found!\n";
            }
        }
        
        diagnosticReport += "\n";
    }
    
    void AnalyzeIKComponent(Component ikComp)
    {
        System.Type type = ikComp.GetType();
        
        // Check for targetTransform
        var targetField = type.GetField("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        var targetProp = type.GetProperty("targetTransform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (targetField != null || targetProp != null)
        {
            hasTargetTransform = true;
            Transform target = null;
            
            if (targetField != null)
                target = targetField.GetValue(ikComp) as Transform;
            else if (targetProp != null && targetProp.CanRead)
                target = targetProp.GetValue(ikComp) as Transform;
                
            if (target != null)
            {
                foundIKTarget = target;
                diagnosticReport += $"  ✓ Target Transform: {target.name}\n";
            }
            else
            {
                diagnosticReport += "  ✗ Target Transform is null\n";
            }
        }
        
        // Check for nodes
        var nodesField = type.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (nodesField != null)
        {
            var nodes = nodesField.GetValue(ikComp) as System.Collections.IList;
            if (nodes != null)
            {
                hasNodes = true;
                nodeCount = nodes.Count;
                diagnosticReport += $"  ✓ Nodes found: {nodeCount} nodes\n";
            }
        }
        
        // Check other important fields
        CheckField(type, ikComp, "rootNode");
        CheckField(type, ikComp, "endNode");
        CheckField(type, ikComp, "enableKeyframeConstraints");
        CheckField(type, ikComp, "numIterations");
    }
    
    void CheckField(System.Type type, Component comp, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (field != null)
        {
            var value = field.GetValue(comp);
            if (value != null)
            {
                diagnosticReport += $"  • {fieldName}: {value}\n";
            }
        }
    }
    
    void DiagnoseRobotStructure()
    {
        diagnosticReport += "=== ROBOT STRUCTURE ===\n";
        
        // Find robot root
        GameObject robot = GameObject.Find("rb10_1300e");
        if (robot == null)
        {
            robot = GameObject.Find("RB10");
        }
        
        if (robot == null)
        {
            // Check if this is the robot
            if (gameObject.name.ToLower().Contains("rb10") || gameObject.name.ToLower().Contains("robot"))
            {
                robot = gameObject;
            }
        }
        
        if (robot != null)
        {
            diagnosticReport += $"✓ Robot found: {robot.name}\n";
            
            // Find all links
            robotLinks.Clear();
            linkNames.Clear();
            
            for (int i = 0; i <= 6; i++)
            {
                Transform link = FindDeepChild(robot.transform, $"link{i}");
                if (link != null)
                {
                    robotLinks.Add(link);
                    linkNames.Add(link.name);
                    diagnosticReport += $"  ✓ {link.name} found\n";
                    
                    if (i == 4) foundLink4 = link;
                    if (i == 5) foundLink5 = link;
                }
                else
                {
                    diagnosticReport += $"  ✗ link{i} not found\n";
                }
            }
            
            // Check for TCP
            Transform tcp = FindDeepChild(robot.transform, "tcp");
            if (tcp != null)
            {
                diagnosticReport += $"  ✓ TCP found: {tcp.name}\n";
            }
        }
        else
        {
            diagnosticReport += "✗ Robot not found!\n";
        }
        
        diagnosticReport += "\n";
    }
    
    void DiagnoseIKTarget()
    {
        diagnosticReport += "=== IK TARGET ===\n";
        
        if (foundIKTarget == null)
        {
            // Try to find target
            GameObject[] targets = {
                GameObject.Find("TargetTransform"),
                GameObject.Find("IKTarget"),
                GameObject.Find("Target")
            };
            
            foreach (var target in targets)
            {
                if (target != null)
                {
                    foundIKTarget = target.transform;
                    diagnosticReport += $"✓ IK Target found: {target.name}\n";
                    break;
                }
            }
        }
        
        if (foundIKTarget != null)
        {
            targetCurrentPosition = foundIKTarget.position;
            diagnosticReport += $"  Position: {targetCurrentPosition}\n";
            diagnosticReport += $"  Rotation: {foundIKTarget.rotation.eulerAngles}\n";
        }
        else
        {
            diagnosticReport += "✗ No IK Target found!\n";
        }
        
        diagnosticReport += "\n";
    }
    
    void DiagnoseLinkStates()
    {
        diagnosticReport += "=== LINK STATES ===\n";
        
        if (foundLink4 != null)
        {
            link4CurrentRotation = foundLink4.localEulerAngles;
            diagnosticReport += $"✓ Link4 State:\n";
            diagnosticReport += $"  Local Rotation: {link4CurrentRotation}\n";
            diagnosticReport += $"  World Position: {foundLink4.position}\n";
            
            // Check for ArticulationBody
            var artBody = foundLink4.GetComponent<ArticulationBody>();
            if (artBody != null)
            {
                diagnosticReport += $"  ✓ Has ArticulationBody\n";
                diagnosticReport += $"    Joint Type: {artBody.jointType}\n";
                diagnosticReport += $"    DOF: {artBody.dofCount}\n";
            }
        }
        else
        {
            diagnosticReport += "✗ Link4 not found!\n";
        }
        
        if (foundLink5 != null)
        {
            diagnosticReport += $"✓ Link5 State:\n";
            diagnosticReport += $"  Local Rotation: {foundLink5.localEulerAngles}\n";
            
            // Check if link5 is fixed
            var artBody = foundLink5.GetComponent<ArticulationBody>();
            if (artBody != null)
            {
                if (artBody.jointType == ArticulationJointType.FixedJoint || artBody.dofCount == 0)
                {
                    link5IsFixed = true;
                    diagnosticReport += $"  ✓ Link5 is FIXED (as expected)\n";
                }
                else
                {
                    diagnosticReport += $"  ⚠ Link5 is NOT fixed (Joint: {artBody.jointType})\n";
                }
            }
        }
        
        diagnosticReport += "\n";
    }
    
    void DiagnoseControllers()
    {
        diagnosticReport += "=== ROTATION CONTROLLERS ===\n";
        
        // Check for our controllers
        var controllers = new string[] {
            "HybridIK_UniversalLink4Controller",
            "HybridIK_Link4RotationController",
            "HybridIK_Link4RotationInverter",
            "HybridIK_CustomRotationSolver"
        };
        
        bool foundController = false;
        
        foreach (var controllerName in controllers)
        {
            var comp = GetComponent(controllerName);
            if (comp != null)
            {
                foundController = true;
                diagnosticReport += $"✓ Found: {controllerName}\n";
                
                // Check if enabled
                var mb = comp as MonoBehaviour;
                if (mb != null)
                {
                    diagnosticReport += $"  Enabled: {mb.enabled}\n";
                }
            }
        }
        
        if (!foundController)
        {
            diagnosticReport += "✗ No rotation controller found!\n";
            diagnosticReport += "  Add HybridIK_UniversalLink4Controller component\n";
        }
        
        diagnosticReport += "\n";
    }
    
    void ProvideRecommendations()
    {
        diagnosticReport += "=== RECOMMENDATIONS ===\n";
        
        List<string> issues = new List<string>();
        
        // Check critical components
        if (foundIKComponent == null)
            issues.Add("• IK Component not found - Add _HybridIK or MT_HybridIK");
            
        if (foundLink4 == null)
            issues.Add("• Link4 not found - Check robot hierarchy");
            
        if (foundIKTarget == null)
            issues.Add("• IK Target not found - Create TargetTransform GameObject");
            
        if (!link5IsFixed && foundLink5 != null)
            issues.Add("• Link5 is not fixed - Set ArticulationBody to FixedJoint");
        
        // Provide solutions
        if (issues.Count > 0)
        {
            diagnosticReport += "Issues found:\n";
            foreach (var issue in issues)
            {
                diagnosticReport += issue + "\n";
            }
        }
        else
        {
            diagnosticReport += "✓ All critical components found!\n";
        }
        
        diagnosticReport += "\nSetup Steps:\n";
        diagnosticReport += "1. Add HybridIK_UniversalLink4Controller to robot\n";
        diagnosticReport += "2. Set 'Enable Rotation Inversion' = true\n";
        diagnosticReport += "3. Set 'Inversion Factor X' = -1\n";
        diagnosticReport += "4. Set 'Update Timing' = LateUpdate\n";
        diagnosticReport += "5. Press Play and test Y movement\n";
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
    
    [ContextMenu("Clear Report")]
    public void ClearReport()
    {
        diagnosticReport = "Click 'Run Diagnostics' to analyze...";
        foundIKComponent = null;
        foundLink4 = null;
        foundLink5 = null;
        foundIKTarget = null;
        robotLinks.Clear();
        linkNames.Clear();
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(HybridIK_DiagnosticTool))]
public class HybridIK_DiagnosticToolEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        
        EditorGUILayout.Space();
        
        HybridIK_DiagnosticTool tool = (HybridIK_DiagnosticTool)target;
        
        if (GUILayout.Button("Run Full Diagnostics", GUILayout.Height(30)))
        {
            tool.RunDiagnostics();
        }
        
        if (GUILayout.Button("Clear Report"))
        {
            tool.ClearReport();
        }
        
        EditorGUILayout.Space();
        
        EditorGUILayout.HelpBox(
            "This tool analyzes your Hybrid IK setup and identifies issues.\n" +
            "Run diagnostics to get detailed information about:\n" +
            "• IK Component configuration\n" +
            "• Robot structure and links\n" +
            "• IK Target setup\n" +
            "• Rotation controller status",
            MessageType.Info
        );
    }
}
#endif