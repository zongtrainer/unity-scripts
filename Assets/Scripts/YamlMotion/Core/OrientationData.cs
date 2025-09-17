using System;
using UnityEngine;
using YamlDotNet.Serialization;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Represents orientation in Euler angles (degrees)
    /// </summary>
    [Serializable]
    public class OrientationData
    {
        [YamlMember(Alias = "rx")]
        public float Rx { get; set; }
        
        [YamlMember(Alias = "ry")]
        public float Ry { get; set; }
        
        [YamlMember(Alias = "rz")]
        public float Rz { get; set; }

        public OrientationData()
        {
            Rx = 0f;
            Ry = 0f;
            Rz = 0f;
        }

        public OrientationData(float rx, float ry, float rz)
        {
            Rx = rx;
            Ry = ry;
            Rz = rz;
        }

        /// <summary>
        /// Creates an OrientationData from Unity Quaternion
        /// </summary>
        public static OrientationData FromQuaternion(Quaternion rotation)
        {
            Vector3 euler = rotation.eulerAngles;
            return new OrientationData(euler.x, euler.y, euler.z);
        }

        /// <summary>
        /// Creates an OrientationData from Unity Vector3 (Euler angles)
        /// </summary>
        public static OrientationData FromEuler(Vector3 euler)
        {
            return new OrientationData(euler.x, euler.y, euler.z);
        }

        /// <summary>
        /// Converts to Unity Quaternion
        /// </summary>
        public Quaternion ToQuaternion()
        {
            return Quaternion.Euler(Rx, Ry, Rz);
        }

        /// <summary>
        /// Converts to Unity Vector3 (Euler angles)
        /// </summary>
        public Vector3 ToEuler()
        {
            return new Vector3(Rx, Ry, Rz);
        }

        /// <summary>
        /// Validates the orientation data
        /// </summary>
        public bool Validate()
        {
            // Check for NaN or Infinity
            if (float.IsNaN(Rx) || float.IsInfinity(Rx))
                return false;
            if (float.IsNaN(Ry) || float.IsInfinity(Ry))
                return false;
            if (float.IsNaN(Rz) || float.IsInfinity(Rz))
                return false;

            return true;
        }

        /// <summary>
        /// Normalizes the angles to 0-360 range
        /// </summary>
        public void Normalize()
        {
            Rx = NormalizeAngle(Rx);
            Ry = NormalizeAngle(Ry);
            Rz = NormalizeAngle(Rz);
        }

        private float NormalizeAngle(float angle)
        {
            angle = angle % 360f;
            if (angle < 0)
                angle += 360f;
            return angle;
        }

        /// <summary>
        /// Creates a copy of the orientation data
        /// </summary>
        public OrientationData Clone()
        {
            return new OrientationData(Rx, Ry, Rz);
        }

        /// <summary>
        /// Checks if two orientations are approximately equal
        /// </summary>
        public bool ApproximatelyEquals(OrientationData other, float tolerance = 0.1f)
        {
            if (other == null)
                return false;

            // Normalize angles for comparison
            float rx1 = NormalizeAngle(Rx);
            float ry1 = NormalizeAngle(Ry);
            float rz1 = NormalizeAngle(Rz);
            
            float rx2 = NormalizeAngle(other.Rx);
            float ry2 = NormalizeAngle(other.Ry);
            float rz2 = NormalizeAngle(other.Rz);

            return Mathf.Abs(rx1 - rx2) <= tolerance &&
                   Mathf.Abs(ry1 - ry2) <= tolerance &&
                   Mathf.Abs(rz1 - rz2) <= tolerance;
        }

        public override string ToString()
        {
            return $"({Rx:F2}°, {Ry:F2}°, {Rz:F2}°)";
        }
    }
}