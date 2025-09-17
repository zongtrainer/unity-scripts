using UnityEngine;
using Unity.Robotics.ROSTCPConnector;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// Simple test script to verify compilation
    /// </summary>
    public class CompileTest : MonoBehaviour
    {
        void Start()
        {
            // Test that we can access ROSConnection correctly
            var ros = ROSConnection.GetOrCreateInstance();
            
            // Test available properties
            Debug.Log($"ROS IP: {ros.RosIPAddress}");
            Debug.Log($"ROS Port: {ros.RosPort}");
            Debug.Log($"Connect on Start: {ros.ConnectOnStart}");
            Debug.Log($"Has Connection Thread: {ros.HasConnectionThread}");
            
            // Test subscription manager
            var manager = ROS2SubscriptionManager.Instance;
            Debug.Log($"Subscription Manager Created: {manager != null}");
            
            // Test connection config
            var config = GetComponent<ROS2ConnectionConfig>();
            if (config != null)
            {
                Debug.Log($"Connection Config: {config.ConnectionStatus}");
            }
        }
    }
}