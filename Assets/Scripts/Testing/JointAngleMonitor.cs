using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Simple monitor to display actual joint angles from ArticulationBody
    /// </summary>
    public class JointAngleMonitor : MonoBehaviour
    {
        [Header("Robot Configuration")]
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("Display Settings")]
        public bool showDebugLogs = true;
        public float updateInterval = 0.5f; // Update every 0.5 seconds
        
        [Header("Current Joint Angles")]
        [SerializeField] private float[] currentAngles = new float[6];
        [SerializeField] private float[] targetAngles = new float[6];
        [SerializeField] private float[] transformAngles = new float[6];
        
        private float lastUpdateTime;
        
        void Start()
        {
            if (jointBodies.Count == 0)
            {
                FindJointBodies();
            }
            
            Debug.Log($"[JointAngleMonitor] Initialized with {jointBodies.Count} joints");
        }
        
        void FindJointBodies()
        {
            jointBodies.Clear();
            
            // Find robot root
            GameObject robot = GameObject.Find("rb10_1300e") ?? GameObject.Find("link0");
            if (robot == null)
            {
                // Try finding by ArticulationBody
                var rootBodies = FindObjectsOfType<ArticulationBody>().Where(ab => ab.isRoot).ToArray();
                if (rootBodies.Length > 0)
                {
                    robot = rootBodies[0].gameObject;
                }
            }
            
            if (robot != null)
            {
                // Find link1 through link6
                for (int i = 1; i <= 6; i++)
                {
                    string linkName = $"link{i}";
                    Transform linkTransform = FindDeepChild(robot.transform, linkName);
                    
                    if (linkTransform != null)
                    {
                        ArticulationBody ab = linkTransform.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            jointBodies.Add(ab);
                            Debug.Log($"[JointAngleMonitor] Found {linkName} with ArticulationBody");
                        }
                    }
                }
            }
            
            Debug.Log($"[JointAngleMonitor] Found {jointBodies.Count} joint bodies");
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        void Update()
        {
            if (Time.time - lastUpdateTime < updateInterval)
                return;
                
            lastUpdateTime = Time.time;
            UpdateJointAngles();
        }
        
        void UpdateJointAngles()
        {
            if (jointBodies.Count != 6)
            {
                if (showDebugLogs)
                    Debug.LogWarning($"[JointAngleMonitor] Expected 6 joints, found {jointBodies.Count}");
                return;
            }
            
            for (int i = 0; i < 6; i++)
            {
                if (jointBodies[i] == null)
                    continue;
                
                // Method 1: jointPosition (actual current position in radians)
                if (jointBodies[i].jointPosition.dofCount > 0)
                {
                    float radians = jointBodies[i].jointPosition[0];
                    currentAngles[i] = radians * Mathf.Rad2Deg;
                }
                
                // Method 2: xDrive.target (commanded target position)
                targetAngles[i] = jointBodies[i].xDrive.target;
                
                // Method 3: Transform localRotation
                Vector3 euler = jointBodies[i].transform.localRotation.eulerAngles;
                
                // Select appropriate axis based on joint configuration
                switch (i)
                {
                    case 0: // Joint 1 - Y axis rotation
                    case 4: // Joint 5 - Y axis rotation
                        transformAngles[i] = euler.y;
                        break;
                    default: // Joints 2,3,4,6 - X axis rotation
                        transformAngles[i] = euler.x;
                        break;
                }
                
                // Normalize to -180 to +180 range
                if (transformAngles[i] > 180f)
                    transformAngles[i] -= 360f;
            }
            
            if (showDebugLogs)
            {
                Debug.Log("=== Joint Angle Monitor ===");
                for (int i = 0; i < 6; i++)
                {
                    Debug.Log($"Joint {i+1}: Current={currentAngles[i]:F2}°, Target={targetAngles[i]:F2}°, Transform={transformAngles[i]:F2}°");
                }
                
                // Also log as a single line for easy comparison
                string currentStr = string.Join(", ", currentAngles.Select(a => a.ToString("F2")));
                Debug.Log($"[JointAngleMonitor] All current angles: [{currentStr}]");
            }
        }
        
        /// <summary>
        /// Get current joint angles for external use
        /// </summary>
        public float[] GetCurrentJointAngles()
        {
            UpdateJointAngles();
            return (float[])currentAngles.Clone();
        }
        
        /// <summary>
        /// Force immediate update and log
        /// </summary>
        [ContextMenu("Force Update")]
        public void ForceUpdate()
        {
            UpdateJointAngles();
            
            Debug.Log("=== FORCED UPDATE - Joint Angles ===");
            for (int i = 0; i < 6; i++)
            {
                Debug.Log($"Joint {i+1}:");
                Debug.Log($"  Position (actual): {currentAngles[i]:F4}°");
                Debug.Log($"  Target (xDrive):   {targetAngles[i]:F4}°");
                Debug.Log($"  Transform:         {transformAngles[i]:F4}°");
                Debug.Log($"  Difference:        {(currentAngles[i] - targetAngles[i]):F4}°");
            }
        }
    }
}