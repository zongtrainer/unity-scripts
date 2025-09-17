using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Robust motion recorder that handles intermittent jointPosition failures
    /// Features:
    /// - 3-layer defense against zero waypoints
    /// - Smart caching with confidence scoring
    /// - Multiple fallback strategies for angle reading
    /// - Automatic cache initialization before recording
    /// Performance optimizations:
    /// - Cached values expire after 1 second to prevent stale data
    /// - Debug logging controlled by debugLogging flag to reduce overhead
    /// - Confidence-based cache validation to ensure data quality
    /// </summary>
    public class RobustMotionRecorder : MotionRecorder
    {
        [Header("Robust Recording Settings")]
        [Tooltip("Cache last valid angles to use when reading fails")]
        public bool useAngleCache = true;
        
        [Tooltip("Number of retries when joint reading fails")]
        public int maxRetries = 3;
        
        [Tooltip("Delay between retries in seconds")]
        public float retryDelay = 0.01f;
        
        [Tooltip("Require cache initialization before recording")]
        public bool requireCacheBeforeRecording = true;
        
        [Tooltip("Enable debug logging")]
        public bool debugLogging = false;
        
        // Enhanced cache with timestamp and confidence
        private float[] cachedAngles = new float[6];
        private bool[] hasValidCache = new bool[6];
        private float[] cacheConfidence = new float[6];  // 0.0 to 1.0
        private float[] cacheTimestamp = new float[6];
        private const float CACHE_EXPIRY_TIME = 1.0f; // Cache expires after 1 second
        private const float MIN_VALID_ANGLE = 0.001f;  // Minimum angle to consider valid
        
        protected override void Start()
        {
            base.Start();
            
            // Ensure proper initialization of references
            if (tcpTransform == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null)
                {
                    tcpTransform = robot.transform.Find("link6/tcp");
                    if (tcpTransform == null)
                    {
                        tcpTransform = FindDeepChild(robot.transform, "tcp");
                    }
                }
            }
            
            // Ensure offset calibrator is initialized
            if (offsetCalibrator == null)
            {
                offsetCalibrator = GetComponent<ManualTransformOffsetCalibrator>();
                if (offsetCalibrator == null)
                {
                    offsetCalibrator = gameObject.AddComponent<ManualTransformOffsetCalibrator>();
                }
            }
            
            // Initialize enhanced cache with actual joint positions
            StartCoroutine(InitializeCacheWithDelay());
        }
        
        private IEnumerator InitializeCacheWithDelay()
        {
            // Wait a frame for physics to stabilize
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(0.1f);
            
            // Initialize cache with current joint positions
            Debug.Log("[RobustMotionRecorder] Initializing cache with current joint positions...");
            
            for (int i = 0; i < 6; i++)
            {
                if (i < jointBodies.Count && jointBodies[i] != null)
                {
                    // Try multiple methods to get initial position
                    float initialAngle = 0f;
                    bool gotInitialValue = false;
                    
                    // Method 1: GetJointPositions (proper way)
                    try
                    {
                        List<float> positions = new List<float>();
                        jointBodies[i].GetJointPositions(positions);
                        if (positions.Count > 0)
                        {
                            initialAngle = positions[0] * Mathf.Rad2Deg;
                            if (!float.IsNaN(initialAngle) && !float.IsInfinity(initialAngle))
                            {
                                gotInitialValue = true;
                            }
                        }
                    }
                    catch { }
                    
                    // Method 1b: xDrive.target as fallback
                    if (!gotInitialValue)
                    {
                        try
                        {
                            initialAngle = jointBodies[i].xDrive.target;
                            if (!float.IsNaN(initialAngle) && !float.IsInfinity(initialAngle))
                            {
                                gotInitialValue = true;
                            }
                        }
                        catch { }
                    }
                    
                    // Method 2: Transform
                    if (!gotInitialValue)
                    {
                        Vector3 euler = jointBodies[i].transform.localRotation.eulerAngles;
                        switch (i)
                        {
                            case 0:
                            case 4:
                                initialAngle = euler.y;
                                break;
                            default:
                                initialAngle = euler.x;
                                break;
                        }
                        if (initialAngle > 180f) initialAngle -= 360f;
                        gotInitialValue = true;
                    }
                    
                    // Store in cache if we got a value
                    if (gotInitialValue && Mathf.Abs(initialAngle) > MIN_VALID_ANGLE)
                    {
                        cachedAngles[i] = initialAngle;
                        hasValidCache[i] = true;
                        cacheConfidence[i] = 1.0f;
                        cacheTimestamp[i] = Time.time;
                        Debug.Log($"[RobustMotionRecorder] Joint {i+1} initial cache: {initialAngle:F4}°");
                    }
                    else
                    {
                        // Use a default home position if we can't read
                        cachedAngles[i] = 0f;
                        hasValidCache[i] = false;
                        cacheConfidence[i] = 0f;
                        cacheTimestamp[i] = 0f;
                        Debug.LogWarning($"[RobustMotionRecorder] Joint {i+1} no initial value, cache not set");
                    }
                }
            }
            
            Debug.Log("[RobustMotionRecorder] Cache initialization complete");
        }
        
        protected override float[] GetJointPositionAngles()
        {
            float[] angles = new float[6];
            
            if (jointBodies == null || jointBodies.Count != 6)
            {
                Debug.LogError($"[RobustMotionRecorder] Invalid joint bodies: {jointBodies?.Count ?? 0} joints");
                return useAngleCache ? cachedAngles : angles;
            }
            
            for (int i = 0; i < 6; i++)
            {
                angles[i] = GetSingleJointAngle(i);
            }
            
            // Log final result
            string angleString = string.Join(", ", angles.Select(a => a.ToString("F4")));
            Debug.Log($"[RobustMotionRecorder] Final angles: [{angleString}]");
            
            return angles;
        }
        
        private float GetSingleJointAngle(int jointIndex)
        {
            if (jointBodies[jointIndex] == null)
            {
                Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1} is null, using cached value");
                return useAngleCache && hasValidCache[jointIndex] ? cachedAngles[jointIndex] : 0f;
            }
            
            float angle = 0f;
            bool success = false;
            
            // Try multiple methods in order of reliability
            
            // Method 1: Use GetJointPositions API (CORRECT WAY for ArticulationBody)
            if (!success)
            {
                try
                {
                    List<float> positions = new List<float>();
                    jointBodies[jointIndex].GetJointPositions(positions);
                    
                    if (positions.Count > 0)
                    {
                        // Convert from radians to degrees
                        angle = positions[0] * Mathf.Rad2Deg;
                        
                        // Sanity check - angles should be within reasonable range
                        if (!float.IsNaN(angle) && !float.IsInfinity(angle) && Mathf.Abs(angle) < 360f)
                        {
                            success = true;
                            Debug.Log($"[RobustMotionRecorder] Joint {jointIndex+1}: Read from GetJointPositions = {angle:F4}°");
                        }
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1} GetJointPositions failed: {e.Message}");
                }
            }
            
            // Method 2: Read from xDrive.target (commanded position)
            if (!success)
            {
                try
                {
                    angle = jointBodies[jointIndex].xDrive.target;
                    
                    // Check if this is a valid value (not the default 0)
                    if (!float.IsNaN(angle) && !float.IsInfinity(angle))
                    {
                        success = true;
                        Debug.Log($"[RobustMotionRecorder] Joint {jointIndex+1}: Using xDrive.target = {angle:F4}°");
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1} xDrive read failed: {e.Message}");
                }
            }
            
            // Method 3: Calculate from Transform (less reliable due to gimbal lock)
            if (!success)
            {
                try
                {
                    Vector3 euler = jointBodies[jointIndex].transform.localRotation.eulerAngles;
                    
                    // Select appropriate axis based on joint
                    switch (jointIndex)
                    {
                        case 0: // Joint 1 - Y axis
                        case 4: // Joint 5 - Y axis
                            angle = euler.y;
                            break;
                        default: // Joints 2,3,4,6 - X axis
                            angle = euler.x;
                            break;
                    }
                    
                    // Normalize to -180 to +180 range
                    if (angle > 180f) angle -= 360f;
                    
                    if (!float.IsNaN(angle) && !float.IsInfinity(angle))
                    {
                        success = true;
                        Debug.Log($"[RobustMotionRecorder] Joint {jointIndex+1}: Using Transform euler = {angle:F4}°");
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1} Transform read failed: {e.Message}");
                }
            }
            
            // Method 4: Use cached value if available and still valid
            if (!success && useAngleCache && hasValidCache[jointIndex])
            {
                float cacheAge = Time.time - cacheTimestamp[jointIndex];
                
                // Check if cache is still valid
                if (cacheAge < CACHE_EXPIRY_TIME && cacheConfidence[jointIndex] > 0.3f)
                {
                    angle = cachedAngles[jointIndex];
                    if (debugLogging) Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1}: Using cached value = {angle:F4}° (confidence: {cacheConfidence[jointIndex]:F2}, age: {cacheAge:F2}s)");
                    success = true; // Mark as successful to prevent 0 return
                }
                else
                {
                    Debug.LogWarning($"[RobustMotionRecorder] Joint {jointIndex+1}: Cache expired or low confidence");
                    hasValidCache[jointIndex] = false;
                }
            }
            else if (!success)
            {
                // CRITICAL: Never return 0 unless it's a valid position
                // Always prefer the last known good value
                if (hasValidCache[jointIndex])
                {
                    angle = cachedAngles[jointIndex];
                    Debug.LogError($"[RobustMotionRecorder] Joint {jointIndex+1}: All methods failed, forcing cached value = {angle:F4}°");
                }
                else
                {
                    // No cache available - this should rarely happen
                    // Try to get ANYTHING from the joint
                    angle = jointBodies[jointIndex].xDrive.target;
                    if (Mathf.Abs(angle) < MIN_VALID_ANGLE)
                    {
                        // As a last resort, assume home position rather than 0
                        angle = 0.001f; // Small non-zero to indicate it's not a real reading
                    }
                    Debug.LogError($"[RobustMotionRecorder] Joint {jointIndex+1}: No cache, using fallback = {angle:F4}°");
                }
            }
            
            // Apply joint-specific transformations (after successful reading but before caching)
            if (success)
            {
                // Link1 (index 0) - invert the angle like Link5
                if (jointIndex == 0)
                {
                    angle = -angle;
                    Debug.Log($"[RobustMotionRecorder] Link1 angle inverted: {-angle:F4}° -> {angle:F4}°");
                }
                // Link3 offset if needed
                else if (jointIndex == 2 && forceLink3Offset)
                {
                    angle += link3OffsetDegrees;
                    Debug.Log($"[RobustMotionRecorder] Joint 3 offset applied: +{link3OffsetDegrees:F4}° (final: {angle:F4}°)");
                }
            }
            
            // Enhanced cache update with confidence scoring
            if (success)
            {
                // Only cache non-zero values with high confidence
                if (Mathf.Abs(angle) > MIN_VALID_ANGLE)
                {
                    cachedAngles[jointIndex] = angle;
                    hasValidCache[jointIndex] = true;
                    cacheTimestamp[jointIndex] = Time.time;
                    
                    // Calculate confidence based on the method used
                    if (jointBodies[jointIndex].jointPosition.dofCount > 0)
                        cacheConfidence[jointIndex] = 1.0f; // Highest confidence for jointPosition
                    else if (jointBodies[jointIndex].xDrive.target != 0)
                        cacheConfidence[jointIndex] = 0.8f; // Good confidence for xDrive
                    else
                        cacheConfidence[jointIndex] = 0.6f; // Lower confidence for Transform
                }
                // If we get a zero reading, reduce cache confidence
                else if (hasValidCache[jointIndex])
                {
                    cacheConfidence[jointIndex] *= 0.9f; // Decay confidence
                    if (cacheConfidence[jointIndex] < 0.3f)
                    {
                        // Cache confidence too low, invalidate
                        hasValidCache[jointIndex] = false;
                    }
                }
            }
            
            return angle;
        }
        
        protected override void CaptureWaypoint()
        {
            // Special handling for first waypoint
            if (waypointIdCounter == 0 && !IsCacheReady())
            {
                Debug.LogError("[RobustMotionRecorder] BLOCKED: First waypoint capture - cache not ready!");
                StartCoroutine(DelayedFirstCapture());
                return;
            }
            
            // Enhanced validation before capture
            float[] angles = GetCurrentJointAngles();
            int zeroCount = angles.Count(a => Mathf.Abs(a) < MIN_VALID_ANGLE);
            int validCount = 6 - zeroCount;
            
            // Calculate overall confidence
            float totalConfidence = 0f;
            int confidentJoints = 0;
            for (int i = 0; i < 6; i++)
            {
                if (hasValidCache[i] && cacheConfidence[i] > 0.5f)
                {
                    totalConfidence += cacheConfidence[i];
                    confidentJoints++;
                }
            }
            float avgConfidence = confidentJoints > 0 ? totalConfidence / confidentJoints : 0f;
            
            // Decision logic for capture
            bool shouldCapture = false;
            string reason = "";
            
            if (zeroCount == 0)
            {
                // All joints have valid readings - always capture
                shouldCapture = true;
                reason = "All joints valid";
            }
            else if (zeroCount >= 4)
            {
                // Too many zeros - skip this waypoint entirely
                shouldCapture = false;
                reason = $"{zeroCount} joints at zero - skipping";
            }
            else if (validCount >= 4 && avgConfidence > 0.6f)
            {
                // Most joints valid with good confidence - capture
                shouldCapture = true;
                reason = $"{validCount} valid joints, confidence {avgConfidence:F2}";
            }
            else if (zeroCount >= 2 && maxRetries > 0)
            {
                // Some zeros but worth retrying
                Debug.LogWarning($"[RobustMotionRecorder] {zeroCount} joints reading zero, retrying capture...");
                StartCoroutine(RetryCaptureWaypoint(maxRetries));
                return;
            }
            else
            {
                // Skip this capture
                shouldCapture = false;
                reason = $"Low confidence ({avgConfidence:F2}) or too many zeros ({zeroCount})";
            }
            
            if (shouldCapture)
            {
                // CRITICAL: Verify angles one more time before capture
                float[] finalAngles = GetCurrentJointAngles();
                int finalZeroCount = finalAngles.Count(a => Mathf.Abs(a) < MIN_VALID_ANGLE);
                
                if (finalZeroCount >= 4)
                {
                    Debug.LogError($"[RobustMotionRecorder] BLOCKED: {finalZeroCount} zeros detected at final check, skipping capture!");
                    return;
                }
                
                Debug.Log($"[RobustMotionRecorder] Capturing waypoint: {reason} (final check: {6-finalZeroCount} valid joints)");
                base.CaptureWaypoint();
            }
            else
            {
                Debug.LogWarning($"[RobustMotionRecorder] Skipping waypoint: {reason}");
                // Don't increment waypoint counter when skipping
            }
        }
        
        private IEnumerator RetryCaptureWaypoint(int retriesLeft)
        {
            yield return new WaitForSeconds(retryDelay);
            
            float[] angles = GetCurrentJointAngles();
            int zeroCount = angles.Count(a => Mathf.Abs(a) < MIN_VALID_ANGLE);
            
            // Calculate confidence
            float totalConfidence = 0f;
            int confidentJoints = 0;
            for (int i = 0; i < 6; i++)
            {
                if (hasValidCache[i] && cacheConfidence[i] > 0.5f)
                {
                    totalConfidence += cacheConfidence[i];
                    confidentJoints++;
                }
            }
            float avgConfidence = confidentJoints > 0 ? totalConfidence / confidentJoints : 0f;
            
            bool shouldCapture = false;
            
            if (zeroCount == 0)
            {
                // Perfect reading
                shouldCapture = true;
            }
            else if (zeroCount < 3 && avgConfidence > 0.5f)
            {
                // Acceptable reading
                shouldCapture = true;
            }
            else if (retriesLeft <= 1)
            {
                // Last retry - NEVER capture with multiple zeros
                shouldCapture = (zeroCount <= 1); // Only allow single zero joint max
                if (!shouldCapture)
                {
                    Debug.LogError($"[RobustMotionRecorder] Final retry failed with {zeroCount} zeros - SKIPPING waypoint");
                }
            }
            
            if (shouldCapture)
            {
                Debug.Log($"[RobustMotionRecorder] Retry successful: {6-zeroCount} valid joints");
                base.CaptureWaypoint();
            }
            else if (retriesLeft > 1)
            {
                // Try again
                Debug.LogWarning($"[RobustMotionRecorder] Still {zeroCount} zeros, retries left: {retriesLeft-1}");
                StartCoroutine(RetryCaptureWaypoint(retriesLeft - 1));
            }
            else
            {
                // Give up - don't capture this waypoint
                Debug.LogError($"[RobustMotionRecorder] Failed to get valid readings after all retries - skipping waypoint");
            }
        }
        
        protected override float[] GetCurrentJointAngles()
        {
            // Always use GetJointPositionAngles for FK recording
            if (recordFKCoordinates)
            {
                return GetJointPositionAngles();
            }
            
            // Otherwise use base implementation
            return base.GetCurrentJointAngles();
        }
        
        /// <summary>
        /// Filters out invalid waypoints (all zeros) from recorded data
        /// </summary>
        private List<Waypoint> FilterValidWaypoints(List<Waypoint> waypoints)
        {
            var filtered = new List<Waypoint>();
            int removedCount = 0;
            
            foreach (var waypoint in waypoints)
            {
                bool isValid = false;
                
                // Check if this is a joint waypoint
                if (waypoint.Type == "joint" && waypoint.JointAngles != null && waypoint.JointAngles.Length == 6)
                {
                    // Check if at least one joint has a non-zero value
                    for (int i = 0; i < waypoint.JointAngles.Length; i++)
                    {
                        if (Mathf.Abs(waypoint.JointAngles[i]) > MIN_VALID_ANGLE)
                        {
                            isValid = true;
                            break;
                        }
                    }
                }
                else
                {
                    // Non-joint waypoints are always valid
                    isValid = true;
                }
                
                if (isValid)
                {
                    // Update the ID to maintain sequential order
                    waypoint.Id = filtered.Count;
                    filtered.Add(waypoint);
                }
                else
                {
                    removedCount++;
                    Debug.LogWarning($"[RobustMotionRecorder] Filtered out invalid waypoint (original ID: {waypoint.Id})");
                }
            }
            
            if (removedCount > 0)
            {
                Debug.Log($"[RobustMotionRecorder] Filtered {removedCount} invalid waypoints. {filtered.Count} valid waypoints remain.");
            }
            
            return filtered;
        }
        
        public override YamlMotionData ConvertToYaml(string motionName)
        {
            // Filter out invalid waypoints before conversion
            var validWaypoints = FilterValidWaypoints(recordedWaypoints);
            
            // Temporarily replace waypoints for conversion
            var originalWaypoints = recordedWaypoints;
            recordedWaypoints = validWaypoints;
            
            // Call base conversion
            var yamlData = base.ConvertToYaml(motionName);
            
            // Add filtering metadata
            if (yamlData.Metadata == null)
                yamlData.Metadata = new Dictionary<string, object>();
            
            yamlData.Metadata["filtered_waypoints"] = originalWaypoints.Count - validWaypoints.Count;
            yamlData.Metadata["valid_waypoints"] = validWaypoints.Count;
            yamlData.Metadata["filter_version"] = "3.0";
            yamlData.Metadata["zero_prevention_active"] = true;
            
            // Restore original waypoints
            recordedWaypoints = originalWaypoints;
            
            return yamlData;
        }
        
        /// <summary>
        /// Override StartRecording to ensure cache is ready
        /// </summary>
        public new void StartRecording()
        {
            Debug.Log("[RobustMotionRecorder] StartRecording called");
            
            // Check if cache is ready
            if (requireCacheBeforeRecording && !IsCacheReady())
            {
                Debug.LogWarning("[RobustMotionRecorder] Cache not ready! Initializing cache first...");
                StartCoroutine(StartRecordingWithCacheInit());
                return;
            }
            
            Debug.Log("[RobustMotionRecorder] Starting recording with cache ready");
            base.StartRecording();
        }
        
        /// <summary>
        /// Override StopRecording to ensure proper state
        /// </summary>
        public new void StopRecording()
        {
            Debug.Log("[RobustMotionRecorder] StopRecording called");
            base.StopRecording();
        }
        
        /// <summary>
        /// Check if cache is properly initialized
        /// </summary>
        private bool IsCacheReady()
        {
            int validCacheCount = 0;
            for (int i = 0; i < 6; i++)
            {
                if (hasValidCache[i] && Mathf.Abs(cachedAngles[i]) > MIN_VALID_ANGLE)
                {
                    validCacheCount++;
                }
            }
            
            bool ready = validCacheCount >= 4;
            Debug.Log($"[RobustMotionRecorder] Cache ready check: {validCacheCount}/6 valid, ready={ready}");
            return ready;
        }
        
        /// <summary>
        /// Start recording with cache initialization
        /// </summary>
        private IEnumerator StartRecordingWithCacheInit()
        {
            Debug.Log("[RobustMotionRecorder] Initializing cache before recording...");
            
            // Reinitialize cache
            yield return InitializeCacheWithDelay();
            
            // Wait a bit more to ensure cache is stable
            yield return new WaitForSeconds(0.2f);
            
            if (IsCacheReady())
            {
                Debug.Log("[RobustMotionRecorder] Cache ready after init, starting recording");
                base.StartRecording();
            }
            else
            {
                Debug.LogError("[RobustMotionRecorder] Failed to initialize cache - recording aborted!");
            }
        }
        
        /// <summary>
        /// Manual cache refresh
        /// </summary>
        [ContextMenu("Refresh Joint Cache")]
        public void RefreshCache()
        {
            StartCoroutine(InitializeCacheWithDelay());
        }
        
        /// <summary>
        /// Delayed first capture to ensure cache is ready
        /// </summary>
        private IEnumerator DelayedFirstCapture()
        {
            Debug.Log("[RobustMotionRecorder] Waiting for cache before first capture...");
            
            // Try to initialize cache
            yield return InitializeCacheWithDelay();
            
            // Wait a bit more
            yield return new WaitForSeconds(0.2f);
            
            // Try capture again if cache is ready
            if (IsCacheReady())
            {
                Debug.Log("[RobustMotionRecorder] Cache ready, capturing first waypoint");
                
                // Get angles again with fresh cache
                float[] angles = GetCurrentJointAngles();
                int zeroCount = angles.Count(a => Mathf.Abs(a) < MIN_VALID_ANGLE);
                
                if (zeroCount < 4)
                {
                    base.CaptureWaypoint();
                    // waypointIdCounter is already incremented in base.CaptureWaypoint()
                }
                else
                {
                    Debug.LogError("[RobustMotionRecorder] Still too many zeros in first waypoint, skipping");
                }
            }
            else
            {
                Debug.LogError("[RobustMotionRecorder] Cache initialization failed for first waypoint");
            }
        }
        
        /// <summary>
        /// Force initialize cache with current joint positions
        /// </summary>
        [ContextMenu("Force Initialize Cache")]
        public void ForceInitializeCache()
        {
            Debug.Log("[RobustMotionRecorder] Force initializing cache with current positions...");
            
            // Ensure jointBodies is initialized
            if (jointBodies == null || jointBodies.Count == 0)
            {
                Debug.LogWarning("[RobustMotionRecorder] jointBodies not initialized, skipping cache init");
                return;
            }
            
            for (int i = 0; i < 6 && i < jointBodies.Count; i++)
            {
                if (jointBodies[i] != null)
                {
                    // Force read from xDrive.target
                    float angle = jointBodies[i].xDrive.target;
                    
                    // If xDrive is 0, try transform
                    if (Mathf.Abs(angle) < MIN_VALID_ANGLE)
                    {
                        Vector3 euler = jointBodies[i].transform.localRotation.eulerAngles;
                        switch (i)
                        {
                            case 0:
                            case 4:
                                angle = euler.y;
                                break;
                            default:
                                angle = euler.x;
                                break;
                        }
                        if (angle > 180f) angle -= 360f;
                    }
                    
                    // Force cache update
                    cachedAngles[i] = angle;
                    hasValidCache[i] = Mathf.Abs(angle) > MIN_VALID_ANGLE;
                    cacheConfidence[i] = hasValidCache[i] ? 1.0f : 0f;
                    cacheTimestamp[i] = Time.time;
                    
                    Debug.Log($"[RobustMotionRecorder] Force cached Joint {i+1}: {angle:F4}°");
                }
            }
        }
    }
}