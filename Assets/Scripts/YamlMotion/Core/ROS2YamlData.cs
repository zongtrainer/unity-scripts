using System;
using System.Collections.Generic;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// ROS2-compatible YAML data structure
    /// Directly serializes to the format expected by motion_gui_runner.py
    /// </summary>
    [Serializable]
    public class ROS2YamlData
    {
        [YamlMember(Alias = "motions")]
        public List<ROS2MotionDefinition> Motions { get; set; }

        public ROS2YamlData()
        {
            Motions = new List<ROS2MotionDefinition>();
        }

        /// <summary>
        /// Convert from Unity YamlMotionData to ROS2-compatible format
        /// </summary>
        public static ROS2YamlData FromUnityData(YamlMotionData unityData)
        {
            var ros2Data = new ROS2YamlData();
            
            if (unityData?.Motions != null)
            {
                foreach (var unityMotion in unityData.Motions)
                {
                    var ros2Motion = ROS2MotionDefinition.FromUnityMotion(unityMotion);
                    ros2Data.Motions.Add(ros2Motion);
                }
            }
            
            return ros2Data;
        }
    }

    /// <summary>
    /// ROS2-compatible motion definition
    /// </summary>
    [Serializable]
    public class ROS2MotionDefinition
    {
        [YamlMember(Alias = "name")]
        public string Name { get; set; }
        
        [YamlMember(Alias = "motion_type")]
        public string MotionType { get; set; }
        
        [YamlMember(Alias = "execution_mode")]
        public string ExecutionMode { get; set; }
        
        [YamlMember(Alias = "coordinate_frame")]
        public string CoordinateFrame { get; set; }
        
        [YamlMember(Alias = "parameters")]
        public ROS2MotionParameters Parameters { get; set; }
        
        [YamlMember(Alias = "waypoints")]
        public List<ROS2Waypoint> Waypoints { get; set; }

        public ROS2MotionDefinition()
        {
            Waypoints = new List<ROS2Waypoint>();
            Parameters = new ROS2MotionParameters();
            CoordinateFrame = "robot_base_frame";
            MotionType = "pb_add_path";
            ExecutionMode = "pb_add";
        }

        /// <summary>
        /// Convert from Unity MotionDefinition to ROS2-compatible format
        /// </summary>
        public static ROS2MotionDefinition FromUnityMotion(MotionDefinition unityMotion)
        {
            // Check if this is a joint (FK) motion based on waypoints
            bool isJointMotion = false;
            if (unityMotion.Waypoints != null && unityMotion.Waypoints.Count > 0)
            {
                isJointMotion = unityMotion.Waypoints[0].Type == "joint";
            }

            var ros2Motion = new ROS2MotionDefinition
            {
                Name = unityMotion.Name ?? (isJointMotion ? "joint_from_pendant" : "smooth_path"),
                MotionType = isJointMotion ? "joint_path" : (unityMotion.MotionType ?? "pb_add_path"),
                ExecutionMode = isJointMotion ? "j_add" : (unityMotion.ExecutionMode ?? "pb_add"),
                CoordinateFrame = unityMotion.CoordinateFrame ?? "robot_base_frame",
                Parameters = isJointMotion ? 
                    ROS2MotionParameters.ForJointMotion() : 
                    ROS2MotionParameters.FromUnityParameters(unityMotion.Parameters)
            };

            if (unityMotion.Waypoints != null)
            {
                foreach (var unityWaypoint in unityMotion.Waypoints)
                {
                    var ros2Waypoint = ROS2Waypoint.FromUnityWaypoint(unityWaypoint);
                    ros2Motion.Waypoints.Add(ros2Waypoint);
                }
            }

            return ros2Motion;
        }
    }

    /// <summary>
    /// ROS2-compatible motion parameters
    /// </summary>
    [Serializable]
    public class ROS2MotionParameters
    {
        // For FK (joint) motion parameters
        [YamlMember(Alias = "joint_speed_deg_s", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? JointSpeedDegS { get; set; }
        
        [YamlMember(Alias = "joint_accel_deg_s2", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? JointAccelDegS2 { get; set; }
        
        // For IK (cartesian) motion parameters
        [YamlMember(Alias = "approach_distance_mm", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? ApproachDistanceMm { get; set; }
        
        [YamlMember(Alias = "motion_height_mm", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? MotionHeightMm { get; set; }
        
        [YamlMember(Alias = "path_width_mm", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? PathWidthMm { get; set; }
        
        [YamlMember(Alias = "path_depth_mm", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? PathDepthMm { get; set; }
        
        [YamlMember(Alias = "linear_speed_mm_s", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? LinearSpeedMmS { get; set; }
        
        [YamlMember(Alias = "acceleration_mm_s2", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float? AccelerationMmS2 { get; set; }
        
        // Common parameters for both FK and IK
        [YamlMember(Alias = "blend_option")]
        public string BlendOption { get; set; }
        
        [YamlMember(Alias = "blend_type")]
        public string BlendType { get; set; }

        public ROS2MotionParameters()
        {
            BlendOption = "RADIUS";
            BlendType = "INTENDED";
        }

        /// <summary>
        /// Create parameters for FK (joint) motion
        /// </summary>
        public static ROS2MotionParameters ForJointMotion()
        {
            return new ROS2MotionParameters
            {
                JointSpeedDegS = 20.0f,
                JointAccelDegS2 = 40.0f,
                BlendOption = "RADIUS",
                BlendType = "INTENDED",
                // Don't set cartesian parameters for joint motion
                ApproachDistanceMm = null,
                MotionHeightMm = null,
                PathWidthMm = null,
                PathDepthMm = null,
                LinearSpeedMmS = null,
                AccelerationMmS2 = null
            };
        }

        /// <summary>
        /// Convert from Unity MotionParameters to ROS2-compatible format
        /// </summary>
        public static ROS2MotionParameters FromUnityParameters(MotionParameters unityParams)
        {
            if (unityParams == null)
                return ForJointMotion(); // Default to joint motion parameters

            return new ROS2MotionParameters
            {
                ApproachDistanceMm = unityParams.ApproachDistanceMm,
                MotionHeightMm = unityParams.MotionHeightMm,
                PathWidthMm = unityParams.PathWidthMm,
                PathDepthMm = unityParams.PathDepthMm,
                LinearSpeedMmS = unityParams.LinearSpeedMmS,
                AccelerationMmS2 = unityParams.AccelerationMmS2,
                BlendOption = unityParams.BlendOption ?? "RADIUS",
                BlendType = unityParams.BlendType ?? "INTENDED",
                // FK parameters not set here - use ForJointMotion() for FK
                JointSpeedDegS = null,
                JointAccelDegS2 = null
            };
        }
    }

    /// <summary>
    /// ROS2-compatible waypoint
    /// </summary>
    [Serializable]
    public class ROS2Waypoint
    {
        [YamlMember(Alias = "id")]
        public int Id { get; set; }
        
        [YamlMember(Alias = "type")]
        public string Type { get; set; }
        
        // For FK (joint) waypoints - using "joints" to match fk_test_motion_v1.yaml format
        [YamlMember(Alias = "joints", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public float[] Joints { get; set; }
        
        // For IK (cartesian) waypoints
        [YamlMember(Alias = "pose", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
        public ROS2Pose Pose { get; set; }
        
        [YamlMember(Alias = "speed")]
        public float Speed { get; set; }
        
        [YamlMember(Alias = "blend_radius")]
        public float BlendRadius { get; set; }

        public ROS2Waypoint()
        {
            Type = "joint"; // Default to joint type for FK
            Speed = 20.0f;  // Match FK reference file
            BlendRadius = 10.0f;
        }

        /// <summary>
        /// Convert from Unity Waypoint to ROS2-compatible format
        /// </summary>
        public static ROS2Waypoint FromUnityWaypoint(Waypoint unityWaypoint)
        {
            if (unityWaypoint == null)
                return new ROS2Waypoint();

            var ros2Waypoint = new ROS2Waypoint
            {
                Id = unityWaypoint.Id,
                Type = unityWaypoint.Type ?? "joint",
                Speed = unityWaypoint.Speed,
                BlendRadius = unityWaypoint.BlendRadius
            };

            // Handle FK (joint) waypoints
            if (unityWaypoint.Type == "joint" && unityWaypoint.JointAngles != null)
            {
                // Format joint angles with 2 decimal places to match FK reference
                ros2Waypoint.Joints = new float[unityWaypoint.JointAngles.Length];
                for (int i = 0; i < unityWaypoint.JointAngles.Length; i++)
                {
                    ros2Waypoint.Joints[i] = (float)Math.Round(unityWaypoint.JointAngles[i], 4);
                }
                ros2Waypoint.Pose = null; // Don't include pose for joint waypoints
            }
            // Handle IK (cartesian) waypoints
            else if (unityWaypoint.Type == "cartesian" && unityWaypoint.Pose != null)
            {
                ros2Waypoint.Pose = ROS2Pose.FromUnityPose(unityWaypoint.Pose);
                ros2Waypoint.Joints = null; // Don't include joints for cartesian waypoints
            }
            // Default to joint type with empty joint angles if not specified properly
            else
            {
                ros2Waypoint.Type = "joint";
                ros2Waypoint.Joints = new float[] { 0f, 0f, 0f, 0f, 0f, 0f };
                ros2Waypoint.Pose = null;
            }

            return ros2Waypoint;
        }
    }

    /// <summary>
    /// ROS2-compatible pose with inline dictionary format
    /// </summary>
    [Serializable]
    public class ROS2Pose
    {
        [YamlMember(Alias = "position")]
        public Dictionary<string, float> Position { get; set; }
        
        [YamlMember(Alias = "orientation")]
        public Dictionary<string, float> Orientation { get; set; }

        public ROS2Pose()
        {
            Position = new Dictionary<string, float> { { "x", 0f }, { "y", 0f }, { "z", 0f } };
            Orientation = new Dictionary<string, float> { { "rx", 0f }, { "ry", 0f }, { "rz", 0f } };
        }

        /// <summary>
        /// Convert from Unity PoseData to ROS2-compatible format
        /// </summary>
        public static ROS2Pose FromUnityPose(PoseData unityPose)
        {
            var ros2Pose = new ROS2Pose();

            if (unityPose?.Position != null)
            {
                // Ensure values are floats with decimal notation
                ros2Pose.Position["x"] = (float)Math.Round(unityPose.Position.X, 2);
                ros2Pose.Position["y"] = (float)Math.Round(unityPose.Position.Y, 2);
                ros2Pose.Position["z"] = (float)Math.Round(unityPose.Position.Z, 2);
            }

            if (unityPose?.Orientation != null)
            {
                ros2Pose.Orientation["rx"] = (float)Math.Round(unityPose.Orientation.Rx, 2);
                ros2Pose.Orientation["ry"] = (float)Math.Round(unityPose.Orientation.Ry, 2);
                ros2Pose.Orientation["rz"] = (float)Math.Round(unityPose.Orientation.Rz, 2);
            }

            return ros2Pose;
        }

        /// <summary>
        /// Set position from Unity coordinates (converts Unity meters to robot millimeters)
        /// </summary>
        public void SetPositionFromUnity(UnityEngine.Vector3 unityPosition)
        {
            // Convert Unity coordinates to robot coordinates
            // Unity Y is up, robot Z is up
            // Unity uses meters, robot uses millimeters
            Position["x"] = (float)Math.Round(unityPosition.x * 1000f, 2);  // Unity X to Robot X
            Position["y"] = (float)Math.Round(unityPosition.z * 1000f, 2);  // Unity Z to Robot Y
            Position["z"] = (float)Math.Round(unityPosition.y * 1000f, 2);  // Unity Y to Robot Z
        }

        /// <summary>
        /// Set orientation from Unity rotation (converts Unity euler to robot euler)
        /// </summary>
        public void SetOrientationFromUnity(UnityEngine.Quaternion unityRotation)
        {
            var euler = unityRotation.eulerAngles;
            
            // Convert Unity euler angles to robot euler angles
            // This may need adjustment based on robot coordinate conventions
            Orientation["rx"] = (float)Math.Round(euler.x, 2);
            Orientation["ry"] = (float)Math.Round(euler.y, 2);
            Orientation["rz"] = (float)Math.Round(euler.z, 2);
        }
    }
}