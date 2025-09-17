using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using System.Collections;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Direct bridge to ROS2 using ROS-TCP-Endpoint (not unity_bridge_node)
    /// This requires ros_tcp_endpoint to be running in the Docker container
    /// </summary>
    public class ROS2DirectBridge : MonoBehaviour
    {
        [Header("Connection Settings")]
        [SerializeField] private string rosIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private float connectionCheckInterval = 2f;
        
        [Header("Components to Enable")]
        [SerializeField] private bool enablePointCloudSubscriber = true;
        [SerializeField] private bool enableRobotController = true;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private float lastConnectionCheck = 0;
        
        private ROSConnection ros;
        private ROS2PointCloudSubscriber pointCloudSubscriber;
        
        void Start()
        {
            SetupROSConnection();
            SetupComponents();
            StartCoroutine(ConnectionMonitor());
        }
        
        void SetupROSConnection()
        {
            Debug.Log("[ROS2DirectBridge] Setting up ROS connection...");
            
            // Get or create ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            
            // Configure connection
            ros.RosIPAddress = rosIP;
            ros.RosPort = rosPort;
            
            Debug.Log($"[ROS2DirectBridge] ROS connection configured:");
            Debug.Log($"  - IP: {ros.RosIPAddress}");
            Debug.Log($"  - Port: {ros.RosPort}");
            Debug.Log($"  - Protocol: ROS2");
        }
        
        void SetupComponents()
        {
            if (enablePointCloudSubscriber)
            {
                // Check if point cloud subscriber exists
                pointCloudSubscriber = GetComponent<ROS2PointCloudSubscriber>();
                if (pointCloudSubscriber == null)
                {
                    pointCloudSubscriber = gameObject.AddComponent<ROS2PointCloudSubscriber>();
                    Debug.Log("[ROS2DirectBridge] Added ROS2PointCloudSubscriber component");
                }
            }
            
            if (enableRobotController)
            {
                // Add robot controller if needed
                // var robotController = GetComponent<RobotControlManager>();
                // if (robotController == null) { ... }
            }
        }
        
        IEnumerator ConnectionMonitor()
        {
            while (true)
            {
                yield return new WaitForSeconds(connectionCheckInterval);
                
                // Check connection status
                if (ros != null)
                {
                    isConnected = ros.HasConnectionThread;
                    lastConnectionCheck = Time.time;
                    
                    if (!isConnected)
                    {
                        Debug.LogWarning("[ROS2DirectBridge] Not connected to ROS. Check if ros_tcp_endpoint is running.");
                    }
                }
            }
        }
        
        void OnGUI()
        {
            int y = 10;
            int width = 800;
            int height = 320;
            
            GUI.Box(new Rect(10, y, width, height), "ROS2 Direct Connection Instructions");
            y += 30;
            
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.wordWrap = true;
            
            GUI.Label(new Rect(20, y, width - 40, 40), 
                "This uses ROS-TCP-Endpoint for direct ROS2 communication (Alternative to unity_bridge_node)", 
                labelStyle);
            y += 45;
            
            GUI.Label(new Rect(20, y, width - 40, 20), 
                $"Status: {(isConnected ? "CONNECTED" : "DISCONNECTED")} to {rosIP}:{rosPort}", 
                labelStyle);
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 40, 20), "Option 1: Use ros_tcp_endpoint (if installed):", labelStyle);
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "docker exec -it smart1 bash");
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "source /opt/ros/humble/setup.bash");
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "ros2 run ros_tcp_endpoint default_server_endpoint --ros-args -p ROS_IP:=0.0.0.0");
            y += 30;
            
            GUI.Label(new Rect(20, y, width - 40, 20), "Option 2: Use unity_bridge_node (custom TCP bridge):", labelStyle);
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "cd ~/smart_ws && source install/setup.bash");
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "ros2 launch smart_teaching smart_teaching.launch.py");
            y += 30;
            
            GUI.Label(new Rect(20, y, width - 40, 40), 
                "Note: If using unity_bridge_node, use UnityTCPClient component instead of this.", 
                labelStyle);
        }
    }
}