using System;
using UnityEngine;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Robot state information
    /// </summary>
    [Serializable]
    public class RobotState
    {
        public bool isConnected;
        public bool isHomed;
        public bool isMoving;
        public bool isInError;
        public RobotMode currentMode;
        public Vector3 position;
        public Quaternion rotation;
        public float[] jointAngles;
        public float lastUpdateTime;
    }

    /// <summary>
    /// Motion waypoint for trajectory planning
    /// </summary>
    [Serializable]
    public class MotionWaypoint
    {
        public Vector3 position;
        public Quaternion rotation;
        public float speed = 100f;
        public MotionType motionType = MotionType.Linear;
        public float duration = 1f;
    }

    /// <summary>
    /// Robot operation mode
    /// </summary>
    public enum RobotMode
    {
        Manual,
        Auto,
        Remote,
        Emergency
    }

    /// <summary>
    /// Motion interpolation type
    /// </summary>
    public enum MotionType
    {
        Linear,
        Joint,
        Circular,
        Spline
    }

    /// <summary>
    /// DH parameter for robot kinematics
    /// </summary>
    [Serializable]
    public struct DHParameter
    {
        public float a;      // Link length
        public float alpha;  // Link twist (degrees)
        public float d;      // Link offset
        public float theta;  // Joint angle (degrees)
    }

    /// <summary>
    /// Joint limits configuration
    /// </summary>
    [Serializable]
    public struct JointLimits
    {
        public float min;    // Minimum angle (degrees)
        public float max;    // Maximum angle (degrees)
        public float maxVelocity;  // Maximum velocity (deg/s)
        public float maxAcceleration; // Maximum acceleration (deg/s²)
    }
}