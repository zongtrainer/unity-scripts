using System;
using System.Collections.Generic;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Defines a complete motion with its parameters and waypoints
    /// </summary>
    [Serializable]
    public class MotionDefinition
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
        public MotionParameters Parameters { get; set; }
        
        [YamlMember(Alias = "waypoints")]
        public List<Waypoint> Waypoints { get; set; }
        
        [YamlIgnore]
        public Dictionary<string, object> Metadata { get; set; }

        public MotionDefinition()
        {
            Waypoints = new List<Waypoint>();
            Parameters = new MotionParameters();
            CoordinateFrame = "robot_base_frame";
            MotionType = "pb_add_path";
            ExecutionMode = "pb_add";
            Metadata = new Dictionary<string, object>();
        }

        /// <summary>
        /// Validates the motion definition
        /// </summary>
        public bool Validate()
        {
            if (string.IsNullOrEmpty(Name))
                return false;

            if (string.IsNullOrEmpty(MotionType))
                return false;

            if (Waypoints == null || Waypoints.Count < 2)
                return false;

            if (Parameters == null)
                return false;

            return Parameters.Validate();
        }

        /// <summary>
        /// Gets the total distance of the motion path
        /// </summary>
        public float GetTotalDistance()
        {
            if (Waypoints == null || Waypoints.Count < 2)
                return 0f;

            float totalDistance = 0f;
            for (int i = 1; i < Waypoints.Count; i++)
            {
                var prev = Waypoints[i - 1];
                var curr = Waypoints[i];
                
                float dx = curr.Pose.Position.X - prev.Pose.Position.X;
                float dy = curr.Pose.Position.Y - prev.Pose.Position.Y;
                float dz = curr.Pose.Position.Z - prev.Pose.Position.Z;
                
                float distance = UnityEngine.Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                totalDistance += distance;
            }

            return totalDistance;
        }

        /// <summary>
        /// Estimates the total execution time
        /// </summary>
        public float EstimateExecutionTime()
        {
            if (Waypoints == null || Waypoints.Count < 2)
                return 0f;

            float totalTime = 0f;
            for (int i = 1; i < Waypoints.Count; i++)
            {
                var prev = Waypoints[i - 1];
                var curr = Waypoints[i];
                
                float dx = curr.Pose.Position.X - prev.Pose.Position.X;
                float dy = curr.Pose.Position.Y - prev.Pose.Position.Y;
                float dz = curr.Pose.Position.Z - prev.Pose.Position.Z;
                
                float distance = UnityEngine.Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                float speed = curr.Speed > 0 ? curr.Speed : Parameters.LinearSpeedMmS;
                
                if (speed > 0)
                    totalTime += distance / speed;
            }

            return totalTime;
        }
    }
}