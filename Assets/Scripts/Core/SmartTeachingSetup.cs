using UnityEngine;
using Unity.Robotics.ROSTCPConnector;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Main setup script for Smart Teaching Unity project
    /// Configures TCP connection to ROS2 unity_bridge_node
    /// </summary>
    public class SmartTeachingSetup : MonoBehaviour
    {
        [Header("Connection Mode")]
        [SerializeField] private bool useTCPBridge = true; // Use custom TCP bridge instead of ROS-TCP-Connector
        
        [Header("TCP Bridge Settings")]
        [SerializeField] private string tcpBridgeIP = "127.0.0.1";
        [SerializeField] private int tcpBridgePort = 10000;
        
        [Header("Components")]
        [SerializeField] private GameObject tcpBridgePrefab;
        
        void Awake()
        {
            SetupConnection();
        }
        
        void SetupConnection()
        {
            if (useTCPBridge)
            {
                SetupTCPBridge();
            }
            else
            {
                SetupROSTCPConnector();
            }
        }
        
        void SetupTCPBridge()
        {
            // Check if TCP client exists
            var tcpClient = FindFirstObjectByType<UnityTCPClient>();
            if (tcpClient == null)
            {
                // Create TCP Bridge GameObject
                GameObject tcpBridge = new GameObject("TCP Bridge");
                
                // Add UnityTCPClient component
                tcpClient = tcpBridge.AddComponent<UnityTCPClient>();
                
                // Add Point Cloud Visualizer
                var visualizer = tcpBridge.AddComponent<TCPPointCloudVisualizer>();
                
                // Add Main Thread Dispatcher
                GameObject dispatcher = new GameObject("MainThreadDispatcher");
                dispatcher.AddComponent<UnityMainThreadDispatcher>();
                
                Debug.Log("[SmartTeachingSetup] Created TCP Bridge components");
            }
            
            Debug.Log($"[SmartTeachingSetup] TCP Bridge configured for {tcpBridgeIP}:{tcpBridgePort}");
            Debug.Log("[SmartTeachingSetup] Make sure unity_bridge_node is running in smart1 container:");
            Debug.Log("  docker exec -it smart1 bash");
            Debug.Log("  cd ~/smart_ws");
            Debug.Log("  source install/setup.bash");
            Debug.Log("  ros2 launch smart_teaching smart_teaching.launch.py");
        }
        
        void SetupROSTCPConnector()
        {
            // Original ROS-TCP-Connector setup (kept for compatibility)
            var rosConnection = ROSConnection.GetOrCreateInstance();
            rosConnection.RosIPAddress = "127.0.0.1";
            rosConnection.RosPort = 10000;
            
            Debug.Log("[SmartTeachingSetup] ROS-TCP-Connector configured");
        }
        
        void OnGUI()
        {
            // Connection instructions
            int y = 10;
            int width = 700;
            int height = 280;
            
            GUI.Box(new Rect(10, y, width, height), "Smart Teaching - ROS2 Connection Setup");
            y += 30;
            
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.wordWrap = true;
            
            GUI.Label(new Rect(20, y, width - 40, 40), 
                "This project uses a custom TCP bridge (unity_bridge_node) for ROS2 communication.", 
                labelStyle);
            y += 45;
            
            GUI.Label(new Rect(20, y, width - 40, 20), "1. Start the Docker container:", labelStyle);
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "docker start smart1");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 40, 20), "2. Launch the ROS2 nodes:", labelStyle);
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "docker exec -it smart1 bash");
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "cd ~/smart_ws && source install/setup.bash");
            y += 20;
            GUI.TextField(new Rect(40, y, width - 60, 20), "ros2 launch smart_teaching smart_teaching.launch.py");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 40, 20), "3. Press Play in Unity Editor", labelStyle);
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 40, 40), 
                $"Connection: {(useTCPBridge ? "TCP Bridge" : "ROS-TCP-Connector")} on {tcpBridgeIP}:{tcpBridgePort}", 
                labelStyle);
        }
    }
}