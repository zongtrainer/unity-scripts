using UnityEngine;
using Unity.Robotics.ROSTCPConnector;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Test scene setup for point cloud visualization
    /// Creates all necessary components and provides switching between connection modes
    /// </summary>
    public class PointCloudTestScene : MonoBehaviour
    {
        public enum ConnectionMode
        {
            UnityBridgeNode,  // Custom TCP JSON bridge (port 10000)
            ROSTCPEndpoint,   // Standard ROS-TCP-Endpoint (port 10000)
            DirectTopics      // Direct topic subscription (requires endpoint)
        }
        
        [Header("Connection Mode")]
        [SerializeField] private ConnectionMode connectionMode = ConnectionMode.UnityBridgeNode;
        [SerializeField] private bool autoSetup = true;
        
        [Header("Connection Settings")]
        [SerializeField] private string serverIP = "127.0.0.1";
        [SerializeField] private int serverPort = 10000;
        
        [Header("Components")]
        private GameObject activeConnection;
        private Camera mainCamera;
        
        void Start()
        {
            if (autoSetup)
            {
                SetupScene();
                SetupConnection();
            }
        }
        
        void SetupScene()
        {
            // Setup camera
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGO = new GameObject("Main Camera");
                mainCamera = camGO.AddComponent<Camera>();
                camGO.tag = "MainCamera";
            }
            
            // Position camera for good view
            mainCamera.transform.position = new Vector3(0, 1.5f, -3);
            mainCamera.transform.rotation = Quaternion.Euler(15, 0, 0);
            mainCamera.backgroundColor = Color.black;
            mainCamera.nearClipPlane = 0.01f;
            mainCamera.farClipPlane = 100f;
            
            // Add lighting
            if (FindFirstObjectByType<Light>() == null)
            {
                GameObject lightGO = new GameObject("Directional Light");
                Light light = lightGO.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.0f;
                lightGO.transform.rotation = Quaternion.Euler(45, -30, 0);
            }
            
            // Add grid for reference
            CreateReferenceGrid();
        }
        
        void SetupConnection()
        {
            // Clean up previous connection
            if (activeConnection != null)
            {
                Destroy(activeConnection);
            }
            
            switch (connectionMode)
            {
                case ConnectionMode.UnityBridgeNode:
                    SetupUnityBridgeNode();
                    break;
                    
                case ConnectionMode.ROSTCPEndpoint:
                    SetupROSTCPEndpoint();
                    break;
                    
                case ConnectionMode.DirectTopics:
                    SetupDirectTopics();
                    break;
            }
        }
        
        void SetupUnityBridgeNode()
        {
            Debug.Log("[PointCloudTestScene] Setting up Unity Bridge Node connection");
            
            activeConnection = new GameObject("UnityBridgeNodeConnection");
            
            // Add TCP client
            var tcpClient = activeConnection.AddComponent<UnityTCPClient>();
            
            // Add visualizer
            var visualizer = activeConnection.AddComponent<TCPPointCloudVisualizer>();
            
            // Add main thread dispatcher
            GameObject dispatcher = new GameObject("MainThreadDispatcher");
            dispatcher.AddComponent<UnityMainThreadDispatcher>();
            
            Debug.Log("[PointCloudTestScene] Unity Bridge Node setup complete");
            Debug.Log("Run in Docker: ros2 launch smart_teaching smart_teaching.launch.py");
        }
        
        void SetupROSTCPEndpoint()
        {
            Debug.Log("[PointCloudTestScene] Setting up ROS-TCP-Endpoint connection");
            
            // Configure ROS connection
            var ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = serverIP;
            ros.RosPort = serverPort;
            
            activeConnection = new GameObject("ROSTCPEndpointConnection");
            activeConnection.AddComponent<ROS2DirectBridge>();
            
            Debug.Log("[PointCloudTestScene] ROS-TCP-Endpoint setup complete");
            Debug.Log("Run in Docker: ros2 run ros_tcp_endpoint default_server_endpoint --ros-args -p ROS_IP:=0.0.0.0");
        }
        
        void SetupDirectTopics()
        {
            Debug.Log("[PointCloudTestScene] Setting up Direct Topic Subscription");
            
            // Configure ROS connection
            var ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = serverIP;
            ros.RosPort = serverPort;
            
            activeConnection = new GameObject("DirectTopicConnection");
            activeConnection.AddComponent<ROS2PointCloudSubscriber>();
            
            Debug.Log("[PointCloudTestScene] Direct topic subscription setup complete");
            Debug.Log("Requires ros_tcp_endpoint running in Docker");
        }
        
        void CreateReferenceGrid()
        {
            GameObject grid = new GameObject("ReferenceGrid");
            
            // Create floor plane
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(grid.transform);
            floor.transform.localScale = new Vector3(2, 1, 2);
            
            var renderer = floor.GetComponent<MeshRenderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            
            // Create axis indicators
            CreateAxis(grid.transform, Vector3.right, Color.red, "X");
            CreateAxis(grid.transform, Vector3.up, Color.green, "Y");
            CreateAxis(grid.transform, Vector3.forward, Color.blue, "Z");
        }
        
        void CreateAxis(Transform parent, Vector3 direction, Color color, string label)
        {
            GameObject axis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            axis.name = $"Axis_{label}";
            axis.transform.SetParent(parent);
            axis.transform.localScale = new Vector3(0.05f, 0.5f, 0.05f);
            axis.transform.position = direction * 0.5f;
            axis.transform.rotation = Quaternion.FromToRotation(Vector3.up, direction);
            
            var renderer = axis.GetComponent<MeshRenderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = color;
        }
        
        void OnGUI()
        {
            int y = 10;
            int width = 400;
            
            GUI.Box(new Rect(Screen.width - width - 10, y, width, 200), "Connection Mode");
            y += 30;
            
            // Mode selection buttons
            if (GUI.Button(new Rect(Screen.width - width + 10, y, width - 40, 30), 
                "Unity Bridge Node (Custom TCP)"))
            {
                connectionMode = ConnectionMode.UnityBridgeNode;
                SetupConnection();
            }
            y += 35;
            
            if (GUI.Button(new Rect(Screen.width - width + 10, y, width - 40, 30), 
                "ROS-TCP-Endpoint (Standard)"))
            {
                connectionMode = ConnectionMode.ROSTCPEndpoint;
                SetupConnection();
            }
            y += 35;
            
            if (GUI.Button(new Rect(Screen.width - width + 10, y, width - 40, 30), 
                "Direct Topics (Requires Endpoint)"))
            {
                connectionMode = ConnectionMode.DirectTopics;
                SetupConnection();
            }
            y += 40;
            
            GUI.Label(new Rect(Screen.width - width + 10, y, width - 20, 60), 
                $"Current Mode: {connectionMode}\n" +
                $"Server: {serverIP}:{serverPort}\n" +
                "Press buttons above to switch modes");
        }
    }
}