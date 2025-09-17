using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using System.Collections;
using System.Collections.Generic;
using System;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Simplified point cloud visualizer that uses GameObjects for rendering
    /// This ensures points are visible even with basic Unity settings
    /// </summary>
    public class SimplifiedPointCloudVisualizer : MonoBehaviour
    {
        [Header("ROS Settings")]
        [SerializeField] private string rosHost = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Visualization")]
        [SerializeField] private GameObject pointPrefab; // Will create if null
        [SerializeField] private int maxPointsToDisplay = 10000;
        [SerializeField] private int decimation = 10; // Skip points for performance
        [SerializeField] private float pointScale = 0.01f;
        [SerializeField] private bool useSimpleCubes = true; // Use cubes instead of spheres for performance
        
        [Header("Debug")]
        [SerializeField] private bool showDebugSpheres = true;
        [SerializeField] private int debugSphereCount = 100;
        [SerializeField] private float debugSphereSize = 0.02f;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int totalPointsReceived = 0;
        [SerializeField] private int pointsDisplayed = 0;
        [SerializeField] private float lastMessageTime = 0;
        
        private ROSConnection ros;
        private List<GameObject> pointObjects = new List<GameObject>();
        private GameObject pointContainer;
        private Material pointMaterial;
        
        void Start()
        {
            Debug.Log("[SimplifiedPointCloudVisualizer] Starting...");
            
            // Create container for points
            pointContainer = new GameObject("PointCloudContainer");
            pointContainer.transform.SetParent(transform);
            
            // Create default material
            CreateDefaultMaterial();
            
            // Create point prefab if not assigned
            if (pointPrefab == null)
            {
                CreatePointPrefab();
            }
            
            // Start ROS connection
            StartCoroutine(InitializeROS());
            
            // Create some debug visualization to test rendering
            if (showDebugSpheres)
            {
                CreateDebugVisualization();
            }
        }
        
        void CreateDefaultMaterial()
        {
            // Create a simple unlit material with bright color
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            
            pointMaterial = new Material(shader);
            pointMaterial.color = Color.cyan;
        }
        
        void CreatePointPrefab()
        {
            if (useSimpleCubes)
            {
                // Create cube prefab
                pointPrefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pointPrefab.name = "PointCubePrefab";
            }
            else
            {
                // Create sphere prefab
                pointPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pointPrefab.name = "PointSpherePrefab";
            }
            
            // Remove collider for performance
            Destroy(pointPrefab.GetComponent<Collider>());
            
            // Set material
            pointPrefab.GetComponent<Renderer>().material = pointMaterial;
            
            // Set scale
            pointPrefab.transform.localScale = Vector3.one * pointScale;
            
            // Hide the prefab
            pointPrefab.SetActive(false);
        }
        
        void CreateDebugVisualization()
        {
            Debug.Log("[SimplifiedPointCloudVisualizer] Creating debug visualization...");
            
            // Create a grid of debug spheres to verify rendering works
            GameObject debugContainer = new GameObject("DebugSpheres");
            debugContainer.transform.SetParent(transform);
            
            int gridSize = Mathf.CeilToInt(Mathf.Sqrt(debugSphereCount));
            float spacing = 0.1f;
            
            for (int i = 0; i < debugSphereCount; i++)
            {
                int x = i % gridSize;
                int z = i / gridSize;
                
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"DebugSphere_{i}";
                sphere.transform.SetParent(debugContainer.transform);
                sphere.transform.localPosition = new Vector3(
                    (x - gridSize / 2) * spacing,
                    0,
                    (z - gridSize / 2) * spacing + 2f // Offset forward
                );
                sphere.transform.localScale = Vector3.one * debugSphereSize;
                
                // Remove collider
                Destroy(sphere.GetComponent<Collider>());
                
                // Set color based on position
                Material mat = new Material(pointMaterial);
                float hue = (float)i / debugSphereCount;
                mat.color = Color.HSVToRGB(hue, 1f, 1f);
                sphere.GetComponent<Renderer>().material = mat;
            }
            
            Debug.Log($"[SimplifiedPointCloudVisualizer] Created {debugSphereCount} debug spheres");
        }
        
        IEnumerator InitializeROS()
        {
            yield return new WaitForSeconds(0.5f);
            
            Debug.Log($"[SimplifiedPointCloudVisualizer] Connecting to ROS at {rosHost}:{rosPort}");
            
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            
            ros.Connect();
            
            yield return new WaitForSeconds(1f);
            
            if (ros.HasConnectionThread)
            {
                isConnected = true;
                Debug.Log("[SimplifiedPointCloudVisualizer] Connected to ROS!");
                
                // Subscribe to point cloud
                ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
                Debug.Log($"[SimplifiedPointCloudVisualizer] Subscribed to {pointCloudTopic}");
            }
            else
            {
                Debug.LogWarning("[SimplifiedPointCloudVisualizer] Failed to connect to ROS");
                yield return new WaitForSeconds(3f);
                StartCoroutine(InitializeROS()); // Retry
            }
        }
        
        void OnPointCloudReceived(PointCloud2Msg message)
        {
            try
            {
                lastMessageTime = Time.time;
                
                // Debug.Log($"[SimplifiedPointCloudVisualizer] Received PointCloud: {message.width}x{message.height} = {message.width * message.height} points");
                
                // Parse fields to find offsets
                int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
                foreach (var field in message.fields)
                {
                    if (field.name == "x") xOffset = (int)field.offset;
                    else if (field.name == "y") yOffset = (int)field.offset;
                    else if (field.name == "z") zOffset = (int)field.offset;
                    else if (field.name == "rgb") rgbOffset = (int)field.offset;
                }
                
                if (xOffset == -1 || yOffset == -1 || zOffset == -1)
                {
                    Debug.LogError("[SimplifiedPointCloudVisualizer] Missing x, y, or z fields!");
                    return;
                }
                
                // Extract points
                List<Vector3> points = new List<Vector3>();
                List<Color> colors = new List<Color>();
                
                int pointStep = (int)message.point_step;
                int totalPoints = message.height == 1 ? (int)message.width : (int)(message.width * message.height);
                byte[] data = message.data;
                
                totalPointsReceived = totalPoints;
                
                for (int i = 0; i < totalPoints; i += decimation)
                {
                    if (points.Count >= maxPointsToDisplay) break;
                    
                    int offset = i * pointStep;
                    if (offset + pointStep > data.Length) break;
                    
                    // Read position
                    float x = BitConverter.ToSingle(data, offset + xOffset);
                    float y = BitConverter.ToSingle(data, offset + yOffset);
                    float z = BitConverter.ToSingle(data, offset + zOffset);
                    
                    // Skip invalid points
                    if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                    if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                    if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10) continue;
                    if (x == 0 && y == 0 && z == 0) continue;
                    
                    // Convert coordinates (ROS to Unity)
                    // ROS: X-right, Y-down, Z-forward
                    // Unity: X-right, Y-up, Z-forward
                    Vector3 point = new Vector3(x, -y, z);
                    points.Add(point);
                    
                    // Get color
                    Color color = Color.white;
                    if (rgbOffset != -1 && offset + rgbOffset + 4 <= data.Length)
                    {
                        float rgbFloat = BitConverter.ToSingle(data, offset + rgbOffset);
                        uint rgb = BitConverter.ToUInt32(BitConverter.GetBytes(rgbFloat), 0);
                        
                        byte r = (byte)((rgb >> 16) & 0xFF);
                        byte g = (byte)((rgb >> 8) & 0xFF);
                        byte b = (byte)(rgb & 0xFF);
                        
                        if (r > 0 || g > 0 || b > 0)
                        {
                            color = new Color32(r, g, b, 255);
                        }
                        else
                        {
                            // Depth-based coloring
                            float depth = z;
                            float normalizedDepth = Mathf.Clamp01(depth / 5f);
                            color = Color.Lerp(Color.red, Color.blue, normalizedDepth);
                        }
                    }
                    else
                    {
                        // Height-based coloring
                        float height = point.y;
                        float normalizedHeight = Mathf.Clamp01((height + 1f) / 2f);
                        color = Color.Lerp(Color.blue, Color.red, normalizedHeight);
                    }
                    colors.Add(color);
                }
                
                pointsDisplayed = points.Count;
                // Debug.Log($"[SimplifiedPointCloudVisualizer] Displaying {points.Count} points out of {totalPoints}");
                
                // Update visualization
                UpdatePointVisualization(points, colors);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SimplifiedPointCloudVisualizer] Error: {e.Message}");
            }
        }
        
        void UpdatePointVisualization(List<Vector3> points, List<Color> colors)
        {
            // Clear old points
            foreach (var obj in pointObjects)
            {
                if (obj != null)
                    Destroy(obj);
            }
            pointObjects.Clear();
            
            // Create new points
            for (int i = 0; i < points.Count; i++)
            {
                GameObject point = Instantiate(pointPrefab, pointContainer.transform);
                point.SetActive(true);
                point.transform.localPosition = points[i];
                point.name = $"Point_{i}";
                
                // Set color
                Renderer renderer = point.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Material mat = new Material(pointMaterial);
                    mat.color = colors[i];
                    renderer.material = mat;
                }
                
                pointObjects.Add(point);
            }
            
            // Debug.Log($"[SimplifiedPointCloudVisualizer] Created {pointObjects.Count} point objects");
        }
        
        void OnGUI()
        {
            int y = 10;
            GUI.Box(new Rect(10, y, 350, 160), "Simplified PointCloud Visualizer");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Status: {(isConnected ? "Connected" : "Disconnected")}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"ROS: {rosHost}:{rosPort}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Topic: {pointCloudTopic}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Points Received: {totalPointsReceived:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Points Displayed: {pointsDisplayed:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Point Objects: {pointObjects.Count}");
        }
        
        void OnDestroy()
        {
            // Cleanup
            foreach (var obj in pointObjects)
            {
                if (obj != null)
                    Destroy(obj);
            }
            
            if (ros != null && isConnected)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
        }
    }
}