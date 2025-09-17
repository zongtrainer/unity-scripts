using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using SmartTeaching.Motion.Yaml;  // For YamlMotionData

namespace SmartTeaching.Motion.Yaml.Recording
{
    /// <summary>
    /// Ultimate motion recorder that guarantees no zero waypoints
    /// Uses AdvancedJointReader components for reliable joint position reading
    /// </summary>
    public class UltimateMotionRecorder : MonoBehaviour
    {
        [Header("Recording Settings")]
        public float recordingInterval = 0.5f;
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
        
        [Header("Link3 Offset Settings")]
        [Tooltip("Add an offset to link3 (Joint 3) angle during recording")]
        public bool forceLink3Offset = true;
        [Tooltip("The offset to add to link3 (in degrees)")]
        [Range(-90f, 90f)]
        public float link3OffsetDegrees = 20f;
        
        [Header("Link6 Override Settings")]
        [Tooltip("Force link6 (Joint 6) to a specific angle during recording")]
        public bool forceLink6Angle = false;  // Changed to false to allow TargetTransform control
        [Tooltip("The angle to force link6 to (in degrees)")]
        [Range(-180f, 180f)]
        public float link6FixedAngle = 180f;
        
        [Header("Debug")]
        public bool debugLogging = true;
        public float[] currentJointAngles = new float[6];
        
        private List<Waypoint> recordedWaypoints = new List<Waypoint>();
        private int waypointIdCounter = 0;
        private Coroutine recordingCoroutine;
        
        void Awake()
        {
            InitializeRobot();
        }
        
        void Start()
        {
            // Ensure physics is ready
            Physics.autoSyncTransforms = true;
            StartCoroutine(DelayedSetup());
        }
        
        IEnumerator DelayedSetup()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.1f);
            
