using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Real-time FK (Forward Kinematics) monitor for joint angle visualization and debugging
    /// </summary>
    public class FKMonitor : MonoBehaviour
    {
        [Header("Display Settings")]
        [Tooltip("Show the monitoring GUI overlay")]
        public bool showMonitorGUI = true;
        
        [Tooltip("Position of the monitor window")]
        public Vector2 windowPosition = new Vector2(10, 10);
        
        [Tooltip("Size of the monitor window")]
        public Vector2 windowSize = new Vector2(400, 350);
        
        [Header("Robot References")]
        private List<ArticulationBody> jointBodies;
        private Transform tcpTransform;
        
        [Header("Monitoring Data")]
        private float[] currentJointAngles = new float[6];
        private float[] xDriveTargets = new float[6];
        private float[] jointPositions = new float[6];
        private Vector3 tcpPosition;
        private Vector3 tcpRotation;
        
        [Header("Comparison Data")]
        public bool enableComparison = false;
        private float[] referenceAngles = new float[6];
        private float[] angleDifferences = new float[6];
        
        [Header("History Tracking")]
        [Tooltip("Track angle history for trend analysis")]
        public bool trackHistory = true;
        public int historySize = 100;
        private Queue<float[]> angleHistory = new Queue<float[]>();
        
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle headerStyle;
        private GUIStyle warningStyle;
        
        void Start()
        {
            InitializeRobotReferences();
            InitializeGUIStyles();
        }
        
        void InitializeRobotReferences()
        {
            GameObject robot = null;
            
            // Try to find robot
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5" };
            foreach (var robotName in robotNames)
            {
                robot = GameObject.Find(robotName);
                if (robot != null) break;
            }
            
            if (robot != null)
            {
                // Find TCP
                if (tcpTransform == null)
                {
                    Transform tcp = robot.transform.Find("tcp");
                    if (tcp == null) tcp = robot.transform.Find("TCP");
                    if (tcp == null) tcp = robot.transform.Find("link6/tcp");
                    if (tcp == null) tcp = robot.transform.Find("link6/TCP");
                    
                    if (tcp != null)
                    {
                        tcpTransform = tcp;
                        Debug.Log($"[FKMonitor] TCP found at: {robot.name}/{tcp.name}");
                    }
                }
                
                // Find joint bodies
                jointBodies = new List<ArticulationBody>();
                for (int i = 1; i <= 6; i++)
                {
                    Transform link = FindDeepChild(robot.transform, $"link{i}");
                    if (link == null)
                        link = FindDeepChild(robot.transform, $"joint{i}");
                    
                    if (link != null)
                    {
                        ArticulationBody ab = link.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            jointBodies.Add(ab);
                        }
                    }
                }
                
                Debug.Log($"[FKMonitor] Initialized with {jointBodies.Count} joint bodies");
            }
            else
            {
                Debug.LogWarning("[FKMonitor] Robot not found!");
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        void InitializeGUIStyles()
        {
            // Initialize styles will be done in OnGUI when skin is available
        }
        
        void Update()
        {
            UpdateMonitoringData();
            
            if (trackHistory)
            {
                RecordHistory();
            }
        }
        
        void UpdateMonitoringData()
        {
            // Update joint angles
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    // Get xDrive target
                    xDriveTargets[i] = jointBodies[i].xDrive.target;
                    
                    // Get actual joint position
                    if (jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        jointPositions[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
                    }
                    
                    // Use xDrive target as current angle (more accurate for recording)
                    currentJointAngles[i] = xDriveTargets[i];
                    
                    // Calculate differences if comparison enabled
                    if (enableComparison)
                    {
                        angleDifferences[i] = currentJointAngles[i] - referenceAngles[i];
                    }
                }
            }
            
            // Update TCP position and rotation
            if (tcpTransform != null)
            {
                tcpPosition = tcpTransform.position * 1000f; // Convert to mm
                tcpRotation = tcpTransform.rotation.eulerAngles;
            }
        }
        
        void RecordHistory()
        {
            float[] snapshot = new float[6];
            Array.Copy(currentJointAngles, snapshot, 6);
            
            angleHistory.Enqueue(snapshot);
            
            while (angleHistory.Count > historySize)
            {
                angleHistory.Dequeue();
            }
        }
        
        public void SetReferenceAngles(float[] angles)
        {
            if (angles != null && angles.Length == 6)
            {
                Array.Copy(angles, referenceAngles, 6);
                enableComparison = true;
                Debug.Log("[FKMonitor] Reference angles set for comparison");
            }
        }
        
        public float[] GetCurrentAngles()
        {
            return (float[])currentJointAngles.Clone();
        }
        
        void OnGUI()
        {
            if (!showMonitorGUI) return;
            
            // Initialize styles if not done
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label);
                labelStyle.fontSize = 12;
                labelStyle.normal.textColor = Color.white;
                
                valueStyle = new GUIStyle(GUI.skin.label);
                valueStyle.fontSize = 12;
                valueStyle.fontStyle = FontStyle.Bold;
                valueStyle.normal.textColor = Color.cyan;
                
                headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.fontSize = 14;
                headerStyle.fontStyle = FontStyle.Bold;
                headerStyle.normal.textColor = Color.yellow;
                
                warningStyle = new GUIStyle(GUI.skin.label);
                warningStyle.fontSize = 12;
                warningStyle.normal.textColor = Color.red;
            }
            
            // Create window rect
            Rect windowRect = new Rect(windowPosition.x, windowPosition.y, windowSize.x, windowSize.y);
            
            // Draw background
            GUI.Box(windowRect, "");
            GUI.Box(windowRect, "");  // Double box for darker background
            
            // Begin GUI area
            GUILayout.BeginArea(new Rect(windowRect.x + 10, windowRect.y + 10, 
                                         windowRect.width - 20, windowRect.height - 20));
            
            // Title
            GUILayout.Label("FK Joint Angle Monitor", headerStyle);
            GUILayout.Space(10);
            
            // Joint angles section
            GUILayout.Label("Joint Angles (degrees):", labelStyle);
            for (int i = 0; i < 6; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"J{i+1}:", labelStyle, GUILayout.Width(30));
                
                // xDrive Target
                GUILayout.Label($"Target: {xDriveTargets[i]:F4}°", valueStyle, GUILayout.Width(120));
                
                // Actual Position
                GUILayout.Label($"Actual: {jointPositions[i]:F4}°", labelStyle, GUILayout.Width(120));
                
                // Error
                float error = Mathf.Abs(xDriveTargets[i] - jointPositions[i]);
                if (error > 0.5f)
                {
                    GUILayout.Label($"Err: {error:F4}°", warningStyle);
                }
                else
                {
                    GUILayout.Label($"Err: {error:F4}°", labelStyle);
                }
                
                GUILayout.EndHorizontal();
            }
            
            GUILayout.Space(10);
            
            // TCP Position section
            if (tcpTransform != null)
            {
                GUILayout.Label("TCP Position (mm):", labelStyle);
                GUILayout.Label($"X: {tcpPosition.x:F2}, Y: {tcpPosition.z:F2}, Z: {tcpPosition.y:F2}", valueStyle);
                
                GUILayout.Label("TCP Rotation (degrees):", labelStyle);
                GUILayout.Label($"RX: {tcpRotation.x:F2}, RY: {tcpRotation.y:F2}, RZ: {tcpRotation.z:F2}", valueStyle);
            }
            
            // Comparison section
            if (enableComparison)
            {
                GUILayout.Space(10);
                GUILayout.Label("Angle Differences from Reference:", labelStyle);
                for (int i = 0; i < 6; i++)
                {
                    float diff = angleDifferences[i];
                    string diffStr = diff >= 0 ? $"+{diff:F4}°" : $"{diff:F4}°";
                    
                    if (Mathf.Abs(diff) > 1.0f)
                    {
                        GUILayout.Label($"J{i+1}: {diffStr}", warningStyle);
                    }
                    else
                    {
                        GUILayout.Label($"J{i+1}: {diffStr}", labelStyle);
                    }
                }
            }
            
            // Statistics
            if (trackHistory && angleHistory.Count > 0)
            {
                GUILayout.Space(10);
                GUILayout.Label($"History: {angleHistory.Count} samples", labelStyle);
            }
            
            GUILayout.EndArea();
        }
        
        /// <summary>
        /// Export current monitoring data to string
        /// </summary>
        public string ExportCurrentData()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"FK Monitor Data - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine("=====================================");
            sb.AppendLine("Joint Angles (degrees):");
            
            for (int i = 0; i < 6; i++)
            {
                sb.AppendLine($"  J{i+1}: Target={xDriveTargets[i]:F4}°, Actual={jointPositions[i]:F4}°, Error={Mathf.Abs(xDriveTargets[i] - jointPositions[i]):F4}°");
            }
            
            if (tcpTransform != null)
            {
                sb.AppendLine($"\nTCP Position (mm): X={tcpPosition.x:F2}, Y={tcpPosition.z:F2}, Z={tcpPosition.y:F2}");
                sb.AppendLine($"TCP Rotation (deg): RX={tcpRotation.x:F2}, RY={tcpRotation.y:F2}, RZ={tcpRotation.z:F2}");
            }
            
            if (enableComparison)
            {
                sb.AppendLine("\nDifferences from Reference:");
                for (int i = 0; i < 6; i++)
                {
                    sb.AppendLine($"  J{i+1}: {(angleDifferences[i] >= 0 ? "+" : "")}{angleDifferences[i]:F4}°");
                }
            }
            
            return sb.ToString();
        }
    }
}