using System;
using UnityEngine;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Represents a 3D position in millimeters
    /// </summary>
    [Serializable]
    public class PositionData
    {
        [YamlMember(Alias = "x")]
        public float X { get; set; }
        
        [YamlMember(Alias = "y")]
        public float Y { get; set; }
        
        [YamlMember(Alias = "z")]
        public float Z { get; set; }

        public PositionData()
        {
            X = 0f;
            Y = 0f;
            Z = 0f;
        }

        public PositionData(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>
        /// Creates a PositionData from Unity Vector3 (meters)
        /// </summary>
        public static PositionData FromVector3(Vector3 position)
        {
            return new PositionData(
                position.x * 1000f,  // Convert m to mm
                position.y * 1000f,
                position.z * 1000f
            );
        }

        /// <summary>
        /// Converts to Unity Vector3 (meters)
        /// </summary>
        public Vector3 ToVector3()
        {
            return new Vector3(
                X / 1000f,  // Convert mm to m
                Y / 1000f,
                Z / 1000f
            );
        }

        /// <summary>
        /// Validates the position data
        /// </summary>
        public bool Validate()
        {
            // Check for NaN or Infinity
            if (float.IsNaN(X) || float.IsInfinity(X))
                return false;
            if (float.IsNaN(Y) || float.IsInfinity(Y))
                return false;
            if (float.IsNaN(Z) || float.IsInfinity(Z))
                return false;

            return true;
        }

        /// <summary>
        /// Creates a copy of the position data
        /// </summary>
        public PositionData Clone()
        {
            return new PositionData(X, Y, Z);
        }

        /// <summary>
        /// Calculates the distance to another position (in mm)
        /// </summary>
        public float DistanceTo(PositionData other)
        {
            if (other == null)
                return 0f;

            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;

            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// Checks if two positions are approximately equal
        /// </summary>
        public bool ApproximatelyEquals(PositionData other, float tolerance = 0.1f)
        {
            if (other == null)
                return false;

            return Mathf.Abs(X - other.X) <= tolerance &&
                   Mathf.Abs(Y - other.Y) <= tolerance &&
                   Mathf.Abs(Z - other.Z) <= tolerance;
        }

        public override string ToString()
        {
            return $"({X:F2}, {Y:F2}, {Z:F2})mm";
        }
    }
}