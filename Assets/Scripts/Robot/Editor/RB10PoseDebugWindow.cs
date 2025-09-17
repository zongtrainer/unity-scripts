using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot.Editor
{
    /// <summary>
    /// Editor window for debugging and testing RB10 robot pose
    /// </summary>
    public class RB10PoseDebugWindow : EditorWindow
    {
        private GameObject robotObject;
        private List<ArticulationBody> articulationBodies = new List<ArticulationBody>();
        private Vector2 scrollPosition;
        
        // Target angles
        private float[] targetAngles = new float[] { 45f, 0f, 90f, 0f, 90f, 0f };
        private float[] currentAngles = new float[6];
        
        // Drive settings
        private float stiffness = 10000f;
        private float damping = 100f;
        private float forceLimit = 1000f;
        
        [MenuItem("Tools/SmartTeaching/RB10 Pose Debug")]
        public static void ShowWindow()
        {
            var window = GetWindow<RB10PoseDebugWindow>("RB10 Pose Debug");
            window.minSize = new Vector2(400, 600);
        }
        
        void OnGUI()
        {
            EditorGUILayout.LabelField("RB10-1300E Pose Debug Tool", EditorStyles.boldLabel);
            EditorGUILayout.Space();
            
            // Robot selection
            EditorGUILayout.BeginHorizontal();
            robotObject = EditorGUILayout.ObjectField("Robot Object", robotObject, typeof(GameObject), true) as GameObject;
            if (GUILayout.Button("Find Robot", GUILayout.Width(100)))
            {
                FindRobot();
            }
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space();
            
            if (robotObject != null)
            {
                // Analyze button
                if (GUILayout.Button("Analyze Robot Structure", GUILayout.Height(30)))
                {
                    AnalyzeRobot();
                }
                
                EditorGUILayout.Space();
                
                // Display ArticulationBody info
                if (articulationBodies.Count > 0)
                {
                    EditorGUILayout.LabelField($"Found {articulationBodies.Count} ArticulationBodies", EditorStyles.helpBox);
                    
                    // Drive settings
                    EditorGUILayout.LabelField("Drive Settings", EditorStyles.boldLabel);
                    stiffness = EditorGUILayout.FloatField("Stiffness", stiffness);
                    damping = EditorGUILayout.FloatField("Damping", damping);
                    forceLimit = EditorGUILayout.FloatField("Force Limit", forceLimit);
                    
                    EditorGUILayout.Space();
                    
                    // Target angles
                    EditorGUILayout.LabelField("Target Joint Angles (degrees)", EditorStyles.boldLabel);
                    targetAngles[0] = EditorGUILayout.Slider("Joint 1 (Base)", targetAngles[0], -180, 180);
                    targetAngles[1] = EditorGUILayout.Slider("Joint 2 (Shoulder)", targetAngles[1], -130, 130);
                    targetAngles[2] = EditorGUILayout.Slider("Joint 3 (Elbow)", targetAngles[2], -162, 162);
                    targetAngles[3] = EditorGUILayout.Slider("Joint 4 (Wrist1)", targetAngles[3], -180, 180);
                    targetAngles[4] = EditorGUILayout.Slider("Joint 5 (Wrist2)", targetAngles[4], -180, 180);
                    targetAngles[5] = EditorGUILayout.Slider("Joint 6 (Wrist3)", targetAngles[5], -180, 180);
                    
                    EditorGUILayout.Space();
                    
                    // Apply buttons
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Apply Pose", GUILayout.Height(40)))
                    {
                        ApplyPose();
                    }
                    if (GUILayout.Button("Reset to Zero", GUILayout.Height(40)))
                    {
                        ResetToZero();
                    }
                    EditorGUILayout.EndHorizontal();
                    
                    if (GUILayout.Button("Default Pose (45,0,90,0,90,0)", GUILayout.Height(30)))
                    {
                        SetDefaultPose();
                    }
                    
                    EditorGUILayout.Space();
                    
                    // Current state
                    EditorGUILayout.LabelField("Current Joint States", EditorStyles.boldLabel);
                    
                    scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, GUILayout.Height(200));
                    
                    int jointIndex = 0;
                    foreach (var body in articulationBodies)
                    {
                        if (body.isRoot) continue;
                        if (body.jointType != ArticulationJointType.RevoluteJoint && 
                            body.jointType != ArticulationJointType.SphericalJoint) continue;
                        
                        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                        EditorGUILayout.LabelField($"Joint {jointIndex + 1}: {body.name}");
                        
                        if (Application.isPlaying)
                        {
                            float currentAngle = body.jointPosition[0] * Mathf.Rad2Deg;
                            EditorGUILayout.LabelField($"  Current: {currentAngle:F2}°");
                        }
                        
                        EditorGUILayout.LabelField($"  Target: {body.xDrive.target:F2}°");
                        EditorGUILayout.LabelField($"  Type: {body.jointType}");
                        EditorGUILayout.LabelField($"  Stiffness: {body.xDrive.stiffness}");
                        
                        // Individual joint control
                        if (GUILayout.Button($"Set to {targetAngles[Mathf.Min(jointIndex, 5)]}°"))
                        {
                            SetJointAngle(body, targetAngles[Mathf.Min(jointIndex, 5)]);
                        }
                        
                        EditorGUILayout.EndVertical();
                        jointIndex++;
                        
                        if (jointIndex >= 6) break;
                    }
                    
                    EditorGUILayout.EndScrollView();
                }
                else
                {
                    EditorGUILayout.HelpBox("No ArticulationBodies found. Click 'Analyze Robot Structure' to scan.", MessageType.Warning);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Please select or find the robot object first.", MessageType.Info);
            }
            
            EditorGUILayout.Space();
            
            // Troubleshooting section
            if (GUILayout.Button("Show Troubleshooting Tips"))
            {
                ShowTroubleshootingTips();
            }
        }
        
        void FindRobot()
        {
            string[] possibleNames = { "rb10_1300e", "rb10-1300e", "RB10_1300E", "RB10-1300E" };
            
            foreach (string name in possibleNames)
            {
                robotObject = GameObject.Find(name);
                if (robotObject != null)
                {
                    Debug.Log($"[RB10PoseDebug] Found robot: {robotObject.name}");
                    AnalyzeRobot();
                    break;
                }
            }
            
            if (robotObject == null)
            {
                Debug.LogWarning("[RB10PoseDebug] Robot not found. Please select manually.");
            }
        }
        
        void AnalyzeRobot()
        {
            if (robotObject == null) return;
            
            articulationBodies.Clear();
            
            ArticulationBody[] bodies = robotObject.GetComponentsInChildren<ArticulationBody>();
            articulationBodies.AddRange(bodies);
            
            Debug.Log($"[RB10PoseDebug] Analysis Results:");
            Debug.Log($"  Total ArticulationBodies: {bodies.Length}");
            
            int rootCount = 0;
            int revoluteCount = 0;
            int fixedCount = 0;
            
            foreach (var body in bodies)
            {
                if (body.isRoot) rootCount++;
                if (body.jointType == ArticulationJointType.RevoluteJoint) revoluteCount++;
                if (body.jointType == ArticulationJointType.FixedJoint) fixedCount++;
            }
            
            Debug.Log($"  Root bodies: {rootCount}");
            Debug.Log($"  Revolute joints: {revoluteCount}");
            Debug.Log($"  Fixed joints: {fixedCount}");
            
            // Sort by hierarchy depth
            articulationBodies = articulationBodies.OrderBy(b => GetDepth(b.transform)).ToList();
        }
        
        int GetDepth(Transform t)
        {
            int depth = 0;
            while (t.parent != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }
        
        void ApplyPose()
        {
            int jointIndex = 0;
            foreach (var body in articulationBodies)
            {
                if (body.isRoot) continue;
                if (body.jointType != ArticulationJointType.RevoluteJoint && 
                    body.jointType != ArticulationJointType.SphericalJoint) continue;
                
                if (jointIndex < targetAngles.Length)
                {
                    SetJointAngle(body, targetAngles[jointIndex]);
                }
                
                jointIndex++;
                if (jointIndex >= 6) break;
            }
            
            Debug.Log($"[RB10PoseDebug] Applied pose to {jointIndex} joints");
            
            if (Application.isPlaying)
            {
                EditorUtility.SetDirty(robotObject);
            }
        }
        
        void SetJointAngle(ArticulationBody body, float angleDegrees)
        {
            ArticulationDrive drive = body.xDrive;
            drive.stiffness = stiffness;
            drive.damping = damping;
            drive.forceLimit = forceLimit;
            drive.target = angleDegrees;
            body.xDrive = drive;
            
            // Force update in play mode
            if (Application.isPlaying)
            {
                body.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
            }
            
            Debug.Log($"[RB10PoseDebug] Set {body.name} to {angleDegrees}°");
        }
        
        void ResetToZero()
        {
            for (int i = 0; i < targetAngles.Length; i++)
            {
                targetAngles[i] = 0;
            }
            ApplyPose();
        }
        
        void SetDefaultPose()
        {
            targetAngles = new float[] { 45f, 0f, 90f, 0f, 90f, 0f };
            ApplyPose();
        }
        
        void ShowTroubleshootingTips()
        {
            string tips = @"RB10 Pose Troubleshooting:

1. ArticulationBody Not Moving:
   - Check Joint Type (should be RevoluteJoint, not FixedJoint)
   - Increase Stiffness (try 10000-50000)
   - Increase Force Limit (try 1000-10000)
   - Check if another script is overriding

2. Pose Not Applying:
   - Wait for physics to initialize (0.5s delay)
   - Check script execution order
   - Verify ArticulationBody hierarchy

3. Unstable Movement:
   - Reduce Stiffness if oscillating
   - Increase Damping (try 100-500)
   - Check physics timestep settings

4. In Edit Mode:
   - Some features only work in Play mode
   - Use Animation window for edit-time posing

5. Check Console for detailed logs!";
            
            EditorUtility.DisplayDialog("RB10 Troubleshooting", tips, "OK");
        }
    }
}