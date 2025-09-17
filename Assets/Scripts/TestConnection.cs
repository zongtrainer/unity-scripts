using UnityEngine;
using SmartTeaching.Communication;
using SmartTeaching.Core;

public class TestConnection : MonoBehaviour
{
    private ROS2Bridge ros2Bridge;
    
    void Start()
    {
        Debug.Log("[TestConnection] Starting ROS2 connection test...");
        
        // Find or create ROS2Bridge
        ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
        if (ros2Bridge == null)
        {
            GameObject bridgeGO = new GameObject("TestROS2Bridge");
            ros2Bridge = bridgeGO.AddComponent<ROS2Bridge>();
        }
        
        // Subscribe to connection events
        ros2Bridge.OnConnectionStatusChanged += OnConnectionChanged;
        
        // Try to connect
        ros2Bridge.UpdateConnectionSettings("127.0.0.1", 10000);
    }
    
    void OnConnectionChanged(bool isConnected)
    {
        if (isConnected)
        {
            Debug.Log("[TestConnection] Successfully connected to ROS2!");
            ros2Bridge.PublishSystemStatus("Unity connected successfully");
        }
        else
        {
            Debug.LogWarning("[TestConnection] Failed to connect to ROS2");
        }
    }
    
    void OnDestroy()
    {
        if (ros2Bridge != null)
        {
            ros2Bridge.OnConnectionStatusChanged -= OnConnectionChanged;
        }
    }
}