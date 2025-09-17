using System;
using UnityEngine;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Wrapper for ROS message types to provide compatibility layer
    /// This allows the system to work with or without ROS-TCP-Connector
    /// </summary>
    
    // Define local message types for when ROS-TCP-Connector is not available
    // These match the structure expected by the DataSerializer
    
    #region Local Message Types (Fallback)
    
    [Serializable]
    public struct LocalPointCloud2Msg
    {
        public LocalHeader header;
        public uint height;
        public uint width;
        public LocalPointField[] fields;
        public bool is_bigendian;
        public uint point_step;
        public uint row_step;
        public byte[] data;
        public bool is_dense;
    }
    
    [Serializable]
    public struct LocalHeader
    {
        public uint seq;
        public LocalTime stamp;
        public string frame_id;
    }
    
    [Serializable]
    public struct LocalTime
    {
        public uint secs;
        public uint nsecs;
    }
    
    [Serializable]
    public struct LocalPointField
    {
        public const byte INT8 = 1;
        public const byte UINT8 = 2;
        public const byte INT16 = 3;
        public const byte UINT16 = 4;
        public const byte INT32 = 5;
        public const byte UINT32 = 6;
        public const byte FLOAT32 = 7;
        public const byte FLOAT64 = 8;
        
        public string name;
        public uint offset;
        public byte datatype;
        public uint count;
    }
    
    [Serializable]
    public struct LocalImageMsg
    {
        public LocalHeader header;
        public uint height;
        public uint width;
        public string encoding;
        public byte is_bigendian;
        public uint step;
        public byte[] data;
    }
    
    [Serializable]
    public struct LocalPoseStamped
    {
        public LocalHeader header;
        public LocalPose pose;
    }
    
    [Serializable]
    public struct LocalPose
    {
        public LocalPoint position;
        public LocalQuaternion orientation;
    }
    
    [Serializable]
    public struct LocalPoint
    {
        public double x;
        public double y;
        public double z;
    }
    
    [Serializable]
    public struct LocalQuaternion
    {
        public double x;
        public double y;
        public double z;
        public double w;
    }
    
    [Serializable]
    public struct LocalJointTrajectory
    {
        public LocalHeader header;
        public string[] joint_names;
        public LocalJointTrajectoryPoint[] points;
    }
    
    [Serializable]
    public struct LocalJointTrajectoryPoint
    {
        public double[] positions;
        public double[] velocities;
        public double[] accelerations;
        public double[] effort;
        public LocalDuration time_from_start;
    }
    
    [Serializable]
    public struct LocalDuration
    {
        public int secs;
        public int nsecs;
    }
    
    #endregion
    
    /// <summary>
    /// Helper class for message conversion
    /// </summary>
    public static class MessageHelper
    {
        public static Vector3 ROSToUnity(Vector3 rosVector)
        {
            return new Vector3(-rosVector.y, rosVector.z, rosVector.x);
        }
        
        public static Vector3 UnityToROS(Vector3 unityVector)
        {
            return new Vector3(unityVector.z, -unityVector.x, unityVector.y);
        }
        
        public static Quaternion ROSToUnity(LocalQuaternion rosQuat)
        {
            return new Quaternion(
                (float)-rosQuat.y,
                (float)rosQuat.z,
                (float)rosQuat.x,
                (float)rosQuat.w
            );
        }
        
        public static LocalQuaternion UnityToROS(Quaternion unityQuat)
        {
            return new LocalQuaternion
            {
                x = unityQuat.z,
                y = -unityQuat.x,
                z = unityQuat.y,
                w = unityQuat.w
            };
        }
    }
}