using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using SmartTeaching.Motion.Yaml;  // For YamlMotionData

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Improved motion recorder with dynamic recording interval adjustment
    /// Allows real-time changes to recording interval without stopping recording
    /// </summary>
    public class ImprovedMotionRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        [Tooltip("Recording interval in seconds (can be changed during recording)")]
        [Range(0.01f, 1f)]
        public float recordingInterval = 0.05f;
        
        [Tooltip("Previous interval value for change detection")]
        [SerializeField, HideInInspector]
        private float previousInterval = 0.05f;
        
        [Header("Recording Rate Display")]
        [SerializeField]
        private float actualRecordingRate = 0f;  // Actual captures per second
        [SerializeField]
        private float targetRecordingRate = 20f;  // Target captures per second (1/interval)
        
        [Header("Recording Options")]
        public bool recordFKCoordinates = true;
        public bool autoAddJointReaders = true;
        
        [Header("Speed Configuration")]
        public MotionSpeedController speedController;
        public bool useCustomSpeed = true;
        [Range(10f, 2000f)]
        public float overrideSpeed = 800f;
        
        [Header("Robot Configuration")]
        public GameObject robotRoot;
        public List<AdvancedJointReader> jointReaders = new List<AdvancedJointReader>(6);
        public List<ArticulationBody> jointBodies = new List<ArticulationBody>(6);
        
        [Header("Recording State")]
        public bool isRecording = false;
        public int recordedWaypointCount = 0;
        public int skippedWaypointCount = 0;
        [SerializeField]
        private float timeSinceLastCapture = 0f;
        [SerializeField]
        private float nextCaptureTime = 0f;
        
        [Header("Link3 Offset Settings")]
        [Tooltip("Add an offset to link3 (Joint 3) angle during recording")]
        public bool forceLink3Offset = true;
        [Tooltip("The offset to add to link3 (in degrees)")]
        [Range(-90f, 90f)]
        public float link3OffsetDegrees = 20f;
        
        [Header("Link6 Override Settings")]
        [Tooltip("Force link6 (Joint 6) to a specific angle during recording")]
        public bool forceLink6Angle = false;
        [Tooltip("The angle to force link6 to (in degrees)")]
        [Range(-180f, 180f)]
        public float link6FixedAngle = 180f;
        
        [Header("Debug")]
        public bool debugLogging = true;
        public float[] currentJointAngles = new float[6];
        
        // Recording data
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private int waypointIdCounter = 0;
        private Coroutine recordingCoroutine;
        private float recordingStartTime;
        private float lastCaptureTime;
        
        // Performance tracking
        private Queue<float> captureTimeHistory = new Queue<float>();
        private const int HISTORY_SIZE = 10;
        
        void Awake()
        {
            InitializeRobot();
            previousInterval = recordingInterval;
            UpdateTargetRate();
        }
        
        void Start()
        {
            Physics.autoSyncTransforms = true;
            StartCoroutine(DelayedSetup());
        }
        
        void OnValidate()
        {
            // Called when values change in Inspector
            if (Application.isPlaying)
            {
                // Update target rate when interval changes
                UpdateTargetRate();
                
                // If recording and interval changed significantly, notify
                if (isRecording && Mathf.Abs(recordingInterval - previousInterval) > 0.001f)
                {
                    Debug.Log($"[ImprovedRecorder] Recording interval changed: {previousInterval:F3}s → {recordingInterval:F3}s");
                    Debug.Log($"[ImprovedRecorder] Target rate: {targetRecordingRate:F1} captures/sec");
                    previousInterval = recordingInterval;
                }
            }
        }
        
        void UpdateTargetRate()
        {
            if (recordingInterval > 0)
            {
                targetRecordingRate = 1f / recordingInterval;
            }
        }
        
        IEnumerator DelayedSetup()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.1f);
            VerifySetup();
        }
        
        void InitializeRobot()
        {
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
                if (robotRoot == null)
                {
                    Debug.LogError("[ImprovedRecorder] Robot root not found!");
                    return;
                }
            }
            
            jointBodies.Clear();
            jointReaders.Clear();
            
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                Transform linkTransform = FindDeepChild(robotRoot.transform, linkName);
                
                if (linkTransform != null)
                {
                    ArticulationBody body = linkTransform.GetComponent<ArticulationBody>();
                    if (body != null)
                    {
                        jointBodies.Add(body);
                        
                        if (autoAddJointReaders)
                        {
                            var reader = linkTransform.GetComponent<AdvancedJointReader>();
                            if (reader == null)
                            {
                                reader = linkTransform.gameObject.AddComponent<AdvancedJointReader>();
                                Debug.Log($"[ImprovedRecorder] Added AdvancedJointReader to {linkName}");
                            }
                            jointReaders.Add(reader);
                        }
                    }
                }
            }
            
            Debug.Log($"[ImprovedRecorder] Initialized with {jointBodies.Count} joints and {jointReaders.Count} readers");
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
        
        void VerifySetup()
        {
            if (jointReaders.Count != 6 || jointBodies.Count != 6)
            {
                Debug.LogWarning($"[ImprovedRecorder] Setup incomplete: {jointReaders.Count} readers, {jointBodies.Count} bodies");
            }
            
            float[] testAngles = GetCurrentJointAngles();
            string angleStr = string.Join(", ", testAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[ImprovedRecorder] Setup verified. Initial angles: [{angleStr}]");
        }
        
        public float[] GetCurrentJointAngles()
        {
            float[] angles = new float[6];
            
            if (jointReaders.Count == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (jointReaders[i] != null)
                    {
                        angles[i] = jointReaders[i].GetJointAngle();
                        
                        // Joint 1 Y-axis inversion
                        if (i == 0)
                        {
                            angles[i] = -angles[i];
                        }
                        // Joint 3 offset
                        else if (i == 2 && forceLink3Offset)
                        {
                            angles[i] += link3OffsetDegrees;
                        }
                        // Joint 5 Y-axis inversion
                        else if (i == 4)
                        {
                            angles[i] = -angles[i];
                        }
                        // Joint 6 fixed angle
                        else if (i == 5 && forceLink6Angle)
                        {
                            angles[i] = link6FixedAngle;
                        }
                    }
                }
            }
            else if (jointBodies.Count == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (jointBodies[i] != null)
                    {
                        angles[i] = GetJointAngleDirect(jointBodies[i]);
                        
                        // Apply same transformations as above
                        if (i == 0)
                        {
                            angles[i] = -angles[i];
                        }
                        else if (i == 2 && forceLink3Offset)
                        {
                            angles[i] += link3OffsetDegrees;
                        }
                        else if (i == 4)
                        {
                            angles[i] = -angles[i];
                        }
                        else if (i == 5 && forceLink6Angle)
                        {
                            angles[i] = link6FixedAngle;
                        }
                    }
                }
            }
            
            currentJointAngles = angles;
            return angles;
        }
        
        float GetJointAngleDirect(ArticulationBody joint)
        {
            if (joint == null) return 0f;
            
            List<float> positions = new List<float>();
            joint.GetJointPositions(positions);
            
            if (positions.Count > 0)
            {
                float angle = positions[0] * Mathf.Rad2Deg;
                if (!float.IsNaN(angle) && !float.IsInfinity(angle))
                {
                    return angle;
                }
            }
            
            return joint.xDrive.target;
        }
        
        public void StartRecording()
        {
            if (jointBodies.Count != 6)
            {
                Debug.LogError("[ImprovedRecorder] Cannot start: Not all joints initialized!");
                return;
            }
            
            // Clear previous data
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            recordedWaypointCount = 0;
            skippedWaypointCount = 0;
            captureTimeHistory.Clear();
            
            // Initialize timing
            recordingStartTime = Time.time;
            lastCaptureTime = Time.time;
            nextCaptureTime = Time.time + recordingInterval;
            timeSinceLastCapture = 0f;
            
            // Update rates
            UpdateTargetRate();
            actualRecordingRate = 0f;
            
            // Force physics sync
            Physics.SyncTransforms();
            
            // Start recording
            isRecording = true;
            recordingCoroutine = StartCoroutine(ImprovedRecordingCoroutine());
            
            Debug.Log($"[ImprovedRecorder] Recording started with interval {recordingInterval:F3}s ({targetRecordingRate:F1} captures/sec)");
        }
        
        public void StopRecording()
        {
            isRecording = false;
            
            if (recordingCoroutine != null)
            {
                StopCoroutine(recordingCoroutine);
                recordingCoroutine = null;
            }
            
            // Calculate final statistics
            float totalTime = Time.time - recordingStartTime;
            float avgRate = recordedWaypointCount / Mathf.Max(0.001f, totalTime);
            
            Debug.Log($"[ImprovedRecorder] Recording stopped:");
            Debug.Log($"  Duration: {totalTime:F1}s");
            Debug.Log($"  Waypoints: {recordedWaypointCount} recorded, {skippedWaypointCount} skipped");
            Debug.Log($"  Average rate: {avgRate:F1} captures/sec (target was {targetRecordingRate:F1})");
        }
        
        IEnumerator ImprovedRecordingCoroutine()
        {
            while (isRecording)
            {
                float currentTime = Time.time;
                
                // Calculate time since last capture
                timeSinceLastCapture = currentTime - lastCaptureTime;
                
                // Check if it's time to capture based on current interval
                if (timeSinceLastCapture >= recordingInterval)
                {
                    // Capture waypoint
                    CaptureWaypoint();
                    
                    // Update timing
                    lastCaptureTime = currentTime;
                    nextCaptureTime = currentTime + recordingInterval;
                    
                    // Track performance
                    UpdateCaptureRate();
                }
                
                // Use smaller yield interval for more responsive interval changes
                // This allows the coroutine to check the interval value more frequently
                yield return new WaitForSeconds(Mathf.Min(0.01f, recordingInterval * 0.1f));
            }
        }
        
        void UpdateCaptureRate()
        {
            float currentTime = Time.time;
            captureTimeHistory.Enqueue(currentTime);
            
            // Keep only recent history
            while (captureTimeHistory.Count > HISTORY_SIZE)
            {
                captureTimeHistory.Dequeue();
            }
            
            // Calculate actual rate from history
            if (captureTimeHistory.Count >= 2)
            {
                float[] times = captureTimeHistory.ToArray();
                float timeSpan = times[times.Length - 1] - times[0];
                if (timeSpan > 0)
                {
                    actualRecordingRate = (times.Length - 1) / timeSpan;
                }
            }
        }
        
        void CaptureWaypoint()
        {
            Physics.SyncTransforms();
            
            float[] angles = GetCurrentJointAngles();
            
            // Validate angles
            int zeroCount = 0;
            for (int i = 0; i < 6; i++)
            {
                if (Mathf.Abs(angles[i]) < 0.001f)
                {
                    zeroCount++;
                }
            }
            
            // Skip if too many zeros
            if (zeroCount >= 4)
            {
                skippedWaypointCount++;
                if (debugLogging)
                {
                    Debug.LogWarning($"[ImprovedRecorder] Skipped waypoint with {zeroCount} zero joints");
                }
                return;
            }
            
            // Create waypoint
            float speed = useCustomSpeed && speedController != null ? 
                          speedController.waypointSpeed : 
                          (useCustomSpeed ? overrideSpeed : 40.0f);
            
            float blendRadius = speedController != null ?
                               speedController.GetBlendRadiusForSpeed(speed) : 10.0f;
            
            var waypoint = new Waypoint
            {
                Id = waypointIdCounter++,
                Type = "joint",
                Speed = speed,
                BlendRadius = blendRadius
            };
            
            waypoint.SetJointAngles(angles);
            recordedWaypoints.Add(waypoint);
            recordedWaypointCount++;
            
            if (debugLogging && recordedWaypointCount % 10 == 0)  // Log every 10th waypoint to reduce spam
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[ImprovedRecorder] Waypoint {waypoint.Id}: [{angleStr}] | Rate: {actualRecordingRate:F1}/{targetRecordingRate:F1} cap/s");
            }
        }
        
        public YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            // Filter out any remaining zero waypoints
            var validWaypoints = recordedWaypoints.Where(w => 
            {
                if (w.JointAngles == null) return false;
                int zeros = w.JointAngles.Count(a => Mathf.Abs(a) < 0.001f);
                return zeros < 4;
            }).ToList();
            
            // Re-index waypoints
            for (int i = 0; i < validWaypoints.Count; i++)
            {
                validWaypoints[i].Id = i;
            }
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? "improved_recorded",
                MotionType = "joint_path",
                ExecutionMode = "j_add",
                CoordinateFrame = "robot_base_frame",
                Parameters = new MotionParameters
                {
                    JointSpeedDegS = useCustomSpeed && speedController != null ? 
                                    speedController.defaultJointSpeed : 
                                    (useCustomSpeed ? overrideSpeed * 0.5f : 20.0f),
                    JointAccelDegS2 = useCustomSpeed && speedController != null ? 
                                     speedController.jointAcceleration : 
                                     (useCustomSpeed ? overrideSpeed * 2f : 40.0f),
                    BlendOption = "RADIUS",
                    BlendType = "INTENDED"
                },
                Waypoints = validWaypoints
            };
            
            // Adjust last waypoint for smooth stop
            if (motion.Waypoints.Count > 0)
            {
                float finalSpeed = speedController != null ? 
                                  speedController.finalWaypointSpeed : 10.0f;
                motion.Waypoints[motion.Waypoints.Count - 1].Speed = finalSpeed;
                motion.Waypoints[motion.Waypoints.Count - 1].BlendRadius = 0.0f;
                
                if (motion.Waypoints.Count > 1)
                {
                    float penultimateSpeed = speedController != null ?
                                            speedController.penultimateWaypointSpeed : 15.0f;
                    motion.Waypoints[motion.Waypoints.Count - 2].Speed = penultimateSpeed;
                }
            }
            
            yamlData.Motions.Add(motion);
            
            // Add metadata including recording interval info
            yamlData.Metadata = new Dictionary<string, object>
            {
                ["recorder"] = "ImprovedMotionRecorder",
                ["recording_interval"] = $"{recordingInterval:F3}s",
                ["target_rate"] = $"{targetRecordingRate:F1} captures/sec",
                ["actual_rate"] = $"{actualRecordingRate:F1} captures/sec",
                ["total_captured"] = recordedWaypointCount,
                ["skipped"] = skippedWaypointCount,
                ["final_count"] = validWaypoints.Count,
                ["link3_offset_applied"] = forceLink3Offset ? $"+{link3OffsetDegrees}°" : "none",
                ["link6_override"] = forceLink6Angle ? $"{link6FixedAngle}°" : "none",
                ["timestamp"] = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
            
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
        
        [ContextMenu("Test Capture Waypoint")]
        public void TestCaptureWaypoint()
        {
            Physics.SyncTransforms();
            
            float[] angles = GetCurrentJointAngles();
            string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
            
            int zeroCount = angles.Count(a => Mathf.Abs(a) < 0.001f);
            
            Debug.Log($"[ImprovedRecorder] Test Capture:");
            Debug.Log($"  Interval: {recordingInterval:F3}s ({targetRecordingRate:F1} captures/sec)");
            Debug.Log($"  Angles: [{angleStr}]");
            Debug.Log($"  Zero count: {zeroCount}/6");
            Debug.Log($"  Would capture: {zeroCount < 4}");
        }
        
        [ContextMenu("Show Recording Statistics")]
        public void ShowRecordingStatistics()
        {
            Debug.Log("=== Recording Statistics ===");
            Debug.Log($"Recording Interval: {recordingInterval:F3} seconds");
            Debug.Log($"Target Rate: {targetRecordingRate:F1} captures/second");
            Debug.Log($"Actual Rate: {actualRecordingRate:F1} captures/second");
            Debug.Log($"Recording: {(isRecording ? "ACTIVE" : "STOPPED")}");
            Debug.Log($"Captured: {recordedWaypointCount} waypoints");
            Debug.Log($"Skipped: {skippedWaypointCount} waypoints");
            Debug.Log($"Time to next: {(nextCaptureTime - Time.time):F3}s");
            Debug.Log("============================");
        }
    }
}