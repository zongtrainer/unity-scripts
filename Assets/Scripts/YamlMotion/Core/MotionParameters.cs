using System;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Motion execution parameters
    /// </summary>
    [Serializable]
    public class MotionParameters
    {
        [YamlMember(Alias = "approach_distance_mm")]
        public float ApproachDistanceMm { get; set; }
        
        [YamlMember(Alias = "motion_height_mm")]
        public float MotionHeightMm { get; set; }
        
        [YamlMember(Alias = "path_width_mm")]
        public float PathWidthMm { get; set; }
        
        [YamlMember(Alias = "path_depth_mm")]
        public float PathDepthMm { get; set; }
        
        [YamlMember(Alias = "linear_speed_mm_s")]
        public float LinearSpeedMmS { get; set; }
        
        [YamlMember(Alias = "acceleration_mm_s2")]
        public float AccelerationMmS2 { get; set; }
        
        [YamlMember(Alias = "blend_option")]
        public string BlendOption { get; set; }
        
        [YamlMember(Alias = "blend_type")]
        public string BlendType { get; set; }
        
        [YamlMember(Alias = "joint_speed_deg_s")]
        public float JointSpeedDegS { get; set; }
        
        [YamlMember(Alias = "joint_accel_deg_s2")]
        public float JointAccelDegS2 { get; set; }
        
        // Additional properties for better compatibility
        public float LinearSpeed { get; set; }
        public float AngularSpeed { get; set; }
        public float Acceleration { get; set; }
        public float BlendRadius { get; set; }
        public string MotionType { get; set; }
        public string CoordinateFrame { get; set; }

        public MotionParameters()
        {
            // Default values from the YAML example
            ApproachDistanceMm = 120.0f;
            MotionHeightMm = 120.0f;
            PathWidthMm = 80.0f;
            PathDepthMm = 60.0f;
            LinearSpeedMmS = 40.0f;
            AccelerationMmS2 = 80.0f;
            BlendOption = "RADIUS";
            BlendType = "INTENDED";
            
            // Initialize joint motion parameters
            JointSpeedDegS = 20.0f;
            JointAccelDegS2 = 40.0f;
            
            // Initialize additional properties
            LinearSpeed = 0.5f;
            AngularSpeed = 1.0f;
            Acceleration = 1.2f;
            BlendRadius = 0.1f;
            MotionType = "linear";
            CoordinateFrame = "base";
        }

        /// <summary>
        /// Validates the motion parameters
        /// </summary>
        public bool Validate()
        {
            if (ApproachDistanceMm < 0)
                return false;

            if (MotionHeightMm < 0)
                return false;

            if (LinearSpeedMmS <= 0)
                return false;

            if (AccelerationMmS2 <= 0)
                return false;

            if (string.IsNullOrEmpty(BlendOption))
                return false;

            if (string.IsNullOrEmpty(BlendType))
                return false;

            return true;
        }

        /// <summary>
        /// Creates a copy of the parameters
        /// </summary>
        public MotionParameters Clone()
        {
            return new MotionParameters
            {
                ApproachDistanceMm = this.ApproachDistanceMm,
                MotionHeightMm = this.MotionHeightMm,
                PathWidthMm = this.PathWidthMm,
                PathDepthMm = this.PathDepthMm,
                LinearSpeedMmS = this.LinearSpeedMmS,
                AccelerationMmS2 = this.AccelerationMmS2,
                BlendOption = this.BlendOption,
                BlendType = this.BlendType,
                JointSpeedDegS = this.JointSpeedDegS,
                JointAccelDegS2 = this.JointAccelDegS2,
                LinearSpeed = this.LinearSpeed,
                AngularSpeed = this.AngularSpeed,
                Acceleration = this.Acceleration,
                BlendRadius = this.BlendRadius,
                MotionType = this.MotionType,
                CoordinateFrame = this.CoordinateFrame
            };
        }
    }
}