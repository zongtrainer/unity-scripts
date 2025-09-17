using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Validates motion speeds for safety and physical limits
    /// </summary>
    public class MotionSpeedSafetyValidator : MonoBehaviour
    {
        [Header("Robot Physical Limits")]
        [Tooltip("Maximum safe joint velocities for each joint (deg/s)")]
        public float[] maxJointVelocities = new float[6] { 1000f, 1000f, 1000f, 1500f, 1500f, 2000f };
        
        [Tooltip("Maximum safe joint accelerations (deg/s²)")]
        public float[] maxJointAccelerations = new float[6] { 2000f, 2000f, 2000f, 3000f, 3000f, 4000f };
        
        [Header("Safety Thresholds")]
        [Tooltip("Warning threshold percentage of max speed")]
        [Range(0.5f, 1.0f)]
        public float warningThreshold = 0.8f;
        
        [Tooltip("Critical threshold percentage of max speed")]
        [Range(0.8f, 1.0f)]
        public float criticalThreshold = 0.95f;
        
        [Header("Validation Results")]
        public bool isSafe = true;
        public List<string> warnings = new List<string>();
        public List<string> errors = new List<string>();
        
        [Header("Motion Analysis")]
        public float maxDetectedSpeed = 0f;
        public float maxDetectedAcceleration = 0f;
        public float estimatedExecutionTime = 0f;
        
        /// <summary>
        /// Validate a motion definition for safety
        /// </summary>
        public bool ValidateMotionSafety(MotionDefinition motion)
        {
            warnings.Clear();
            errors.Clear();
            isSafe = true;
            
            if (motion == null)
            {
                errors.Add("Motion definition is null");
                isSafe = false;
                return false;
            }
            
            // Validate global parameters
            ValidateGlobalParameters(motion.Parameters);
            
            // Validate waypoints
            ValidateWaypoints(motion.Waypoints);
            
            // Calculate motion dynamics
            AnalyzeMotionDynamics(motion);
            
            // Generate report
            GenerateSafetyReport();
            
            return isSafe;
        }
        
        /// <summary>
        /// Validate global motion parameters
        /// </summary>
        void ValidateGlobalParameters(MotionParameters parameters)
        {
            if (parameters == null) return;
            
            // Check joint speed
            if (parameters.JointSpeedDegS > 0)
            {
                float avgMaxSpeed = maxJointVelocities.Average();
                
                if (parameters.JointSpeedDegS > avgMaxSpeed)
                {
                    errors.Add($"Joint speed {parameters.JointSpeedDegS} deg/s exceeds average max {avgMaxSpeed} deg/s");
                    isSafe = false;
                }
                else if (parameters.JointSpeedDegS > avgMaxSpeed * warningThreshold)
                {
                    warnings.Add($"Joint speed {parameters.JointSpeedDegS} deg/s is above warning threshold");
                }
            }
            
            // Check acceleration
            if (parameters.JointAccelDegS2 > 0)
            {
                float avgMaxAccel = maxJointAccelerations.Average();
                
                if (parameters.JointAccelDegS2 > avgMaxAccel)
                {
                    errors.Add($"Joint acceleration {parameters.JointAccelDegS2} deg/s² exceeds average max {avgMaxAccel} deg/s²");
                    isSafe = false;
                }
                else if (parameters.JointAccelDegS2 > avgMaxAccel * warningThreshold)
                {
                    warnings.Add($"Joint acceleration {parameters.JointAccelDegS2} deg/s² is above warning threshold");
                }
            }
        }
        
        /// <summary>
        /// Validate individual waypoints
        /// </summary>
        void ValidateWaypoints(List<Waypoint> waypoints)
        {
            if (waypoints == null || waypoints.Count == 0) return;
            
            maxDetectedSpeed = 0f;
            
            for (int i = 0; i < waypoints.Count; i++)
            {
                var waypoint = waypoints[i];
                
                // Track max speed
                if (waypoint.Speed > maxDetectedSpeed)
                    maxDetectedSpeed = waypoint.Speed;
                
                // Check speed limits
                float avgMaxSpeed = maxJointVelocities.Average();
                
                if (waypoint.Speed > avgMaxSpeed * criticalThreshold)
                {
                    errors.Add($"Waypoint {waypoint.Id} speed {waypoint.Speed} deg/s is critically high");
                    isSafe = false;
                }
                else if (waypoint.Speed > avgMaxSpeed * warningThreshold)
                {
                    warnings.Add($"Waypoint {waypoint.Id} speed {waypoint.Speed} deg/s is above warning threshold");
                }
                
                // Check for sudden speed changes
                if (i > 0)
                {
                    float speedChange = Mathf.Abs(waypoint.Speed - waypoints[i - 1].Speed);
                    if (speedChange > 500f) // More than 500 deg/s change
                    {
                        warnings.Add($"Large speed change ({speedChange:F0} deg/s) between waypoints {i-1} and {i}");
                    }
                }
                
                // Validate joint angles if present
                if (waypoint.JointAngles != null && waypoint.JointAngles.Length == 6)
                {
                    ValidateJointAngles(waypoint, i > 0 ? waypoints[i - 1] : null);
                }
            }
        }
        
        /// <summary>
        /// Validate joint angles and movement between waypoints
        /// </summary>
        void ValidateJointAngles(Waypoint current, Waypoint previous)
        {
            if (previous == null || previous.JointAngles == null) return;
            
            // Calculate angular distance between waypoints
            for (int j = 0; j < 6; j++)
            {
                float angleDiff = Mathf.Abs(current.JointAngles[j] - previous.JointAngles[j]);
                
                // Check for excessive joint movement
                if (angleDiff > 90f && current.Speed > 500f)
                {
                    warnings.Add($"Joint {j+1} moves {angleDiff:F1}° at high speed ({current.Speed} deg/s) - waypoint {current.Id}");
                }
            }
        }
        
        /// <summary>
        /// Analyze overall motion dynamics
        /// </summary>
        void AnalyzeMotionDynamics(MotionDefinition motion)
        {
            if (motion.Waypoints == null || motion.Waypoints.Count < 2) return;
            
            estimatedExecutionTime = 0f;
            maxDetectedAcceleration = 0f;
            
            for (int i = 1; i < motion.Waypoints.Count; i++)
            {
                var prev = motion.Waypoints[i - 1];
                var curr = motion.Waypoints[i];
                
                // Estimate time between waypoints
                if (prev.JointAngles != null && curr.JointAngles != null)
                {
                    float maxAngleDiff = 0f;
                    for (int j = 0; j < 6; j++)
                    {
                        float diff = Mathf.Abs(curr.JointAngles[j] - prev.JointAngles[j]);
                        if (diff > maxAngleDiff) maxAngleDiff = diff;
                    }
                    
                    // Time = distance / speed
                    float avgSpeed = (prev.Speed + curr.Speed) / 2f;
                    if (avgSpeed > 0)
                    {
                        float segmentTime = maxAngleDiff / avgSpeed;
                        estimatedExecutionTime += segmentTime;
                        
                        // Calculate acceleration
                        float speedDiff = curr.Speed - prev.Speed;
                        if (segmentTime > 0)
                        {
                            float accel = Mathf.Abs(speedDiff / segmentTime);
                            if (accel > maxDetectedAcceleration)
                                maxDetectedAcceleration = accel;
                        }
                    }
                }
            }
            
            // Validate detected acceleration
            float avgMaxAccel = maxJointAccelerations.Average();
            if (maxDetectedAcceleration > avgMaxAccel)
            {
                errors.Add($"Detected acceleration {maxDetectedAcceleration:F0} deg/s² exceeds limits");
                isSafe = false;
            }
        }
        
        /// <summary>
        /// Generate safety validation report
        /// </summary>
        void GenerateSafetyReport()
        {
            Debug.Log("====== MOTION SPEED SAFETY REPORT ======");
            Debug.Log($"Safety Status: {(isSafe ? "✅ SAFE" : "❌ UNSAFE")}");
            Debug.Log($"Max Speed Detected: {maxDetectedSpeed:F0} deg/s");
            Debug.Log($"Max Acceleration: {maxDetectedAcceleration:F0} deg/s²");
            Debug.Log($"Estimated Execution Time: {estimatedExecutionTime:F1} seconds");
            
            if (warnings.Count > 0)
            {
                Debug.LogWarning($"\n--- WARNINGS ({warnings.Count}) ---");
                foreach (var warning in warnings)
                {
                    Debug.LogWarning($"⚠️ {warning}");
                }
            }
            
            if (errors.Count > 0)
            {
                Debug.LogError($"\n--- ERRORS ({errors.Count}) ---");
                foreach (var error in errors)
                {
                    Debug.LogError($"❌ {error}");
                }
            }
            
            // Recommendations
            Debug.Log("\n--- RECOMMENDATIONS ---");
            if (maxDetectedSpeed > 800f)
            {
                Debug.Log("• Consider reducing speed for production use");
                Debug.Log("• Test thoroughly in simulation first");
                Debug.Log("• Ensure emergency stop is available");
            }
            
            if (maxDetectedAcceleration > 1600f)
            {
                Debug.Log("• High acceleration detected - may cause vibration");
                Debug.Log("• Consider smoother acceleration profiles");
            }
            
            Debug.Log("====== END OF SAFETY REPORT ======\n");
        }
        
        /// <summary>
        /// Quick validation for a specific speed value
        /// </summary>
        [ContextMenu("Validate Speed 800")]
        public void ValidateSpeed800()
        {
            float speed = 800f;
            float avgMaxSpeed = maxJointVelocities.Average();
            
            Debug.Log($"[Safety] Validating speed: {speed} deg/s");
            Debug.Log($"[Safety] Average max speed: {avgMaxSpeed} deg/s");
            Debug.Log($"[Safety] Safety margin: {((avgMaxSpeed - speed) / avgMaxSpeed * 100):F1}%");
            
            if (speed > avgMaxSpeed)
            {
                Debug.LogError($"[Safety] ❌ Speed {speed} exceeds maximum safe limit!");
            }
            else if (speed > avgMaxSpeed * criticalThreshold)
            {
                Debug.LogWarning($"[Safety] ⚠️ Speed is in critical zone (>{criticalThreshold*100}% of max)");
            }
            else if (speed > avgMaxSpeed * warningThreshold)
            {
                Debug.LogWarning($"[Safety] ⚠️ Speed is above warning threshold (>{warningThreshold*100}% of max)");
            }
            else
            {
                Debug.Log($"[Safety] ✅ Speed is within safe limits");
            }
            
            // Recommended acceleration
            float recommendedAccel = speed * 2f;
            Debug.Log($"[Safety] Recommended acceleration: {recommendedAccel} deg/s²");
            
            // Time to reach speed
            float timeToSpeed = speed / recommendedAccel;
            Debug.Log($"[Safety] Time to reach speed: {timeToSpeed:F2} seconds");
        }
    }
}