using UnityEngine;
using System;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Global motion speed configuration controller
    /// Allows dynamic adjustment of robot motion speeds for all recording and playback
    /// </summary>
    [CreateAssetMenu(fileName = "MotionSpeedConfig", menuName = "SmartTeaching/Motion Speed Configuration")]
    public class MotionSpeedController : ScriptableObject
    {
        [Header("Speed Configuration (deg/s)")]
        [Tooltip("Default joint movement speed in degrees per second")]
        [Range(10f, 1000f)]
        public float defaultJointSpeed = 800f;  // Changed from 40 to 800
        
        [Tooltip("Slow speed for precise movements")]
        [Range(5f, 200f)]
        public float slowJointSpeed = 100f;
        
        [Tooltip("Fast speed for rapid movements")]
        [Range(200f, 2000f)]
        public float fastJointSpeed = 1200f;
        
        [Header("Acceleration Configuration (deg/s²)")]
        [Tooltip("Joint acceleration in degrees per second squared")]
        [Range(20f, 5000f)]
        public float jointAcceleration = 1600f;  // Increased from 40 to 1600
        
        [Header("Safety Limits")]
        [Tooltip("Maximum allowed joint speed")]
        [Range(100f, 3000f)]
        public float maxJointSpeed = 2000f;
        
        [Tooltip("Emergency stop deceleration")]
        [Range(1000f, 10000f)]
        public float emergencyDeceleration = 5000f;
        
        [Header("Waypoint Speed Settings")]
        [Tooltip("Default waypoint traversal speed")]
        [Range(10f, 1000f)]
        public float waypointSpeed = 800f;  // Changed from 40 to 800
        
        [Tooltip("Final waypoint speed for smooth stopping")]
        [Range(5f, 200f)]
        public float finalWaypointSpeed = 100f;  // Increased from 10
        
        [Tooltip("Penultimate waypoint speed for deceleration")]
        [Range(10f, 400f)]
        public float penultimateWaypointSpeed = 300f;  // Increased from 15
        
        [Header("Blend Settings")]
        [Tooltip("Default blend radius for smooth transitions")]
        [Range(0f, 50f)]
        public float defaultBlendRadius = 10f;
        
        [Tooltip("High-speed blend radius")]
        [Range(5f, 100f)]
        public float highSpeedBlendRadius = 25f;
        
        [Header("Motion Type Specific")]
        [Tooltip("Linear motion speed (mm/s)")]
        [Range(10f, 5000f)]
        public float linearSpeedMmS = 800f;  // Increased from 40
        
        [Tooltip("Linear acceleration (mm/s²)")]
        [Range(20f, 10000f)]
        public float linearAccelerationMmS2 = 1600f;  // Increased from 80
        
        [Header("Speed Profiles")]
        public SpeedProfile currentProfile = SpeedProfile.HighSpeed;
        
        public enum SpeedProfile
        {
            Slow,        // 10% of configured speed
            Normal,      // 50% of configured speed
            Fast,        // 75% of configured speed
            HighSpeed,   // 100% of configured speed
            UltraFast    // 150% of configured speed (with safety checks)
        }
        
        /// <summary>
        /// Get adjusted speed based on current profile
        /// </summary>
        public float GetAdjustedSpeed(float baseSpeed)
        {
            float multiplier = GetSpeedMultiplier();
            float adjustedSpeed = baseSpeed * multiplier;
            return Mathf.Min(adjustedSpeed, maxJointSpeed);
        }
        
        /// <summary>
        /// Get speed multiplier for current profile
        /// </summary>
        public float GetSpeedMultiplier()
        {
            switch (currentProfile)
            {
                case SpeedProfile.Slow:
                    return 0.1f;
                case SpeedProfile.Normal:
                    return 0.5f;
                case SpeedProfile.Fast:
                    return 0.75f;
                case SpeedProfile.HighSpeed:
                    return 1.0f;
                case SpeedProfile.UltraFast:
                    return 1.5f;
                default:
                    return 1.0f;
            }
        }
        
        /// <summary>
        /// Calculate acceleration based on speed
        /// </summary>
        public float GetAccelerationForSpeed(float speed)
        {
            // Acceleration should be proportional to speed for smooth motion
            // Rule of thumb: acceleration = 2 * speed
            return Mathf.Min(speed * 2f, emergencyDeceleration);
        }
        
        /// <summary>
        /// Get blend radius based on speed
        /// </summary>
        public float GetBlendRadiusForSpeed(float speed)
        {
            // Higher speeds need larger blend radius for smooth transitions
            if (speed > 500f)
                return highSpeedBlendRadius;
            else
                return defaultBlendRadius;
        }
        
        /// <summary>
        /// Validate and clamp speed to safe limits
        /// </summary>
        public float ValidateSpeed(float requestedSpeed)
        {
            if (requestedSpeed < 0)
            {
                Debug.LogWarning($"[MotionSpeedController] Negative speed {requestedSpeed} requested, using absolute value");
                requestedSpeed = Mathf.Abs(requestedSpeed);
            }
            
            if (requestedSpeed > maxJointSpeed)
            {
                Debug.LogWarning($"[MotionSpeedController] Speed {requestedSpeed} exceeds max {maxJointSpeed}, clamping");
                return maxJointSpeed;
            }
            
            return requestedSpeed;
        }
        
        /// <summary>
        /// Apply speed configuration to motion definition
        /// </summary>
        public void ApplyToMotionDefinition(MotionDefinition motion)
        {
            if (motion == null) return;
            
            // Update motion parameters
            if (motion.Parameters != null)
            {
                motion.Parameters.JointSpeedDegS = GetAdjustedSpeed(defaultJointSpeed);
                motion.Parameters.JointAccelDegS2 = GetAccelerationForSpeed(motion.Parameters.JointSpeedDegS);
                motion.Parameters.LinearSpeedMmS = GetAdjustedSpeed(linearSpeedMmS);
                motion.Parameters.AccelerationMmS2 = GetAccelerationForSpeed(motion.Parameters.LinearSpeedMmS);
            }
            
            // Update waypoint speeds
            if (motion.Waypoints != null)
            {
                for (int i = 0; i < motion.Waypoints.Count; i++)
                {
                    var waypoint = motion.Waypoints[i];
                    
                    // Last waypoint - slow for stopping
                    if (i == motion.Waypoints.Count - 1)
                    {
                        waypoint.Speed = GetAdjustedSpeed(finalWaypointSpeed);
                        waypoint.BlendRadius = 0f;
                    }
                    // Second to last - deceleration
                    else if (i == motion.Waypoints.Count - 2)
                    {
                        waypoint.Speed = GetAdjustedSpeed(penultimateWaypointSpeed);
                        waypoint.BlendRadius = GetBlendRadiusForSpeed(waypoint.Speed);
                    }
                    // Normal waypoints
                    else
                    {
                        waypoint.Speed = GetAdjustedSpeed(waypointSpeed);
                        waypoint.BlendRadius = GetBlendRadiusForSpeed(waypoint.Speed);
                    }
                }
            }
        }
        
        /// <summary>
        /// Create default configuration
        /// </summary>
        public static MotionSpeedController CreateDefault()
        {
            var config = CreateInstance<MotionSpeedController>();
            config.name = "DefaultMotionSpeedConfig";
            return config;
        }
        
        /// <summary>
        /// Quick presets
        /// </summary>
        public void ApplyPreset(SpeedPreset preset)
        {
            switch (preset)
            {
                case SpeedPreset.Demonstration:
                    defaultJointSpeed = 40f;
                    jointAcceleration = 80f;
                    waypointSpeed = 40f;
                    currentProfile = SpeedProfile.Normal;
                    break;
                    
                case SpeedPreset.Production:
                    defaultJointSpeed = 800f;
                    jointAcceleration = 1600f;
                    waypointSpeed = 800f;
                    currentProfile = SpeedProfile.HighSpeed;
                    break;
                    
                case SpeedPreset.UltraFast:
                    defaultJointSpeed = 1500f;
                    jointAcceleration = 3000f;
                    waypointSpeed = 1500f;
                    currentProfile = SpeedProfile.UltraFast;
                    break;
                    
                case SpeedPreset.Safety:
                    defaultJointSpeed = 20f;
                    jointAcceleration = 40f;
                    waypointSpeed = 20f;
                    currentProfile = SpeedProfile.Slow;
                    break;
            }
            
            Debug.Log($"[MotionSpeedController] Applied preset: {preset}");
        }
        
        public enum SpeedPreset
        {
            Demonstration,  // Slow, safe speeds for teaching
            Production,     // Fast, efficient speeds for production
            UltraFast,      // Maximum speed for testing
            Safety          // Minimum safe speeds
        }
    }
}