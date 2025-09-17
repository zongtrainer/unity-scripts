using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;

// TimeMsg와 DurationMsg는 HandwrittenMessages에 정의되어 있음
using TimeMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.TimeMsg;
using DurationMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.DurationMsg;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Message compatibility and conversion utilities
    /// </summary>
    public static class MessageCompatibility
    {
        // Coordinate conversion utilities
        public static Vector3 ROSToUnity(Vector3 rosVector)
        {
            // ROS: X-forward, Y-left, Z-up
            // Unity: X-right, Y-up, Z-forward
            return new Vector3(-rosVector.y, rosVector.z, rosVector.x);
        }
        
        public static Vector3 UnityToROS(Vector3 unityVector)
        {
            return new Vector3(unityVector.z, -unityVector.x, unityVector.y);
        }
        
        public static Quaternion ROSToUnity(Quaternion rosQuat)
        {
            return new Quaternion(-rosQuat.y, rosQuat.z, rosQuat.x, rosQuat.w);
        }
        
        public static Quaternion UnityToROS(Quaternion unityQuat)
        {
            return new Quaternion(unityQuat.z, -unityQuat.x, unityQuat.y, unityQuat.w);
        }
        
        // Helper to create current timestamp
        public static TimeMsg GetCurrentTime()
        {
            var now = System.DateTime.UtcNow;
            var epoch = new System.DateTime(1970, 1, 1, 0, 0, 0, System.DateTimeKind.Utc);
            var timestamp = (now - epoch).TotalSeconds;
            
            return new TimeMsg
            {
                sec = (int)timestamp,
                nanosec = (uint)((timestamp % 1) * 1e9)
            };
        }
        
        // Helper to create duration
        public static DurationMsg CreateDuration(float seconds)
        {
            return new DurationMsg
            {
                sec = (int)seconds,
                nanosec = (uint)((seconds % 1) * 1e9)
            };
        }
    }
}