            // Verify all components are ready
            VerifySetup();
        }
        
        void InitializeRobot()
        {
            // Find robot root
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
                if (robotRoot == null)
                {
                    Debug.LogError("[UltimateMotionRecorder] Robot root not found!");
                    return;
                }
            }
            
            // Find joint bodies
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
                        
                        // Add or get AdvancedJointReader
                        if (autoAddJointReaders)
                        {
                            var reader = linkTransform.GetComponent<AdvancedJointReader>();
                            if (reader == null)
                            {
                                reader = linkTransform.gameObject.AddComponent<AdvancedJointReader>();
                                Debug.Log($"[UltimateMotionRecorder] Added AdvancedJointReader to {linkName}");
                            }
                            jointReaders.Add(reader);
                        }
                    }
                    else
                    {
                        Debug.LogError($"[UltimateMotionRecorder] {linkName} has no ArticulationBody!");
                    }
                }
                else
                {
                    Debug.LogError($"[UltimateMotionRecorder] Could not find {linkName}!");
                }
            }
            
            Debug.Log($"[UltimateMotionRecorder] Initialized with {jointBodies.Count} joints and {jointReaders.Count} readers");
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
                Debug.LogWarning($"[UltimateMotionRecorder] Setup incomplete: {jointReaders.Count} readers, {jointBodies.Count} bodies");
            }
            
            // Test read all joints
            float[] testAngles = GetCurrentJointAngles();
            string angleStr = string.Join(", ", testAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[UltimateMotionRecorder] Setup verified. Initial angles: [{angleStr}]");
        }
        
        /// <summary>
        /// Get current joint angles using AdvancedJointReaders
        /// </summary>
        public float[] GetCurrentJointAngles()
        {
            float[] angles = new float[6];
            
            // Debug logging
            if (debugLogging)
            {
                Debug.Log($"[UltimateMotionRecorder] GetCurrentJointAngles - Readers: {jointReaders.Count}, Bodies: {jointBodies.Count}");
            }
            
            // Method 1: Use AdvancedJointReaders if available
            if (jointReaders.Count == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (jointReaders[i] != null)
                    {
                        float rawAngle = jointReaders[i].GetJointAngle();
                        angles[i] = rawAngle;
                        
                        // Debug each joint reading
                        if (debugLogging && i == 2) // Focus on Link3
                        {
                            Debug.Log($"[UltimateMotionRecorder] Joint {i+1} (Link{i+1}) raw angle from reader: {rawAngle:F2}°");
                        }
                        
                        // Joint 1 (index 0) Y축 반전 처리 (like Joint 5)
                        if (i == 0)
                        {
                            angles[i] = -angles[i];  // Joint 1 Y축 반전
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 1 Y-axis inverted: {angles[i]:F2}°");
                            }
                        }
                        // Joint 3 (index 2) 처리 - 로테이션 보정 후 오프셋 적용
                        else if (i == 2)
                        {
                            // 먼저 원본 값 저장
                            float originalAngle = angles[i];
                            
                            // Y,Z 로테이션 기반 보정 (에러 처리 포함)
                            try
                            {
                                if (jointBodies != null && jointBodies.Count > i && jointBodies[i] != null)
                                {
                                    angles[i] = FixLink3AngleUsingRotation(angles[i], i);
                                    
                                    if (debugLogging && Mathf.Abs(angles[i] - originalAngle) > 0.1f)
                                    {
                                        Debug.Log($"[UltimateMotionRecorder] Link3 rotation fix: {originalAngle:F2}° → {angles[i]:F2}°");
                                    }
                                }
                            }
                            catch (System.Exception e)
                            {
                                Debug.LogError($"[UltimateMotionRecorder] Link3 rotation fix error: {e.Message}");
                                angles[i] = originalAngle; // 에러 시 원본 값 사용
                            }
                            
                            // 오프셋 적용 (로테이션 보정 후)
                            if (forceLink3Offset)
                            {
                                angles[i] += link3OffsetDegrees;
                                if (debugLogging)
                                {
                                    Debug.Log($"[UltimateMotionRecorder] Joint 3 offset applied: +{link3OffsetDegrees:F2}° (final: {angles[i]:F2}°)");
                                }
                            }
                        }
                        // Joint 5 (index 4) Y축 반전 처리
                        else if (i == 4)
                        {
                            angles[i] = -angles[i];  // Joint 5 Y축 반전
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 5 Y-axis inverted: {angles[i]:F2}°");
                            }
                        }
                        // Joint 6 (index 5) 고정 각도 적용
                        else if (i == 5 && forceLink6Angle)
                        {
                            angles[i] = link6FixedAngle;
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 6 forced to fixed angle: {link6FixedAngle:F2}°");
                            }
                        }
                    }
                }
            }
            // Method 2: Direct ArticulationBody reading
            else if (jointBodies.Count == 6)
            {
                if (debugLogging)
                {
                    Debug.LogWarning("[UltimateMotionRecorder] Using fallback Method 2 - Direct ArticulationBody reading");
                }
                
                for (int i = 0; i < 6; i++)
                {
                    if (jointBodies[i] != null)
                    {
                        float rawAngle = GetJointAngleDirect(jointBodies[i]);
                        angles[i] = rawAngle;
                        
                        // Debug each joint reading
                        if (debugLogging && i == 2) // Focus on Link3
                        {
                            Debug.Log($"[UltimateMotionRecorder] Joint {i+1} (Link{i+1}) raw angle from direct: {rawAngle:F2}°");
                        }
                        
                        // Joint 1 (index 0) Y축 반전 처리 (like Joint 5)
                        if (i == 0)
                        {
                            angles[i] = -angles[i];  // Joint 1 Y축 반전
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 1 Y-axis inverted: {angles[i]:F2}°");
                            }
                        }
                        // Joint 3 (index 2) 처리 - 로테이션 보정 후 오프셋 적용
                        else if (i == 2)
                        {
                            // 먼저 원본 값 저장
                            float originalAngle = angles[i];
                            
                            // Y,Z 로테이션 기반 보정 (에러 처리 포함)
                            try
                            {
                                if (jointBodies != null && jointBodies.Count > i && jointBodies[i] != null)
                                {
                                    angles[i] = FixLink3AngleUsingRotation(angles[i], i);
                                    
                                    if (debugLogging && Mathf.Abs(angles[i] - originalAngle) > 0.1f)
                                    {
                                        Debug.Log($"[UltimateMotionRecorder] Link3 rotation fix: {originalAngle:F2}° → {angles[i]:F2}°");
                                    }
                                }
                            }
                            catch (System.Exception e)
                            {
                                Debug.LogError($"[UltimateMotionRecorder] Link3 rotation fix error: {e.Message}");
                                angles[i] = originalAngle; // 에러 시 원본 값 사용
                            }
                            
                            // 오프셋 적용 (로테이션 보정 후)
                            if (forceLink3Offset)
                            {
                                angles[i] += link3OffsetDegrees;
                                if (debugLogging)
                                {
                                    Debug.Log($"[UltimateMotionRecorder] Joint 3 offset applied: +{link3OffsetDegrees:F2}° (final: {angles[i]:F2}°)");
                                }
                            }
                        }
                        // Joint 5 (index 4) Y축 반전 처리
                        else if (i == 4)
                        {
                            angles[i] = -angles[i];  // Joint 5 Y축 반전
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 5 Y-axis inverted: {angles[i]:F2}°");
                            }
                        }
                        // Joint 6 (index 5) 고정 각도 적용
                        else if (i == 5 && forceLink6Angle)
                        {
                            angles[i] = link6FixedAngle;
                            if (debugLogging)
                            {
                                Debug.Log($"[UltimateMotionRecorder] Joint 6 forced to fixed angle: {link6FixedAngle:F2}°");
                            }
                        }
                    }
                }
            }
            
            else
            {
                Debug.LogError($"[UltimateMotionRecorder] CRITICAL: No valid joint reading method! Readers: {jointReaders.Count}, Bodies: {jointBodies.Count}");
            }
            
            // Final validation
            int zeroCount = 0;
            for (int i = 0; i < 6; i++)
            {
                if (Mathf.Abs(angles[i]) < 0.001f)
                    zeroCount++;
            }
            
            if (zeroCount == 6)
            {
                Debug.LogError("[UltimateMotionRecorder] WARNING: All joints reading as zero! Attempting emergency fallback...");
                
                // Emergency fallback - try to read from transforms directly
                for (int i = 0; i < 6 && i < jointBodies.Count; i++)
                {
                    if (jointBodies[i] != null && jointBodies[i].transform != null)
                    {
                        Vector3 localEuler = jointBodies[i].transform.localRotation.eulerAngles;
                        // Use X axis for most joints
                        angles[i] = localEuler.x > 180f ? localEuler.x - 360f : localEuler.x;
                        
                        if (debugLogging)
                        {
                            Debug.Log($"[UltimateMotionRecorder] Emergency fallback - Joint {i+1} transform angle: {angles[i]:F2}°");
                        }
                    }
                }
            }
            
            // Update display
            currentJointAngles = angles;
            
            if (debugLogging && zeroCount < 6)
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[UltimateMotionRecorder] Final angles: [{angleStr}]");
            }
            
            return angles;
        }
        
        /// <summary>
        /// Get joint angle directly from ArticulationBody
        /// </summary>
        float GetJointAngleDirect(ArticulationBody joint)
        {
            if (joint == null) return 0f;
            
            // Force physics sync before reading
            Physics.SyncTransforms();
            
            // Use GetJointPositions API
            List<float> positions = new List<float>();
            joint.GetJointPositions(positions);
            
            if (positions.Count > 0)
            {
                float angle = positions[0] * Mathf.Rad2Deg;
                if (!float.IsNaN(angle) && !float.IsInfinity(angle))
                {
                    if (debugLogging && Mathf.Abs(angle) > 0.001f)
                    {
                        Debug.Log($"[UltimateMotionRecorder] GetJointAngleDirect success: {angle:F2}° from {joint.name}");
                    }
                    return angle;
                }
            }
            
            // Fallback to xDrive.target
            float driveTarget = joint.xDrive.target;
            if (debugLogging)
            {
                Debug.LogWarning($"[UltimateMotionRecorder] GetJointAngleDirect fallback to xDrive.target: {driveTarget:F2}° from {joint.name}");
            }
            return driveTarget;
        }
        
        /// <summary>
        /// Start recording motion
        /// </summary>
        public void StartRecording()
        {
            if (jointBodies.Count != 6)
            {
                Debug.LogError("[UltimateMotionRecorder] Cannot start: Not all joints initialized!");
                return;
            }
            
            // Clear previous data
            recordedWaypoints.Clear();
            waypointIdCounter = 0;
            recordedWaypointCount = 0;
            skippedWaypointCount = 0;
            
            // Force physics sync
            Physics.SyncTransforms();
            
            // Start recording
            isRecording = true;
            recordingCoroutine = StartCoroutine(RecordingCoroutine());
            
            Debug.Log("[UltimateMotionRecorder] Recording started");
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
            
            Debug.Log($"[UltimateMotionRecorder] Recording stopped. {recordedWaypointCount} waypoints recorded, {skippedWaypointCount} skipped");
        }
        
        IEnumerator RecordingCoroutine()
        {
            float lastCaptureTime = Time.time;
            
            while (isRecording)
            {
                float currentTime = Time.time;
                float timeSinceLastCapture = currentTime - lastCaptureTime;
                
                // Check if it's time to capture based on current interval value
                if (timeSinceLastCapture >= recordingInterval)
                {
                    CaptureWaypoint();
                    lastCaptureTime = currentTime;
                    
                    // Log interval change if debugging
                    if (debugLogging && recordedWaypointCount % 20 == 0)
                    {
                        Debug.Log($"[UltimateMotionRecorder] Recording at interval: {recordingInterval:F3}s");
                    }
                }
                
                // Use smaller yield for more responsive interval changes
                // This allows checking the interval value more frequently
                yield return new WaitForSeconds(Mathf.Min(0.01f, recordingInterval * 0.2f));
            }
        }
        
        void CaptureWaypoint()
        {
            // Force physics sync before reading
            Physics.SyncTransforms();
            
            // Get current angles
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
            
            // Decision: Skip if too many zeros
            if (zeroCount >= 4)
            {
                skippedWaypointCount++;
                if (debugLogging)
                {
                    Debug.LogWarning($"[UltimateMotionRecorder] Skipped waypoint with {zeroCount} zero joints");
                }
                return;
            }
            
            // Create waypoint
            // Get speed from controller or use override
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
            
            if (debugLogging)
            {
                string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
                Debug.Log($"[UltimateMotionRecorder] Waypoint {waypoint.Id}: [{angleStr}]");
            }
        }
        
        /// <summary>
        /// Convert recorded data to YAML format
        /// </summary>
        public YamlMotionData ConvertToYaml(string motionName)
        {
            var yamlData = new YamlMotionData();
            
            // Filter out any remaining zero waypoints
            var validWaypoints = recordedWaypoints.Where(w => 
            {
                if (w.JointAngles == null) return false;
                int zeros = w.JointAngles.Count(a => Mathf.Abs(a) < 0.001f);
                return zeros < 4; // Allow up to 3 zero joints
            }).ToList();
            
            // Re-index waypoints
            for (int i = 0; i < validWaypoints.Count; i++)
            {
                validWaypoints[i].Id = i;
            }
            
            var motion = new MotionDefinition
            {
                Name = motionName ?? "ultimate_recorded",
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
                
                // Adjust penultimate waypoint for deceleration
                if (motion.Waypoints.Count > 1)
                {
                    float penultimateSpeed = speedController != null ?
                                            speedController.penultimateWaypointSpeed : 15.0f;
                    motion.Waypoints[motion.Waypoints.Count - 2].Speed = penultimateSpeed;
                }
            }
            
            yamlData.Motions.Add(motion);
            
            // Add metadata
            yamlData.Metadata = new Dictionary<string, object>
            {
                ["recorder"] = "UltimateMotionRecorder",
                ["total_captured"] = recordedWaypointCount,
                ["skipped"] = skippedWaypointCount,
                ["final_count"] = validWaypoints.Count,
                ["link3_offset_applied"] = forceLink3Offset ? $"+{link3OffsetDegrees}°" : "none",
                ["link6_override"] = forceLink6Angle ? $"{link6FixedAngle}°" : "none",
                ["timestamp"] = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
            
            return yamlData;
        }
        
        /// <summary>
        /// Save recording to YAML file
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
        
        /// <summary>
        /// Manual test capture
        /// </summary>
        /// <summary>
        /// Fix Link3 angle based on Y,Z rotation values
        /// When Y,Z are near 180,180, the angle is in 91-180 range
        /// When Y,Z are near 0,0, the angle is in 0-90 range
        /// </summary>
        float FixLink3AngleUsingRotation(float currentAngle, int jointIndex)
        {
            // 안전성 체크
            if (jointBodies == null || jointBodies.Count == 0)
            {
                if (debugLogging)
                    Debug.LogWarning("[UltimateMotionRecorder] FixLink3AngleUsingRotation: jointBodies not initialized");
                return currentAngle;
            }
            
            if (jointIndex < 0 || jointIndex >= jointBodies.Count)
            {
                if (debugLogging)
                    Debug.LogWarning($"[UltimateMotionRecorder] FixLink3AngleUsingRotation: invalid index {jointIndex} (count: {jointBodies.Count})");
                return currentAngle;
            }
            
            if (jointBodies[jointIndex] == null)
            {
                if (debugLogging)
                    Debug.LogWarning($"[UltimateMotionRecorder] FixLink3AngleUsingRotation: jointBody at index {jointIndex} is null");
                return currentAngle;
            }
            
            Transform link3Transform = jointBodies[jointIndex].transform;
            if (link3Transform == null)
            {
                if (debugLogging)
                    Debug.LogWarning("[UltimateMotionRecorder] FixLink3AngleUsingRotation: transform is null");
                return currentAngle;
            }
            Vector3 eulerAngles = link3Transform.localRotation.eulerAngles;
            
            // Check Y and Z rotation values
            float yRot = eulerAngles.y;
            float zRot = eulerAngles.z;
            
            // Normalize angles to -180 to 180 range for easier comparison
            if (yRot > 180f) yRot -= 360f;
            if (zRot > 180f) zRot -= 360f;
            
            // Determine if we're in the 91-180 degree range
            // When angle > 90, Unity sets Y,Z to around ±180
            bool isOver90Degrees = (Mathf.Abs(yRot - 180f) < 30f || Mathf.Abs(yRot + 180f) < 30f) &&
                                  (Mathf.Abs(zRot - 180f) < 30f || Mathf.Abs(zRot + 180f) < 30f);
            
            float fixedAngle = currentAngle;
            
            if (isOver90Degrees)
            {
                // We're in 91-180 range
                // If the reported angle is < 90, it's been inverted
                if (currentAngle < 90f && currentAngle > 0f)
                {
                    fixedAngle = 180f - currentAngle;
                    if (debugLogging)
                    {
                        Debug.Log($"[UltimateMotionRecorder] Link3 fixed (Y,Z rotation check): {currentAngle:F2}° → {fixedAngle:F2}° (Y:{yRot:F1}, Z:{zRot:F1})");
                    }
                }
            }
            else
            {
                // We're in 0-90 range
                // If the reported angle is > 90, it might be incorrect
                if (currentAngle > 90f)
                {
                    // Check if this looks like an inverted value
                    float possibleActual = 180f - currentAngle;
                    if (possibleActual >= 0f && possibleActual <= 90f)
                    {
                        fixedAngle = possibleActual;
                        if (debugLogging)
                        {
                            Debug.Log($"[UltimateMotionRecorder] Link3 fixed (0-90 range): {currentAngle:F2}° → {fixedAngle:F2}° (Y:{yRot:F1}, Z:{zRot:F1})");
                        }
                    }
                }
            }
            
            return fixedAngle;
        }
        
        [ContextMenu("Test Capture Waypoint")]
        public void TestCaptureWaypoint()
        {
            Physics.SyncTransforms();
            
            float[] angles = GetCurrentJointAngles();
            string angleStr = string.Join(", ", angles.Select(a => a.ToString("F2")));
            
            int zeroCount = angles.Count(a => Mathf.Abs(a) < 0.001f);
            
            Debug.Log($"[UltimateMotionRecorder] Test Capture:");
            Debug.Log($"  Angles: [{angleStr}]");
            Debug.Log($"  Zero count: {zeroCount}/6");
            Debug.Log($"  Would capture: {zeroCount < 4}");
            
            // Also log Link3 transform rotation for debugging
            if (jointBodies.Count > 2 && jointBodies[2] != null)
            {
                Vector3 euler = jointBodies[2].transform.localRotation.eulerAngles;
                Debug.Log($"  Link3 Transform Rotation: X:{euler.x:F1}, Y:{euler.y:F1}, Z:{euler.z:F1}");
            }
        }
    }
}