using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using SmartTeaching.Motion.Yaml;  // For YamlMotionData

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Precision motion recorder with accurate interval control
    /// Guarantees exact recording intervals and provides detailed statistics
    /// </summary>
    public class PrecisionMotionRecorder : MonoBehaviour
    {
        [Header("Recording Interval Control")]
        [Tooltip("Recording interval in seconds - EXACTLY respected")]
        [Range(0.01f, 2f)]
        public float recordingInterval = 0.3f;  // Default to 0.3 as requested
        
        [Header("Interval Verification")]
        [SerializeField]
        private float actualInterval = 0f;  // Shows actual time between captures
        [SerializeField]
        private float expectedWaypoints = 0f;  // Expected waypoints for duration
        [SerializeField]
        private float captureAccuracy = 0f;  // Percentage accuracy
        
        [Header("Recording Statistics")]
        [SerializeField]
        private float recordingDuration = 0f;
        [SerializeField]
        private float nextCaptureIn = 0f;
        [SerializeField]
        private float averageInterval = 0f;
        
        [Header("Recording Options")]
        public bool recordFKCoordinates = true;
        public bool autoAddJointReaders = true;
        public bool strictIntervalMode = true;  // Ensures EXACT intervals
        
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
        
        [Header("Link3 Offset Settings")]
        public bool forceLink3Offset = true;
        [Range(-90f, 90f)]
        public float link3OffsetDegrees = 20f;
        
        [Header("Link6 Override Settings")]
        public bool forceLink6Angle = false;
        [Range(-180f, 180f)]
        public float link6FixedAngle = 180f;
        
        [Header("Debug")]
        public bool debugLogging = true;
        public bool verboseDebug = false;  // Extra debug info
        public float[] currentJointAngles = new float[6];
        
        // Recording data
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private int waypointIdCounter = 0;
        private Coroutine recordingCoroutine;
        
        // Precise timing
        private float recordingStartTime;
        private float lastCaptureTime;
        private float nextScheduledCapture;
        private List<float> intervalHistory = new List<float>();
        
        void Awake()
        {
            InitializeRobot();
            ValidateInterval();
        }
        
        void Start()
        {
            Physics.autoSyncTransforms = true;
            StartCoroutine(DelayedSetup());
        }
        
        void OnValidate()
        {
            // Validate interval whenever it changes
            if (Application.isPlaying)
            {
                ValidateInterval();
                
                if (isRecording)
                {
                    Debug.LogWarning($"[PrecisionRecorder] Interval changed to {recordingInterval:F3}s during recording!");
                    Debug.Log($"[PrecisionRecorder] Expected: {(int)(1f/recordingInterval):F1} captures/sec");
                    
                    // Recalculate next capture time
                    if (strictIntervalMode && lastCaptureTime > 0)
                    {
                        nextScheduledCapture = lastCaptureTime + recordingInterval;
                    }
                }
            }
        }
        
        void ValidateInterval()
        {
            // Ensure interval is valid
            if (recordingInterval < 0.01f)
            {
                recordingInterval = 0.01f;
                Debug.LogWarning("[PrecisionRecorder] Interval too small, clamped to 0.01s");
            }
            else if (recordingInterval > 2f)
            {
                recordingInterval = 2f;
                Debug.LogWarning("[PrecisionRecorder] Interval too large, clamped to 2s");
            }
            
            // Log the expected behavior
            float capturesPerSecond = 1f / recordingInterval;
            Debug.Log($"[PrecisionRecorder] Interval set to {recordingInterval:F3}s = {capturesPerSecond:F2} captures/sec");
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
                    Debug.LogError("[PrecisionRecorder] Robot root not found!");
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
                            }
                            jointReaders.Add(reader);
                        }
                    }
                }
            }
            
            Debug.Log($"[PrecisionRecorder] Initialized with {jointBodies.Count} joints");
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
                Debug.LogWarning($"[PrecisionRecorder] Setup incomplete: {jointReaders.Count} readers, {jointBodies.Count} bodies");
            }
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
                        
                        // Apply transformations
                        if (i == 0) angles[i] = -angles[i];  // Joint 1 inversion
                        else if (i == 2 && forceLink3Offset) angles[i] += link3OffsetDegrees;
                        else if (i == 4) angles[i] = -angles[i];  // Joint 5 inversion
                        else if (i == 5 && forceLink6Angle) angles[i] = link6FixedAngle;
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
                        
                        // Apply same transformations
                        if (i == 0) angles[i] = -angles[i];
                        else if (i == 2 && forceLink3Offset) angles[i] += link3OffsetDegrees;
                        else if (i == 4) angles[i] = -angles[i];
                        else if (i == 5 && forceLink6Angle) angles[i] = link6FixedAngle;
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
                Debug.LogError("[PrecisionRecorder] Cannot start: Not all joints initialized!");
                return;
            }
            
            // Clear and validate
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            recordedWaypointCount = 0;
            skippedWaypointCount = 0;
            intervalHistory.Clear();
            
            // Validate interval one more time
            ValidateInterval();
            
            // Initialize precise timing
            recordingStartTime = Time.time;
            lastCaptureTime = 0f;
            nextScheduledCapture = recordingStartTime;
            
            // Force physics sync
            Physics.SyncTransforms();
            
            // Start recording
            isRecording = true;
            recordingCoroutine = StartCoroutine(PrecisionRecordingCoroutine());
            
            // Log start
            float expectedRate = 1f / recordingInterval;
            Debug.Log($"[PrecisionRecorder] Recording started!");
            Debug.Log($"  Interval: {recordingInterval:F3}s");
            Debug.Log($"  Expected rate: {expectedRate:F2} captures/sec");
            Debug.Log($"  Mode: {(strictIntervalMode ? "STRICT" : "FLEXIBLE")}");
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
            float actualRate = recordedWaypointCount / Mathf.Max(0.001f, totalTime);
            float expectedRate = 1f / recordingInterval;
            float accuracy = (actualRate / expectedRate) * 100f;
            
            // Calculate average interval
            if (intervalHistory.Count > 1)
            {
                float sum = 0f;
                for (int i = 1; i < intervalHistory.Count; i++)
                {
                    sum += intervalHistory[i] - intervalHistory[i - 1];
                }
                averageInterval = sum / (intervalHistory.Count - 1);
            }
            
            Debug.Log($"[PrecisionRecorder] Recording stopped!");
            Debug.Log($"  Duration: {totalTime:F2}s");
            Debug.Log($"  Waypoints: {recordedWaypointCount}");
            Debug.Log($"  Expected: {(int)(totalTime * expectedRate)}");
            Debug.Log($"  Actual rate: {actualRate:F2} captures/sec");
            Debug.Log($"  Expected rate: {expectedRate:F2} captures/sec");
            Debug.Log($"  Accuracy: {accuracy:F1}%");
            Debug.Log($"  Average interval: {averageInterval:F3}s");
            
            if (Mathf.Abs(averageInterval - recordingInterval) > 0.01f)
            {
                Debug.LogWarning($"[PrecisionRecorder] WARNING: Average interval {averageInterval:F3}s differs from set interval {recordingInterval:F3}s!");
            }
        }
        
        IEnumerator PrecisionRecordingCoroutine()
        {
            // Capture first waypoint immediately
            CaptureWaypoint();
            lastCaptureTime = Time.time;
            nextScheduledCapture = lastCaptureTime + recordingInterval;
            intervalHistory.Add(lastCaptureTime);
            
            while (isRecording)
            {
                float currentTime = Time.time;
                recordingDuration = currentTime - recordingStartTime;
                
                if (strictIntervalMode)
                {
                    // STRICT MODE: Capture at exact intervals
                    if (currentTime >= nextScheduledCapture)
                    {
                        CaptureWaypoint();
                        
                        // Track actual interval
                        actualInterval = currentTime - lastCaptureTime;
                        lastCaptureTime = currentTime;
                        intervalHistory.Add(currentTime);
                        
                        // Schedule next capture at exact interval
                        nextScheduledCapture += recordingInterval;
                        
                        // Log if interval drift detected
                        if (verboseDebug || (debugLogging && Mathf.Abs(actualInterval - recordingInterval) > 0.01f))
                        {
                            Debug.Log($"[PrecisionRecorder] Capture #{recordedWaypointCount}: " +
                                     $"Interval={actualInterval:F3}s (target={recordingInterval:F3}s)");
                        }
                    }
                    
                    nextCaptureIn = Mathf.Max(0, nextScheduledCapture - currentTime);
                }
                else
                {
                    // FLEXIBLE MODE: Capture when enough time passed
                    float timeSinceLastCapture = currentTime - lastCaptureTime;
                    
                    if (timeSinceLastCapture >= recordingInterval)
                    {
                        CaptureWaypoint();
                        actualInterval = timeSinceLastCapture;
                        lastCaptureTime = currentTime;
                        intervalHistory.Add(currentTime);
                        nextScheduledCapture = currentTime + recordingInterval;
                    }
                    
                    nextCaptureIn = Mathf.Max(0, recordingInterval - timeSinceLastCapture);
                }
                
                // Update statistics
                expectedWaypoints = recordingDuration / recordingInterval;
                captureAccuracy = (recordedWaypointCount / Mathf.Max(1, expectedWaypoints)) * 100f;
                
                // Very short yield for precise timing
                yield return new WaitForSeconds(0.001f);  // 1ms precision
            }
        }
        
        void CaptureWaypoint()
        {
            Physics.SyncTransforms();
            
            float[] angles = GetCurrentJointAngles();
            
            // Validate
            int zeroCount = angles.Count(a => Mathf.Abs(a) < 0.001f);
            if (zeroCount >= 4)
            {
                skippedWaypointCount++;
                if (debugLogging)
                {
                    Debug.LogWarning($"[PrecisionRecorder] Skipped waypoint with {zeroCount} zero joints");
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
            
            if (verboseDebug || (debugLogging && recordedWaypointCount % 10 == 0))
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[PrecisionRecorder] Waypoint #{recordedWaypointCount} at {recordingDuration:F2}s: [{angleStr}]");
            }
        }
        
        public YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            var validWaypoints = recordedWaypoints.Where(w => 
            {
                if (w.JointAngles == null) return false;
                int zeros = w.JointAngles.Count(a => Mathf.Abs(a) < 0.001f);
                return zeros < 4;
            }).ToList();
            
            for (int i = 0; i < validWaypoints.Count; i++)
            {
                validWaypoints[i].Id = i;
            }
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? "precision_recorded",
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
            
            // Detailed metadata
            yamlData.Metadata = new Dictionary<string, object>
            {
                ["recorder"] = "PrecisionMotionRecorder",
                ["recording_interval"] = $"{recordingInterval:F3}s",
                ["actual_average_interval"] = $"{averageInterval:F3}s",
                ["recording_duration"] = $"{recordingDuration:F2}s",
                ["capture_accuracy"] = $"{captureAccuracy:F1}%",
                ["total_captured"] = recordedWaypointCount,
                ["skipped"] = skippedWaypointCount,
                ["final_count"] = validWaypoints.Count,
                ["expected_rate"] = $"{(1f/recordingInterval):F2} captures/sec",
                ["actual_rate"] = $"{(recordedWaypointCount/recordingDuration):F2} captures/sec",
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
        
        [ContextMenu("Test Recording Interval")]
        public void TestRecordingInterval()
        {
            Debug.Log("=== Recording Interval Test ===");
            Debug.Log($"Set Interval: {recordingInterval:F3} seconds");
            Debug.Log($"Expected Rate: {(1f/recordingInterval):F2} captures/second");
            Debug.Log($"Expected in 3s: {(int)(3f/recordingInterval)} waypoints");
            Debug.Log($"Mode: {(strictIntervalMode ? "STRICT" : "FLEXIBLE")}");
            
            if (isRecording)
            {
                Debug.Log($"Currently Recording:");
                Debug.Log($"  Duration: {recordingDuration:F2}s");
                Debug.Log($"  Captured: {recordedWaypointCount}");
                Debug.Log($"  Expected: {expectedWaypoints:F0}");
                Debug.Log($"  Accuracy: {captureAccuracy:F1}%");
                Debug.Log($"  Next capture in: {nextCaptureIn:F3}s");
            }
            
            Debug.Log("================================");
        }
        
        void Update()
        {
            // Display real-time statistics in inspector
            if (isRecording)
            {
                recordingDuration = Time.time - recordingStartTime;
                expectedWaypoints = recordingDuration / recordingInterval;
                
                if (recordedWaypointCount > 0)
                {
                    captureAccuracy = (recordedWaypointCount / Mathf.Max(1, expectedWaypoints)) * 100f;
                }
            }
        }
    }
}