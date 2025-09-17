using System;
using UnityEngine;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Represents a single waypoint in a motion path
    /// Supports both IK (cartesian) and FK (joint) coordinates
    /// </summary>
    [Serializable]
    public class Waypoint
    {
        [YamlMember(Alias = "id")]
        public int Id { get; set; }
        
        [YamlMember(Alias = "type")]
        public string Type { get; set; } // "cartesian" or "joint"
        
        [YamlMember(Alias = "pose")]
        public PoseData Pose { get; set; } // IK (Cartesian) position
        
        [YamlMember(Alias = "joint_angles")]
        public float[] JointAngles { get; set; } // FK (Joint) angles in degrees
        
        [YamlMember(Alias = "speed")]
        public float Speed { get; set; }
        
        [YamlMember(Alias = "blend_radius")]
        public float BlendRadius { get; set; }

        public Waypoint()
        {
            Type = "joint"; // Default to FK coordinates
            Pose = new PoseData();
            JointAngles = new float[6]; // 6-DOF robot
            Speed = 40.0f;
            BlendRadius = 10.0f;
        }

        /// <summary>
        /// Validates the waypoint data
        /// </summary>
        public bool Validate()
        {
            if (Id < 0)
                return false;

            if (string.IsNullOrEmpty(Type))
                return false;

            if (Speed <= 0)
                return false;

            if (BlendRadius < 0)
                return false;

            // Validate based on type
            if (Type == "joint")
            {
                // For FK, we need valid joint angles
                if (JointAngles == null || JointAngles.Length != 6)
                    return false;
            }
            else if (Type == "cartesian")
            {
                // For IK, we need valid pose data
                if (Pose == null || !Pose.Validate())
                    return false;
            }
            else
            {
                return false; // Unknown type
            }

            return true;
        }

        /// <summary>
        /// Converts the waypoint position to Unity Vector3 (meters)
        /// </summary>
        public Vector3 GetPositionInMeters()
        {
            if (Pose == null || Pose.Position == null)
                return Vector3.zero;

            return new Vector3(
                Pose.Position.X / 1000f,  // Convert mm to m
                Pose.Position.Y / 1000f,
                Pose.Position.Z / 1000f
            );
        }

        /// <summary>
        /// Converts the waypoint orientation to Unity Quaternion
        /// </summary>
        public Quaternion GetRotation()
        {
            if (Pose == null || Pose.Orientation == null)
                return Quaternion.identity;

            return Quaternion.Euler(
                Pose.Orientation.Rx,
                Pose.Orientation.Ry,
                Pose.Orientation.Rz
            );
        }

        /// <summary>
        /// Sets the position from Unity Vector3 (meters)
        /// </summary>
        public void SetPositionFromMeters(Vector3 position)
        {
            if (Pose == null)
                Pose = new PoseData();

            if (Pose.Position == null)
                Pose.Position = new PositionData();

            Pose.Position.X = position.x * 1000f;  // Convert m to mm
            Pose.Position.Y = position.y * 1000f;
            Pose.Position.Z = position.z * 1000f;
        }

        /// <summary>
        /// Sets the orientation from Unity Quaternion
        /// </summary>
        public void SetRotation(Quaternion rotation)
        {
            if (Pose == null)
                Pose = new PoseData();

            if (Pose.Orientation == null)
                Pose.Orientation = new OrientationData();

            Vector3 euler = rotation.eulerAngles;
            Pose.Orientation.Rx = euler.x;
            Pose.Orientation.Ry = euler.y;
            Pose.Orientation.Rz = euler.z;
        }

        /// <summary>
        /// Sets joint angles from an array (in degrees)
        /// </summary>
        public void SetJointAngles(float[] angles)
        {
            if (angles != null && angles.Length == 6)
            {
                JointAngles = new float[6];
                Array.Copy(angles, JointAngles, 6);
                Type = "joint"; // Automatically set type to joint
            }
        }

        /// <summary>
        /// Gets joint angles as an array (in degrees)
        /// </summary>
        public float[] GetJointAngles()
        {
            if (JointAngles == null)
                return new float[6];
            return (float[])JointAngles.Clone();
        }

        /// <summary>
        /// Creates a copy of the waypoint
        /// </summary>
        public Waypoint Clone()
        {
            return new Waypoint
            {
                Id = this.Id,
                Type = this.Type,
                Pose = this.Pose?.Clone(),
                JointAngles = this.JointAngles != null ? (float[])this.JointAngles.Clone() : null,
                Speed = this.Speed,
                BlendRadius = this.BlendRadius
            };
        }
    }
}