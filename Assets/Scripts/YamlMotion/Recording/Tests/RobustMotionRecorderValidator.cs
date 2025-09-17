using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using SmartTeaching.Motion.Yaml;

namespace SmartTeaching.Motion.Yaml.Validation
{
    /// <summary>
    /// Runtime validator for RobustMotionRecorder to ensure zero-value prevention works
    /// </summary>
    [RequireComponent(typeof(RobustMotionRecorder))]
    public class RobustMotionRecorderValidator : MonoBehaviour
    {
        private RobustMotionRecorder recorder;
        
        [Header("Validation Settings")]
        [SerializeField] private bool autoValidate = true;
        [SerializeField] private float validationInterval = 1.0f;
        
        [Header("Validation Results")]
        [SerializeField] private int totalWaypointsChecked = 0;
        [SerializeField] private int invalidWaypointsFound = 0;
        [SerializeField] private int validWaypointsFound = 0;
        [SerializeField] private float lastValidationTime = 0f;
        
        [Header("Current Status")]
        [SerializeField] private bool isValidating = false;
        [SerializeField] private string validationStatus = "Not Started";
        
        private float nextValidationTime = 0f;
        
        void Start()
        {
            recorder = GetComponent<RobustMotionRecorder>();
            if (recorder == null)
            {
                Debug.LogError("[Validator] RobustMotionRecorder component not found!");
                enabled = false;
            }
        }
        
        void Update()
        {
            if (autoValidate && recorder != null && recorder.isRecording)
            {
                if (Time.time >= nextValidationTime)
                {
                    PerformValidation();
                    nextValidationTime = Time.time + validationInterval;
                }
            }
        }
        
        /// <summary>
        /// Validates recorded waypoints for zero-value issues
        /// </summary>
        public void PerformValidation()
        {
            if (recorder == null) return;
            
            isValidating = true;
            lastValidationTime = Time.time;
            
            // Get current recorded waypoints via reflection (since it's protected)
            var waypointsField = typeof(MotionRecorder).GetField("recordedWaypoints", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (waypointsField != null)
            {
                var waypoints = waypointsField.GetValue(recorder) as List<Waypoint>;
                if (waypoints != null)
                {
                    ValidateWaypoints(waypoints);
                }
            }
            
            isValidating = false;
        }
        
        private void ValidateWaypoints(List<Waypoint> waypoints)
        {
            totalWaypointsChecked = waypoints.Count;
            invalidWaypointsFound = 0;
            validWaypointsFound = 0;
            
            foreach (var waypoint in waypoints)
            {
                if (waypoint.Type == "joint" && waypoint.JointAngles != null)
                {
                    bool hasValidAngle = false;
                    int zeroCount = 0;
                    
                    foreach (var angle in waypoint.JointAngles)
                    {
                        if (Mathf.Abs(angle) > 0.001f)
                        {
                            hasValidAngle = true;
                        }
                        else
                        {
                            zeroCount++;
                        }
                    }
                    
                    if (!hasValidAngle || zeroCount == waypoint.JointAngles.Length)
                    {
                        invalidWaypointsFound++;
                        Debug.LogWarning($"[Validator] Invalid waypoint detected! ID: {waypoint.Id}, All joints at zero!");
                    }
                    else if (zeroCount > 0)
                    {
                        Debug.LogWarning($"[Validator] Partial zero waypoint! ID: {waypoint.Id}, {zeroCount}/6 joints at zero");
                    }
                    else
                    {
                        validWaypointsFound++;
                    }
                }
                else
                {
                    // Non-joint waypoints are considered valid
                    validWaypointsFound++;
                }
            }
            
            // Update status
            if (invalidWaypointsFound > 0)
            {
                validationStatus = $"ISSUES FOUND: {invalidWaypointsFound} invalid waypoints!";
                Debug.LogError($"[Validator] Validation FAILED: {invalidWaypointsFound} waypoints with all zeros detected!");
            }
            else
            {
                validationStatus = $"OK: {validWaypointsFound} valid waypoints";
                Debug.Log($"[Validator] Validation PASSED: All {validWaypointsFound} waypoints are valid");
            }
        }
        
        /// <summary>
        /// Validates a saved YAML file
        /// </summary>
        public void ValidateYamlFile(string filePath)
        {
            // This would load and validate a YAML file
            // Implementation depends on YamlMotionSerializer availability
            Debug.Log($"[Validator] YAML validation for {filePath} - Not yet implemented");
        }
        
        /// <summary>
        /// Manual validation trigger from Inspector
        /// </summary>
        [ContextMenu("Validate Current Recording")]
        public void ManualValidation()
        {
            PerformValidation();
        }
        
        /// <summary>
        /// Clear validation results
        /// </summary>
        [ContextMenu("Clear Validation Results")]
        public void ClearResults()
        {
            totalWaypointsChecked = 0;
            invalidWaypointsFound = 0;
            validWaypointsFound = 0;
            lastValidationTime = 0f;
            validationStatus = "Cleared";
        }
    }
}

/// <summary>
/// Manual Testing Guide for RobustMotionRecorder
/// This is a documentation class - not functional code
/// </summary>
public static class RobustMotionRecorderTestGuide
{
    public const string TEST_GUIDE = @"
    ========================================
    ROBUST MOTION RECORDER - TEST GUIDE
    ========================================
    
    SETUP:
    1. Add RobustMotionRecorder to your robot GameObject
    2. Add RobustMotionRecorderValidator to the same GameObject
    3. Configure settings in Inspector
    
    TEST PROCEDURES:
    
    1. ZERO VALUE PREVENTION TEST:
       - Start Play Mode
       - Begin recording motion
       - Watch Validator component for real-time validation
       - Check 'Invalid Waypoints Found' counter
       - Should remain at 0 during normal operation
    
    2. CACHE CONFIDENCE TEST:
       - Enable verbose logging in RobustMotionRecorder
       - Start recording with robot movement
       - Pause movement for 1+ seconds
       - Resume movement
       - Check console for cache expiry and rebuild messages
    
    3. FILTERING TEST:
       - Record a motion sequence
       - Stop recording
       - Save as YAML
       - Check console for filtering statistics
       - Open saved YAML and verify no all-zero waypoints
    
    4. STRESS TEST:
       - Set recording interval to 0.01s (minimum)
       - Record for 60+ seconds with continuous movement
       - Monitor FPS and performance
       - Validate final recording has no zero waypoints
    
    EXPECTED RESULTS:
    ✅ No waypoints with all joints at zero
    ✅ Smooth motion playback without jumps
    ✅ Validator shows 0 invalid waypoints
    ✅ Console shows intelligent caching behavior
    ✅ Saved YAML contains only valid waypoints
    
    TROUBLESHOOTING:
    - Increase maxRetries if zeros still appear
    - Adjust retryDelay for your physics timestep
    - Check ArticulationBody configuration
    - Verify Unity physics settings
    
    ========================================
    ";
}