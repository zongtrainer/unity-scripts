using UnityEngine;
using Unity.Robotics.ROSTCPConnector;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Automatic scene setup for Smart Teaching project
    /// </summary>
    public class UnitySceneSetup : MonoBehaviour
    {
        [Header("Auto Setup")]
        [SerializeField] private bool autoSetup = true;
        
        [Header("ROS Settings")]
        [SerializeField] private string dockerContainerIP = "172.17.0.2"; // Default Docker bridge IP
        [SerializeField] private string localhostIP = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        
        void Awake()
        {
            if (autoSetup)
            {
                SetupScene();
            }
        }
        
        void SetupScene()
        {
            // 1. Setup ROS Connection
            SetupROSConnection();
            
            // 2. Create Point Cloud Debugger if not exists
            SetupPointCloudDebugger();
            
            // 3. Setup Camera
            SetupCamera();
            
            // 4. Create Lighting
            SetupLighting();
            
            Debug.Log("[UnitySceneSetup] Scene setup complete!");
        }
        
        void SetupROSConnection()
        {
            // Check if ROSConnection exists
            var rosConnection = ROSConnection.GetOrCreateInstance();
            
            // Try different IPs for Docker container
            string[] possibleIPs = new string[] 
            {
                dockerContainerIP,  // Docker container default
                "172.17.0.3",      // Alternative Docker IP
                "172.17.0.4",      // Alternative Docker IP
                localhostIP,       // Localhost
                "host.docker.internal" // Docker Desktop for Windows/Mac
            };
            
            // Set the first IP as default
            rosConnection.RosIPAddress = dockerContainerIP;
            rosConnection.RosPort = rosPort;
            
            Debug.Log($"[UnitySceneSetup] ROS Connection configured:");
            Debug.Log($"  - IP: {rosConnection.RosIPAddress}");
            Debug.Log($"  - Port: {rosConnection.RosPort}");
            Debug.Log($"  - Possible IPs to try: {string.Join(", ", possibleIPs)}");
            
            // Log Docker connection instructions
            Debug.Log("[UnitySceneSetup] Docker Connection Instructions:");
            Debug.Log("  1. Find Docker container IP: docker inspect smart1 | grep IPAddress");
            Debug.Log("  2. Or use: docker exec smart1 hostname -I");
            Debug.Log("  3. Update ROSConnection IP in Unity Inspector");
            Debug.Log("  4. Make sure ROS2 bridge is running in container:");
            Debug.Log("     docker exec smart1 ros2 run ros_tcp_endpoint default_server_endpoint");
        }
        
        void SetupPointCloudDebugger()
        {
            // Check if PointCloudDebugger exists
            var debugger = FindFirstObjectByType<PointCloudDebugger>();
            if (debugger == null)
            {
                GameObject debuggerGO = new GameObject("PointCloudDebugger");
                debugger = debuggerGO.AddComponent<PointCloudDebugger>();
                
                Debug.Log("[UnitySceneSetup] Created PointCloudDebugger");
            }
        }
        
        void SetupCamera()
        {
            // Ensure main camera is properly positioned
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject cameraGO = new GameObject("Main Camera");
                mainCamera = cameraGO.AddComponent<Camera>();
                cameraGO.tag = "MainCamera";
            }
            
            // Position camera for good view of point cloud
            mainCamera.transform.position = new Vector3(0, 2, -5);
            mainCamera.transform.rotation = Quaternion.Euler(15, 0, 0);
            
            Debug.Log("[UnitySceneSetup] Camera positioned");
        }
        
        void SetupLighting()
        {
            // Check if directional light exists
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            bool hasDirectionalLight = false;
            
            foreach (var light in lights)
            {
                if (light.type == LightType.Directional)
                {
                    hasDirectionalLight = true;
                    break;
                }
            }
            
            if (!hasDirectionalLight)
            {
                GameObject lightGO = new GameObject("Directional Light");
                Light light = lightGO.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.0f;
                lightGO.transform.rotation = Quaternion.Euler(50, -30, 0);
                
                Debug.Log("[UnitySceneSetup] Created directional light");
            }
        }
        
        void OnGUI()
        {
            // Show connection help
            int y = 150;
            int lineHeight = 25;
            int width = 600;
            
            GUI.Box(new Rect(10, y - 10, width, 200), "ROS2 Docker Connection Guide");
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), "1. Start ROS2 TCP Endpoint in Docker:");
            y += lineHeight;
            GUI.TextField(new Rect(30, y, width - 40, lineHeight), "docker exec -it smart1 bash");
            y += lineHeight;
            GUI.TextField(new Rect(30, y, width - 40, lineHeight), "ros2 run ros_tcp_endpoint default_server_endpoint");
            y += lineHeight + 10;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), "2. Get Docker Container IP:");
            y += lineHeight;
            GUI.TextField(new Rect(30, y, width - 40, lineHeight), "docker inspect smart1 | grep IPAddress");
            y += lineHeight + 10;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), "3. Update IP in ROSConnection component");
            y += lineHeight;
            
            var ros = ROSConnection.GetOrCreateInstance();
            if (ros != null)
            {
                GUI.Label(new Rect(30, y, width - 40, lineHeight), $"Current: {ros.RosIPAddress}:{ros.RosPort}");
            }
        }
    }
}