using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Direct joint recorder that bypasses jointPosition.dofCount issues
    /// by using ArticulationBody.GetJointPositions() directly
    /// </summary>
    public class DirectJointRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.05f;
        public float angleThreshold = 0.5f;
        public bool recordFKCoordinates = true;
        
        [Header("Robot References")]
        private ArticulationBody robotRoot;
        private ArticulationBody[] allArticulationBodies;
        private ArticulationBody[] jointBodies = new ArticulationBody[6];
        
        [Header("Recording State")]
        public bool isRecording = false;
        public int recordedWaypointCount = 0;
        
        private List<Waypoint> recordedWaypoints;
        private int waypointIdCounter = 0;
        private float[] lastValidAngles = new float[6];
        private bool[] hasEverHadValidAngle = new bool[6];
        
        void Start()
        {
            recordedWaypoints = new List<Waypoint>();
            InitializeRobot();
        }
        
        void InitializeRobot()
        {
            // Find robot GameObject
            GameObject robot = null;
            string[] robotNames = { "rb10_1300e", "RB10-1300e", "Robot", "UR5" };
            foreach (var robotName in robotNames)
            {
                robot = GameObject.Find(robotName);
                if (robot != null) 
                {
                    Debug.Log($"[DirectJointRecorder] Found robot GameObject: {robot.name}");
                    break;
                }
            }
            
            if (robot == null)
            {
                Debug.LogError("[DirectJointRecorder] Robot GameObject not found!");
                return;
            }
            
            // Find robot root ArticulationBody
            robotRoot = robot.GetComponent<ArticulationBody>();
            if (robotRoot == null || !robotRoot.isRoot)
            {
                // Try to find root in children
                allArticulationBodies = robot.GetComponentsInChildren<ArticulationBody>();
                foreach (var ab in allArticulationBodies)
                {
                    if (ab.isRoot)
                    {
                        robotRoot = ab;
                        Debug.Log($"[DirectJointRecorder] Found robot root: {ab.name}");
                        break;
                    }
                }
            }
            
            if (robotRoot == null)
            {
                Debug.LogError("[DirectJointRecorder] No root ArticulationBody found!");
                return;
            }
            
            // Find the 6 joint bodies using deep search
            for (int i = 1; i <= 6; i++)
            {
                // First try to find link{i}
                Transform linkTransform = FindDeepChild(robot.transform, $"link{i}");
                
                // If not found, try joint{i}
                if (linkTransform == null)
                    linkTransform = FindDeepChild(robot.transform, $"joint{i}");
                
                if (linkTransform != null)
                {
                    ArticulationBody joint = linkTransform.GetComponent<ArticulationBody>();
                    if (joint != null)
                    {
                        jointBodies[i-1] = joint;
                        Debug.Log($"[DirectJointRecorder] Found joint {i}: {linkTransform.name}");
                        
                        // Initialize with current position if possible
                        lastValidAngles[i-1] = GetDirectJointAngle(joint);
                        hasEverHadValidAngle[i-1] = Mathf.Abs(lastValidAngles[i-1]) > 0.001f;
                    }
                    else
                    {
                        Debug.LogError($"[DirectJointRecorder] Link {i} found but has no ArticulationBody!");
                    }
                }
                else
                {
                    Debug.LogError($"[DirectJointRecorder] Could not find link{i} or joint{i}!");
                }
            }
            
            Debug.Log($"[DirectJointRecorder] Initialized with {jointBodies.Count(j => j != null)} joints");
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
        
        /// <summary>
        /// Get joint angle using direct ArticulationBody methods
        /// </summary>
        float GetDirectJointAngle(ArticulationBody joint)
        {
            if (joint == null) return 0f;
            
            // Get joint index once at the beginning
            int jointIndex = System.Array.IndexOf(jointBodies, joint);
            
            // Method 1: Use GetJointPositions (most reliable)
            List<float> positions = new List<float>();
            joint.GetJointPositions(positions);
            
            if (positions.Count > 0)
            {
                // Convert from radians to degrees
                float angle = positions[0] * Mathf.Rad2Deg;
                
                // Validate the angle
                if (!float.IsNaN(angle) && !float.IsInfinity(angle) && Mathf.Abs(angle) < 360f)
                {
                    // Check if this is link1 (index 0) - invert the angle like link5
                    if (jointIndex == 0)  // link1 is at index 0
                    {
                        angle = -angle;  // Invert the angle
                        Debug.Log($"[DirectJointRecorder] Link1 angle inverted: {-angle}° -> {angle}°");
                    }
                    
                    return angle;
                }
            }
            
            // Method 2: Try xDrive.target as fallback
            if (joint.jointType == ArticulationJointType.RevoluteJoint)
            {
                var drive = joint.xDrive;
                float target = drive.target;
                
                if (!float.IsNaN(target) && !float.IsInfinity(target))
                {
                    // Check if this is link1 (index 0) - invert the angle like link5
                    if (jointIndex == 0)  // link1 is at index 0
                    {
                        target = -target;  // Invert the angle
                        Debug.LogWarning($"[DirectJointRecorder] Using xDrive.target fallback for link1 (inverted): {-target}° -> {target}°");
                    }
                    else
                    {
                        Debug.LogWarning($"[DirectJointRecorder] Using xDrive.target fallback for {joint.name}: {target}°");
                    }
                    return target;
                }
            }
            
            // Method 3: If all else fails, return cached value if available
            if (jointIndex >= 0 && hasEverHadValidAngle[jointIndex])
            {
                Debug.LogWarning($"[DirectJointRecorder] Using cached value for {joint.name}: {lastValidAngles[jointIndex]}°");
                return lastValidAngles[jointIndex];
            }
            
            Debug.LogError($"[DirectJointRecorder] Failed to read angle for {joint.name}");
            return 0f;
        }
        
        /// <summary>
        /// Get all joint angles with caching and validation
        /// </summary>
        float[] GetAllJointAngles()
        {
            float[] angles = new float[6];
            
            for (int i = 0; i < 6; i++)
            {
                if (jointBodies[i] != null)
                {
                    float angle = GetDirectJointAngle(jointBodies[i]);
                    
                    // If we got a valid non-zero angle, update cache
                    if (Mathf.Abs(angle) > 0.001f)
                    {
                        lastValidAngles[i] = angle;
                        hasEverHadValidAngle[i] = true;
                        angles[i] = angle;
                    }
                    // If angle is zero but we have a valid cache, use cache
                    else if (hasEverHadValidAngle[i])
                    {
                        angles[i] = lastValidAngles[i];
                        Debug.LogWarning($"[DirectJointRecorder] Joint {i+1} returned 0, using cached: {lastValidAngles[i]}°");
                    }
                    // Otherwise use the zero
                    else
                    {
                        angles[i] = 0f;
                    }
                }
                else
                {
                    angles[i] = hasEverHadValidAngle[i] ? lastValidAngles[i] : 0f;
                }
            }
            
            // Validate: If ALL angles are zero and we have some cached values, use all cached
            int zeroCount = angles.Count(a => Mathf.Abs(a) < 0.001f);
            int cacheCount = hasEverHadValidAngle.Count(h => h);
            
            if (zeroCount == 6 && cacheCount > 0)
            {
                Debug.LogWarning("[DirectJointRecorder] All angles zero, using full cache");
                return (float[])lastValidAngles.Clone();
            }
            
            return angles;
        }
        
        public void StartRecording()
        {
            if (jointBodies.Any(j => j == null))
            {
                Debug.LogError("[DirectJointRecorder] Not all joints initialized!");
                return;
            }
            
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            isRecording = true;
            
            // Force physics sync before starting
            Physics.SyncTransforms();
            
            // Get initial angles
            float[] initialAngles = GetAllJointAngles();
            string angleStr = string.Join(", ", initialAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[DirectJointRecorder] Recording started with angles: [{angleStr}]");
            
            StartCoroutine(RecordingCoroutine());
        }
        
        public void StopRecording()
        {
            isRecording = false;
            recordedWaypointCount = recordedWaypoints.Count;
            Debug.Log($"[DirectJointRecorder] Stopped. {recordedWaypointCount} waypoints recorded");
        }
        
        IEnumerator RecordingCoroutine()
        {
            while (isRecording)
            {
                CaptureWaypoint();
                yield return new WaitForSeconds(recordingInterval);
            }
        }
        
        void CaptureWaypoint()
        {
            // Force physics sync
            Physics.SyncTransforms();
            
            // Get angles with validation
            float[] angles = GetAllJointAngles();
            
            // Create waypoint
            var waypoint = new Waypoint
            {
                Id = waypointIdCounter++,
                Type = "joint",
                Speed = 40.0f,
                BlendRadius = 10.0f
            };
            
            waypoint.SetJointAngles(angles);
            
            recordedWaypoints.Add(waypoint);
            recordedWaypointCount = recordedWaypoints.Count;
            
            // Log non-zero captures
            if (angles.Any(a => Mathf.Abs(a) > 0.001f))
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[DirectJointRecorder] Waypoint {waypoint.Id}: [{angleStr}]");
            }
        }
        
        public YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? "direct_recorded",
                MotionType = "joint_path",
                ExecutionMode = "j_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    JointSpeedDegS = 20.0f,
                    JointAccelDegS2 = 40.0f,
                    BlendOption = "RADIUS",
                    BlendType = "INTENDED"
                },
                Waypoints = new List<Waypoint>(recordedWaypoints)
            };
            
            // Adjust speeds for smooth stopping
            if (motion.Waypoints.Count >= 2)
            {
                motion.Waypoints[motion.Waypoints.Count - 1].Speed = 10.0f;
                motion.Waypoints[motion.Waypoints.Count - 1].BlendRadius = 0.0f;
                
                if (motion.Waypoints.Count > 2)
                {
                    motion.Waypoints[motion.Waypoints.Count - 2].Speed = 15.0f;
                }
            }
            
            yamlData.Motions.Add(motion);
            return yamlData;
        }
        
        public async System.Threading.Tasks.Task<bool> SaveRecordingAsYaml(string fileName)
        {
            var yamlData = ConvertToYaml(System.IO.Path.GetFileNameWithoutExtension(fileName));
            
            var serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            return await serializer.SaveYamlFileAsync(yamlData, fileName, SaveContext.Recorded);
        }
    }
}