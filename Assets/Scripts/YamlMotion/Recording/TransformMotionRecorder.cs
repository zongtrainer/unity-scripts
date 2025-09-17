using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Transform rotation을 직접 읽어서 모션을 레코딩하는 레코더
    /// ArticulationBody가 작동하지 않을 때 사용
    /// </summary>
    public class TransformMotionRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.1f;
        public bool isRecording = false;
        
        [Header("Robot Links")]
        public Transform[] jointTransforms = new Transform[6];
        public string[] jointNames = { "link1", "link2", "link3", "link4", "link5", "link6" };
        
        [Header("Joint Configuration")]
        [Tooltip("Rotation axis for each joint")]
        public AxisConfig[] jointAxisConfigs = new AxisConfig[6];
        
        [Header("Current Angles")]
        public float[] currentJointAngles = new float[6];
        public Vector3[] currentEulerAngles = new Vector3[6];
        
        [Header("Recording State")]
        public int recordedWaypointCount = 0;
        public bool debugLogging = true;
        
        [Header("Link3 Special Handling")]
        public bool fixLink3Over90 = true;
        
        [Header("Target Transform Control")]
        [Tooltip("Target transform for controlling link4,5,6 joints")]
        public Transform targetTransform;
        [Tooltip("Use target transform for link4,5,6 instead of actual joints")]
        public bool useTargetTransformForEndEffector = false;
        [Tooltip("Initial rotation offset of target transform")]
        public Vector3 targetTransformInitialRotation = new Vector3(0, 45, 0);
        [Tooltip("Debug target transform mapping")]
        public bool debugTargetMapping = false;
        
        [System.Serializable]
        public class AxisConfig
        {
            public string jointName;
            public RotationAxis axis = RotationAxis.X;
            public bool invertAngle = false;
            public float angleOffset = 0f;
            
            public AxisConfig(string name, RotationAxis ax, bool invert = false)
            {
                jointName = name;
                axis = ax;
                invertAngle = invert;
            }
        }
        
        public enum RotationAxis
        {
            X, Y, Z
        }
        
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private Coroutine recordingCoroutine;
        private int waypointIdCounter = 0;
        
        void Start()
        {
            InitializeRobot();
            ConfigureJointAxes();
        }
        
        void InitializeRobot()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null)
            {
                Debug.LogError("[TransformMotionRecorder] Robot not found!");
                return;
            }
            
            // Find all joint transforms
            for (int i = 0; i < 6; i++)
            {
                if (jointTransforms[i] == null)
                {
                    jointTransforms[i] = FindDeepChild(robot.transform, jointNames[i]);
                    if (jointTransforms[i] == null)
                    {
                        Debug.LogError($"[TransformMotionRecorder] Could not find {jointNames[i]}!");
                    }
                }
            }
            
            Debug.Log($"[TransformMotionRecorder] Initialized with {jointTransforms.Count(t => t != null)} joint transforms");
        }
        
        void ConfigureJointAxes()
        {
            // RB10_1300e joint configuration
            jointAxisConfigs[0] = new AxisConfig("link1", RotationAxis.Y, true);  // Base rotates around Y, inverted
            jointAxisConfigs[1] = new AxisConfig("link2", RotationAxis.X, false); // Shoulder around X
            jointAxisConfigs[2] = new AxisConfig("link3", RotationAxis.X, false); // Elbow around X
            jointAxisConfigs[3] = new AxisConfig("link4", RotationAxis.X, false); // Wrist1 around X
            jointAxisConfigs[4] = new AxisConfig("link5", RotationAxis.Y, true);  // Wrist2 around Y, inverted
            jointAxisConfigs[5] = new AxisConfig("link6", RotationAxis.X, false); // Wrist3 around X
        }
        
        /// <summary>
        /// Get angles from target transform for link4,5,6
        /// </summary>
        Vector3 GetTargetTransformAngles()
        {
            if (targetTransform == null) return Vector3.zero;
            
            // Get current rotation
            Vector3 currentRotation = targetTransform.localRotation.eulerAngles;
            
            // Apply initial offset
            Vector3 deltaRotation = currentRotation - targetTransformInitialRotation;
            
            // Normalize angles to -180 to 180
            if (deltaRotation.x > 180f) deltaRotation.x -= 360f;
            if (deltaRotation.y > 180f) deltaRotation.y -= 360f;
            if (deltaRotation.z > 180f) deltaRotation.z -= 360f;
            
            if (debugTargetMapping)
            {
                Debug.Log($"[TransformMotionRecorder] Target Transform: Current={currentRotation}, Initial={targetTransformInitialRotation}, Delta={deltaRotation}");
            }
            
            return deltaRotation;
        }
        
        /// <summary>
        /// Get current joint angles from Transform rotations
        /// </summary>
        public float[] GetCurrentJointAngles()
        {
            // Get target transform angles if enabled
            Vector3 targetAngles = Vector3.zero;
            if (useTargetTransformForEndEffector && targetTransform != null)
            {
                targetAngles = GetTargetTransformAngles();
            }
            for (int i = 0; i < 6; i++)
            {
                // Use target transform for link4,5,6 (indices 3,4,5)
                if (useTargetTransformForEndEffector && i >= 3 && i <= 5 && targetTransform != null)
                {
                    float targetAngle = 0f;
                    
                    switch (i)
                    {
                        case 3: // link4 - X axis
                            targetAngle = targetAngles.x;
                            break;
                        case 4: // link5 - Z axis (inverted)
                            targetAngle = -targetAngles.z;
                            break;
                        case 5: // link6 - Y axis (inverted)
                            targetAngle = -targetAngles.y;
                            break;
                    }
                    
                    currentJointAngles[i] = targetAngle;
                    currentEulerAngles[i] = new Vector3(
                        i == 3 ? targetAngles.x : 0,
                        i == 5 ? targetAngles.y : 0,
                        i == 4 ? targetAngles.z : 0
                    );
                    
                    if (debugLogging || debugTargetMapping)
                    {
                        Debug.Log($"[TransformMotionRecorder] Joint {i+1} ({jointNames[i]}) from Target: {targetAngle:F2}°");
                    }
                }
                else if (jointTransforms[i] != null)
                {
                    // Get local euler angles
                    Vector3 localEuler = jointTransforms[i].localRotation.eulerAngles;
                    currentEulerAngles[i] = localEuler;
                    
                    // Extract angle based on configured axis
                    float angle = 0f;
                    switch (jointAxisConfigs[i].axis)
                    {
                        case RotationAxis.X:
                            angle = localEuler.x;
                            break;
                        case RotationAxis.Y:
                            angle = localEuler.y;
                            break;
                        case RotationAxis.Z:
                            angle = localEuler.z;
                            break;
                    }
                    
                    // Normalize to -180 to 180
                    if (angle > 180f)
                        angle -= 360f;
                    
                    // Apply inversion if needed
                    if (jointAxisConfigs[i].invertAngle)
                        angle = -angle;
                    
                    // Apply offset
                    angle += jointAxisConfigs[i].angleOffset;
                    
                    // Special handling for Link3 (index 2)
                    if (i == 2 && fixLink3Over90)
                    {
                        angle = FixLink3Angle(angle, localEuler);
                    }
                    
                    currentJointAngles[i] = angle;
                    
                    if (debugLogging && Mathf.Abs(angle) > 0.1f)
                    {
                        Debug.Log($"[TransformMotionRecorder] Joint {i+1} ({jointNames[i]}): {angle:F2}° (Raw Euler: {localEuler})");
                    }
                }
                else
                {
                    currentJointAngles[i] = 0f;
                    Debug.LogWarning($"[TransformMotionRecorder] Joint {i+1} transform is null!");
                }
            }
            
            return currentJointAngles;
        }
        
        /// <summary>
        /// Fix Link3 angle when over 90 degrees
        /// </summary>
        float FixLink3Angle(float angle, Vector3 eulerAngles)
        {
            float yRot = eulerAngles.y;
            float zRot = eulerAngles.z;
            
            // Normalize
            if (yRot > 180f) yRot -= 360f;
            if (zRot > 180f) zRot -= 360f;
            
            // Check if we're over 90 degrees (Y,Z near ±180)
            bool isOver90 = (Mathf.Abs(yRot - 180f) < 30f || Mathf.Abs(yRot + 180f) < 30f) &&
                           (Mathf.Abs(zRot - 180f) < 30f || Mathf.Abs(zRot + 180f) < 30f);
            
            if (isOver90 && angle < 90f && angle > 0f)
            {
                float corrected = 180f - angle;
                if (debugLogging)
                {
                    Debug.Log($"[TransformMotionRecorder] Link3 angle corrected: {angle:F2}° → {corrected:F2}° (Y:{yRot:F1}, Z:{zRot:F1})");
                }
                return corrected;
            }
            
            return angle;
        }
        
        /// <summary>
        /// Start recording motion
        /// </summary>
        public void StartRecording()
        {
            if (jointTransforms.Any(t => t == null))
            {
                Debug.LogError("[TransformMotionRecorder] Cannot start: Not all joints found!");
                return;
            }
            
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            recordedWaypointCount = 0;
            isRecording = true;
            
            recordingCoroutine = StartCoroutine(RecordingCoroutine());
            
            Debug.Log("[TransformMotionRecorder] Recording started");
        }
        
        /// <summary>
        /// Stop recording motion
        /// </summary>
        public void StopRecording()
        {
            isRecording = false;
            
            if (recordingCoroutine != null)
            {
                StopCoroutine(recordingCoroutine);
                recordingCoroutine = null;
            }
            
            Debug.Log($"[TransformMotionRecorder] Recording stopped. {recordedWaypointCount} waypoints recorded");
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
            float[] angles = GetCurrentJointAngles();
            
            // Check if angles are valid (not all zeros)
            int nonZeroCount = angles.Count(a => Mathf.Abs(a) > 0.001f);
            if (nonZeroCount == 0)
            {
                Debug.LogWarning("[TransformMotionRecorder] Skipping all-zero waypoint");
                return;
            }
            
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
            recordedWaypointCount++;
            
            if (debugLogging)
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[TransformMotionRecorder] Waypoint {waypoint.Id}: [{angleStr}]");
            }
        }
        
        /// <summary>
        /// Convert to YAML format
        /// </summary>
        public YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? "transform_recorded",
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
                Waypoints = recordedWaypoints
            };
            
            yamlData.Motions.Add(motion);
            
            // Add metadata
            yamlData.Metadata = new Dictionary<string, object>
            {
                ["recorder"] = "TransformMotionRecorder",
                ["total_waypoints"] = recordedWaypointCount,
                ["recording_method"] = "Transform.localRotation",
                ["timestamp"] = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
            
            return yamlData;
        }
        
        /// <summary>
        /// Save recording to file
        /// </summary>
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
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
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
        
        /// <summary>
        /// Manual test
        /// </summary>
        [ContextMenu("Test Capture Current Angles")]
        public void TestCaptureCurrentAngles()
        {
            float[] angles = GetCurrentJointAngles();
            string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
            
            Debug.Log($"[TransformMotionRecorder] Current angles: [{angleStr}]");
            
            for (int i = 0; i < 6; i++)
            {
                if (jointTransforms[i] != null)
                {
                    Debug.Log($"  Joint {i+1} ({jointNames[i]}): Angle={angles[i]:F2}°, Euler={currentEulerAngles[i]}");
                }
            }
        }
    }
}