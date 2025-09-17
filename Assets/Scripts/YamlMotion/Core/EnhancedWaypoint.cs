using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Enhanced waypoint structure that stores both relative and absolute angle data
    /// along with comprehensive Transform information
    /// </summary>
    [System.Serializable]
    public class EnhancedWaypoint : Waypoint
    {
        // Timing Information
        public float Timestamp { get; set; }
        
        // Angle Data - Multiple Representations
        public float[] RelativeAngles { get; set; }      // xDrive.target values
        public float[] AbsoluteAngles { get; set; }      // Transform-based absolute angles
        public float[] CalibratedAngles { get; set; }    // Calibrated angles with offsets applied
        public float[] InitialOffsets { get; set; }      // Initial rotation offsets
        
        // OptimizedMotionRecorder compatibility
        public float[] LegacyAngles { get; set; }        // Legacy xDrive.target values
        public float[] OptimizedAngles { get; set; }     // Optimized Transform-based angles
        public float[] CalibrationOffsets { get; set; }  // Calibration offset values
        
        // Velocity and Acceleration Data
        public float[] JointVelocities { get; set; }     // Joint angular velocities (deg/s)
        public float[] JointAccelerations { get; set; }  // Joint angular accelerations (deg/s²)
        
        // Transform Data
        public Matrix4x4[] JointTransforms { get; set; } // Full transformation matrices
        public Quaternion[] JointQuaternions { get; set; } // Joint rotations as quaternions
        public Vector3[] JointEulerAngles { get; set; }  // Joint rotations as Euler angles
        
        // TCP (Tool Center Point) Data
        public Vector3 TCPPosition { get; set; }         // TCP position in mm
        public Quaternion TCPRotation { get; set; }      // TCP rotation as quaternion
        public Vector3 TCPEulerAngles { get; set; }     // TCP rotation as Euler angles
        public Vector3 TCPVelocity { get; set; }        // TCP linear velocity (mm/s)
        public Vector3 TCPAngularVelocity { get; set; } // TCP angular velocity (deg/s)
        
        // Metadata
        public string RecordingMode { get; set; }        // "relative" | "absolute" | "dual" | "full"
        public Dictionary<string, object> CalibrationData { get; set; }
        public Dictionary<string, float> ValidationMetrics { get; set; }
        
        // Validation Data
        public float MaxAngleDifference { get; set; }    // Max difference between relative and absolute
        public int WorstJointIndex { get; set; }         // Joint with largest difference
        public bool IsValidated { get; set; }            // Validation status
        public string ValidationMessage { get; set; }     // Validation result message
        
        public EnhancedWaypoint() : base()
        {
            CalibrationData = new Dictionary<string, object>();
            ValidationMetrics = new Dictionary<string, float>();
        }
        
        /// <summary>
        /// Calculate differences between relative and absolute angles
        /// </summary>
        public float[] CalculateAngleDifferences()
        {
            if (RelativeAngles == null || AbsoluteAngles == null)
                return null;
            
            float[] differences = new float[Math.Min(RelativeAngles.Length, AbsoluteAngles.Length)];
            MaxAngleDifference = 0f;
            WorstJointIndex = -1;
            
            for (int i = 0; i < differences.Length; i++)
            {
                differences[i] = AbsoluteAngles[i] - RelativeAngles[i];
                
                if (Math.Abs(differences[i]) > MaxAngleDifference)
                {
                    MaxAngleDifference = Math.Abs(differences[i]);
                    WorstJointIndex = i;
                }
            }
            
            return differences;
        }
        
        /// <summary>
        /// Validate waypoint data consistency
        /// </summary>
        public bool ValidateWaypoint(float angleThreshold = 1.0f, float tcpThreshold = 5.0f)
        {
            IsValidated = false;
            ValidationMessage = "";
            
            // Validate angle consistency
            if (RelativeAngles != null && AbsoluteAngles != null)
            {
                float[] differences = CalculateAngleDifferences();
                if (MaxAngleDifference > angleThreshold)
                {
                    ValidationMessage = $"Angle difference ({MaxAngleDifference:F2}°) exceeds threshold at Joint {WorstJointIndex + 1}";
                    return false;
                }
            }
            
            // Validate TCP data if available
            if (TCPPosition != null && TCPPosition.magnitude > 0)
            {
                // Check if TCP is within reasonable workspace
                float tcpDistance = TCPPosition.magnitude;
                if (tcpDistance > 2000f) // 2 meters
                {
                    ValidationMessage = $"TCP position ({tcpDistance:F2}mm) exceeds workspace limits";
                    return false;
                }
            }
            
            // Validate velocities if available
            if (JointVelocities != null)
            {
                for (int i = 0; i < JointVelocities.Length; i++)
                {
                    if (Math.Abs(JointVelocities[i]) > 180f) // 180 deg/s limit
                    {
                        ValidationMessage = $"Joint {i + 1} velocity ({JointVelocities[i]:F2}°/s) exceeds limits";
                        return false;
                    }
                }
            }
            
            IsValidated = true;
            ValidationMessage = "Waypoint validated successfully";
            return true;
        }
        
        /// <summary>
        /// Get the most appropriate joint angles based on recording mode
        /// </summary>
        public float[] GetBestJointAngles()
        {
            // Priority: Calibrated > Absolute > Relative
            if (CalibratedAngles != null && CalibratedAngles.Length > 0)
                return CalibratedAngles;
            
            if (AbsoluteAngles != null && AbsoluteAngles.Length > 0)
                return AbsoluteAngles;
            
            if (RelativeAngles != null && RelativeAngles.Length > 0)
                return RelativeAngles;
            
            return JointAngles; // Fallback to base class angles
        }
        
        /// <summary>
        /// Convert to standard Waypoint for compatibility
        /// </summary>
        public Waypoint ToStandardWaypoint()
        {
            var standard = new Waypoint
            {
                Id = this.Id,
                Type = this.Type,
                Speed = this.Speed,
                BlendRadius = this.BlendRadius,
                Pose = this.Pose
            };
            
            // Use best available angles
            standard.SetJointAngles(GetBestJointAngles());
            
            return standard;
        }
        
        /// <summary>
        /// Clone this waypoint
        /// </summary>
        public new EnhancedWaypoint Clone()
        {
            var clone = new EnhancedWaypoint
            {
                // Base properties
                Id = this.Id,
                Type = this.Type,
                Speed = this.Speed,
                BlendRadius = this.BlendRadius,
                
                // Enhanced properties
                Timestamp = this.Timestamp,
                RecordingMode = this.RecordingMode,
                IsValidated = this.IsValidated,
                ValidationMessage = this.ValidationMessage,
                MaxAngleDifference = this.MaxAngleDifference,
                WorstJointIndex = this.WorstJointIndex
            };
            
            // Clone arrays
            if (RelativeAngles != null)
                clone.RelativeAngles = (float[])RelativeAngles.Clone();
            
            if (AbsoluteAngles != null)
                clone.AbsoluteAngles = (float[])AbsoluteAngles.Clone();
            
            if (CalibratedAngles != null)
                clone.CalibratedAngles = (float[])CalibratedAngles.Clone();
            
            if (InitialOffsets != null)
                clone.InitialOffsets = (float[])InitialOffsets.Clone();
            
            if (JointVelocities != null)
                clone.JointVelocities = (float[])JointVelocities.Clone();
            
            if (JointAccelerations != null)
                clone.JointAccelerations = (float[])JointAccelerations.Clone();
            
            // Clone Transform data
            if (JointTransforms != null)
                clone.JointTransforms = (Matrix4x4[])JointTransforms.Clone();
            
            if (JointQuaternions != null)
                clone.JointQuaternions = (Quaternion[])JointQuaternions.Clone();
            
            if (JointEulerAngles != null)
                clone.JointEulerAngles = (Vector3[])JointEulerAngles.Clone();
            
            // Copy TCP data
            clone.TCPPosition = this.TCPPosition;
            clone.TCPRotation = this.TCPRotation;
            clone.TCPEulerAngles = this.TCPEulerAngles;
            clone.TCPVelocity = this.TCPVelocity;
            clone.TCPAngularVelocity = this.TCPAngularVelocity;
            
            // Clone dictionaries
            if (CalibrationData != null)
                clone.CalibrationData = new Dictionary<string, object>(CalibrationData);
            
            if (ValidationMetrics != null)
                clone.ValidationMetrics = new Dictionary<string, float>(ValidationMetrics);
            
            return clone;
        }
        
        /// <summary>
        /// Get a summary string of this waypoint
        /// </summary>
        public string GetSummary()
        {
            string summary = $"Waypoint {Id} [{RecordingMode}]:\n";
            
            if (RelativeAngles != null)
            {
                string angles = string.Join(", ", Array.ConvertAll(RelativeAngles, a => a.ToString("F2")));
                summary += $"  Relative: [{angles}]\n";
            }
            
            if (AbsoluteAngles != null)
            {
                string angles = string.Join(", ", Array.ConvertAll(AbsoluteAngles, a => a.ToString("F2")));
                summary += $"  Absolute: [{angles}]\n";
            }
            
            if (CalibratedAngles != null)
            {
                string angles = string.Join(", ", Array.ConvertAll(CalibratedAngles, a => a.ToString("F2")));
                summary += $"  Calibrated: [{angles}]\n";
            }
            
            if (TCPPosition != null)
            {
                summary += $"  TCP: ({TCPPosition.x:F1}, {TCPPosition.y:F1}, {TCPPosition.z:F1}) mm\n";
            }
            
            if (IsValidated)
            {
                summary += $"  Validation: {ValidationMessage}\n";
            }
            
            return summary;
        }
    }
    
    /// <summary>
    /// Enhanced motion definition with additional metadata
    /// </summary>
    [System.Serializable]
    public class EnhancedMotionDefinition : MotionDefinition
    {
        public string RecordingMode { get; set; }
        public new Dictionary<string, object> Metadata { get; set; }
        public List<EnhancedWaypoint> EnhancedWaypoints { get; set; }
        
        public EnhancedMotionDefinition() : base()
        {
            Metadata = new Dictionary<string, object>();
            EnhancedWaypoints = new List<EnhancedWaypoint>();
        }
    }
    
    /// <summary>
    /// Enhanced YAML motion data structure
    /// </summary>
    [System.Serializable]
    public class EnhancedYamlMotionData : YamlMotionData
    {
        public List<EnhancedMotionDefinition> EnhancedMotions { get; set; }
        public Dictionary<string, object> GlobalMetadata { get; set; }
        
        public EnhancedYamlMotionData() : base()
        {
            EnhancedMotions = new List<EnhancedMotionDefinition>();
            GlobalMetadata = new Dictionary<string, object>();
        }
    }
}