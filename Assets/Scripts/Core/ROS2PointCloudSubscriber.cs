using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using RosMessageTypes.Std;
using System.Collections;
using System.Collections.Generic;
using System;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Direct ROS2 point cloud subscriber using ROS-TCP-Connector
    /// This subscribes directly to ROS2 topics without the unity_bridge_node
    /// </summary>
    public class ROS2PointCloudSubscriber : MonoBehaviour
    {
        [Header("ROS Settings")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        [SerializeField] private string rgbImageTopic = "/camera/color/image_raw";
        [SerializeField] private string depthImageTopic = "/camera/depth/image_rect_raw";
        #pragma warning disable 0414
        [SerializeField] private string colorizedDepthTopic = "/camera/depth/image_colorized";
        #pragma warning restore 0414
        
        [Header("Visualization Settings")]
        [SerializeField] private float pointSize = 0.005f;
        [SerializeField] private Material pointMaterial;
        [SerializeField] private int maxPoints = 100000;
        [SerializeField] private int decimation = 2; // Use every Nth point
        
        [Header("Transform Settings")]
        [SerializeField] private Vector3 pointCloudOffset = new Vector3(0, 0, 2);
        [SerializeField] private Vector3 pointCloudRotation = new Vector3(0, 0, 0);
        [SerializeField] private float pointCloudScale = 1f;
        
        [Header("Debug")]
        [SerializeField] private bool showDebugInfo = true;
        [SerializeField] private int totalPointsReceived = 0;
        [SerializeField] private int currentPointCount = 0;
        [SerializeField] private float lastUpdateTime = 0;
        [SerializeField] private bool isConnected = false;
        
        private ROSConnection ros;
        private new ParticleSystem particleSystem;  // 'new' keyword to hide inherited member
        private ParticleSystem.Particle[] particles;
        private GameObject pointCloudContainer;
        
        void Start()
        {
            Debug.Log("[ROS2PointCloudSubscriber] Starting ROS2 Point Cloud Subscriber");
            
            // Wait a bit for NetworkROSConnector to initialize if present
            StartCoroutine(DelayedInitialization());
        }
        
        IEnumerator DelayedInitialization()
        {
            // Wait for NetworkROSConnector to establish connection
            yield return new WaitForSeconds(0.5f);
            
            // Get or create ROS connection
            ros = ROSConnection.GetOrCreateInstance();
            
            // Configure for Docker networking
            // If running locally with Docker, use localhost
            ros.RosIPAddress = "127.0.0.1";  // Changed from 192.168.1.100 to localhost
            ros.RosPort = 10000;
            
            Debug.Log($"[ROS2PointCloudSubscriber] Connecting to ROS at {ros.RosIPAddress}:{ros.RosPort}");
            
            // Force reconnection
            ros.Connect();
            
            // Wait a bit for connection to establish
            yield return new WaitForSeconds(1f);
            
            // Subscribe to topics (no need to register as publisher for subscription)
            ros.Subscribe<RosMessageTypes.Sensor.PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
            
            // For now, skip compressed topics as they might not be available
            // ros.Subscribe<RosMessageTypes.Sensor.CompressedImageMsg>(rgbImageTopic + "/compressed", OnCompressedRGBImageReceived);
            // ros.Subscribe<RosMessageTypes.Sensor.CompressedImageMsg>(depthImageTopic + "/compressedDepth", OnCompressedDepthImageReceived);
            
            SetupVisualization();
            
            Debug.Log($"[ROS2PointCloudSubscriber] Subscribed to topics:");
            Debug.Log($"  - Point Cloud: {pointCloudTopic}");
            // Debug.Log($"  - RGB Image: {rgbImageTopic}");
            // Debug.Log($"  - Depth Image: {depthImageTopic}");
            
            // Start connection check
            InvokeRepeating(nameof(CheckConnectionStatus), 1f, 2f);
        }
        
        void SetupVisualization()
        {
            // Create container for point cloud
            pointCloudContainer = new GameObject("PointCloudContainer");
            pointCloudContainer.transform.SetParent(transform);
            pointCloudContainer.transform.localPosition = pointCloudOffset;
            pointCloudContainer.transform.localEulerAngles = pointCloudRotation;
            
            // Create particle system for efficient rendering
            GameObject psGO = new GameObject("PointCloudParticles");
            psGO.transform.SetParent(pointCloudContainer.transform);
            psGO.transform.localPosition = Vector3.zero;
            
            particleSystem = psGO.AddComponent<ParticleSystem>();
            var main = particleSystem.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = maxPoints;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = Mathf.Infinity;
            
            var emission = particleSystem.emission;
            emission.enabled = false;
            
            var shape = particleSystem.shape;
            shape.enabled = false;
            
            var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
            renderer.material = pointMaterial ?? CreateDefaultMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.minParticleSize = 0.001f;
            renderer.maxParticleSize = 0.1f;
            
            particles = new ParticleSystem.Particle[maxPoints];
            
            Debug.Log("[ROS2PointCloudSubscriber] Visualization setup complete");
        }
        
        Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            
            Material mat = new Material(shader);
            mat.color = Color.cyan;
            return mat;
        }
        
        void OnPointCloudReceived(RosMessageTypes.Sensor.PointCloud2Msg message)
        {
            try
            {
                isConnected = true;
                lastUpdateTime = Time.time;
                
                Debug.Log($"[ROS2PointCloudSubscriber] === PointCloud2 Received ===");
                Debug.Log($"[ROS2PointCloudSubscriber] Header frame_id: {message.header.frame_id}");
                Debug.Log($"[ROS2PointCloudSubscriber] Timestamp: {message.header.stamp.sec}.{message.header.stamp.nanosec}");
                Debug.Log($"[ROS2PointCloudSubscriber] Dimensions: {message.width}x{message.height} points");
                Debug.Log($"[ROS2PointCloudSubscriber] Data size: {message.data.Length} bytes");
                Debug.Log($"[ROS2PointCloudSubscriber] Point step: {message.point_step}, Row step: {message.row_step}");
                Debug.Log($"[ROS2PointCloudSubscriber] Is bigendian: {message.is_bigendian}, Is dense: {message.is_dense}");
                
                // Parse point cloud data
                int pointStep = (int)message.point_step;
                int rowStep = (int)message.row_step;
                byte[] data = message.data;
                
                // Find field offsets - RealSense D455 format
                int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
                foreach (var field in message.fields)
                {
                    Debug.Log($"Field: {field.name}, Offset: {field.offset}, Datatype: {field.datatype}, Count: {field.count}");
                    if (field.name == "x") xOffset = (int)field.offset;
                    else if (field.name == "y") yOffset = (int)field.offset;
                    else if (field.name == "z") zOffset = (int)field.offset;
                    else if (field.name == "rgb" || field.name == "rgba") rgbOffset = (int)field.offset;
                }
                
                if (xOffset == -1 || yOffset == -1 || zOffset == -1)
                {
                    Debug.LogWarning("[ROS2PointCloudSubscriber] Point cloud missing x, y, or z fields");
                    return;
                }
                
                // Extract points
                List<Vector3> points = new List<Vector3>();
                List<Color> colors = new List<Color>();
                
                // For unorganized point clouds (height=1), total points is width
                int totalPoints = message.height == 1 ? (int)message.width : (int)(message.width * message.height);
                Debug.Log($"[ROS2PointCloudSubscriber] Processing {totalPoints} points with decimation {decimation}");
                
                int validPoints = 0;
                int invalidPoints = 0;
                
                for (int i = 0; i < totalPoints; i += decimation)
                {
                    if (points.Count >= maxPoints) break;
                    
                    int offset = i * pointStep;
                    if (offset + pointStep > data.Length) 
                    {
                        Debug.LogWarning($"[ROS2PointCloudSubscriber] Offset {offset} exceeds data length {data.Length}");
                        break;
                    }
                    
                    // Read XYZ coordinates as float32 (7 is FLOAT32 type in ROS)
                    float x = BitConverter.ToSingle(data, offset + xOffset);
                    float y = BitConverter.ToSingle(data, offset + yOffset);
                    float z = BitConverter.ToSingle(data, offset + zOffset);
                    
                    // Skip invalid points (NaN or Inf)
                    if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) ||
                        float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z))
                    {
                        invalidPoints++;
                        continue;
                    }
                    
                    // Skip points that are too far or at origin
                    if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10)
                    {
                        invalidPoints++;
                        continue;
                    }
                    
                    if (x == 0 && y == 0 && z == 0)
                    {
                        invalidPoints++;
                        continue;
                    }
                    
                    // Transform from ROS/RealSense to Unity coordinate system
                    // RealSense: X-right, Y-down, Z-forward
                    // Unity: X-right, Y-up, Z-forward
                    Vector3 unityPoint = new Vector3(x, -y, z) * pointCloudScale;
                    points.Add(unityPoint);
                    validPoints++;
                    
                    // Read color if available
                    Color color = Color.white;
                    if (rgbOffset != -1 && offset + rgbOffset + 4 <= data.Length)
                    {
                        // RGB data is stored as float32 in RealSense PointCloud2
                        float rgbFloat = BitConverter.ToSingle(data, offset + rgbOffset);
                        uint rgb = BitConverter.ToUInt32(BitConverter.GetBytes(rgbFloat), 0);
                        
                        // Extract RGB components
                        byte r = (byte)((rgb >> 16) & 0xFF);
                        byte g = (byte)((rgb >> 8) & 0xFF);
                        byte b = (byte)(rgb & 0xFF);
                        
                        // Validate color values
                        if (r > 0 || g > 0 || b > 0)
                        {
                            color = new Color32(r, g, b, 255);
                        }
                        else
                        {
                            // If no valid color, use depth-based coloring
                            color = GetColorFromDepth(z);
                        }
                    }
                    else
                    {
                        // Color based on depth
                        color = GetColorFromDepth(z);
                    }
                    colors.Add(color);
                } // End of for loop
                
                currentPointCount = points.Count;
                totalPointsReceived += points.Count;
                
                Debug.Log($"[ROS2PointCloudSubscriber] Valid points: {validPoints}, Invalid points: {invalidPoints}, Displayed: {points.Count}");
                
                // Update visualization
                if (points.Count > 0)
                {
                    UpdateParticles(points, colors);
                    
                    if (showDebugInfo)
                    {
                        // Log sample points for debugging
                        if (points.Count > 0)
                        {
                            Debug.Log($"[ROS2PointCloudSubscriber] Sample point[0]: {points[0]}, Color: {colors[0]}");
                            if (points.Count > 10)
                                Debug.Log($"[ROS2PointCloudSubscriber] Sample point[10]: {points[10]}, Color: {colors[10]}");
                        }
                    }
                }
                else
                {
                    Debug.LogWarning("[ROS2PointCloudSubscriber] No valid points to display!");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[ROS2PointCloudSubscriber] Error processing point cloud: {e.Message}\n{e.StackTrace}");
            }
        }
        
        void UpdateParticles(List<Vector3> points, List<Color> colors)
        {
            if (particleSystem == null || points.Count == 0) return;
            
            int particleCount = Mathf.Min(points.Count, maxPoints);
            
            for (int i = 0; i < particleCount; i++)
            {
                particles[i].position = pointCloudContainer.transform.TransformPoint(points[i]);
                particles[i].startColor = colors[i];
                particles[i].startSize = pointSize;
                particles[i].remainingLifetime = 1000f;
            }
            
            particleSystem.SetParticles(particles, particleCount);
        }
        
        Color GetColorFromHeight(float height)
        {
            // Color gradient based on height
            float normalizedHeight = Mathf.Clamp01((height + 1f) / 3f); // Assume height range -1 to 2 meters
            return Color.Lerp(Color.blue, Color.red, normalizedHeight);
        }
        
        Color GetColorFromDepth(float depth)
        {
            // Color gradient based on depth (z-distance)
            float normalizedDepth = Mathf.Clamp01(depth / 5f); // Assume depth range 0 to 5 meters
            // Near = red, Far = blue
            return Color.Lerp(Color.red, Color.blue, normalizedDepth);
        }
        
        void OnCompressedRGBImageReceived(RosMessageTypes.Sensor.CompressedImageMsg message)
        {
            Debug.Log($"[ROS2PointCloudSubscriber] Received compressed RGB image: {message.format}, data size: {message.data.Length}");
        }
        
        void OnCompressedDepthImageReceived(RosMessageTypes.Sensor.CompressedImageMsg message)
        {
            Debug.Log($"[ROS2PointCloudSubscriber] Received compressed depth image: {message.format}, data size: {message.data.Length}");
        }
        
        void CheckConnectionStatus()
        {
            // Check connection status periodically
            if (ros != null && ros.HasConnectionThread && !isConnected)
            {
                Debug.Log("[ROS2PointCloudSubscriber] ROS connection established");
                isConnected = true;
            }
        }
        
        void OnGUI()
        {
            if (!showDebugInfo) return;
            
            int y = 250;
            int lineHeight = 20;
            
            GUI.Box(new Rect(10, y, 350, 140), "ROS2 Point Cloud Status");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Connection: {(isConnected ? "Connected" : "Waiting...")}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Topic: {pointCloudTopic}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Current Points: {currentPointCount:N0}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 330, lineHeight), 
                $"Total Received: {totalPointsReceived:N0}");
            y += lineHeight;
            
            if (lastUpdateTime > 0)
            {
                GUI.Label(new Rect(20, y, 330, lineHeight), 
                    $"Last Update: {Time.time - lastUpdateTime:F1}s ago");
            }
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Unsubscribe(pointCloudTopic);
                ros.Unsubscribe(rgbImageTopic);
                ros.Unsubscribe(depthImageTopic);
            }
        }
    }
}