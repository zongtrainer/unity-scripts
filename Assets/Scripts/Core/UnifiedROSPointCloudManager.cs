using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using System.Collections;
using System.Collections.Generic;
using System;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Unified manager for ROS2 point cloud visualization with Docker networking support
    /// This script handles both connection management and point cloud visualization
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class UnifiedROSPointCloudManager : MonoBehaviour
    {
        [Header("ROS Network Settings")]
        [Tooltip("ROS TCP Endpoint IP (use 127.0.0.1 for local Docker)")]
        [SerializeField] private string rosHost = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private float reconnectInterval = 5f;
        
        [Header("ROS Topics")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Visualization Settings")]
        [SerializeField] private Material pointCloudMaterial;
        [SerializeField] private float pointSize = 0.002f;
        [SerializeField] private int maxPoints = 500000;
        [SerializeField] private int decimation = 1; // Use every Nth point
        [SerializeField] private bool useColorFromPointCloud = true;
        
        [Header("Transform Settings")]
        [SerializeField] private Vector3 pointCloudOffset = new Vector3(0, 0, 0);
        [SerializeField] private Vector3 pointCloudRotation = new Vector3(0, 0, 0);
        [SerializeField] private float pointCloudScale = 1f;
        
        [Header("Performance")]
        [SerializeField] private int updateFrameInterval = 1; // Update every N frames
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private string connectionStatus = "Initializing...";
        [SerializeField] private int pointsReceived = 0;
        [SerializeField] private int pointsDisplayed = 0;
        [SerializeField] private float lastMessageTime = 0;
        [SerializeField] private float messageRate = 0;
        
        // Private fields
        private ROSConnection ros;
        private Mesh pointMesh;
        private List<Vector3> vertices = new List<Vector3>();
        private List<Color> colors = new List<Color>();
        private List<int> indices = new List<int>();
        private int frameCounter = 0;
        private Queue<float> messageIntervals = new Queue<float>();
        private const int MAX_INTERVAL_SAMPLES = 10;
        
        void Start()
        {
            Debug.Log("[UnifiedROSPointCloudManager] Initializing...");
            InitializeVisualization();
            StartCoroutine(InitializeROSConnection());
        }
        
        void InitializeVisualization()
        {
            // Create or get mesh
            MeshFilter meshFilter = GetComponent<MeshFilter>();
            if (meshFilter.mesh == null)
            {
                pointMesh = new Mesh();
                pointMesh.name = "PointCloudMesh";
                meshFilter.mesh = pointMesh;
            }
            else
            {
                pointMesh = meshFilter.mesh;
            }
            
            // Set up large mesh support
            pointMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            
            // Configure material
            MeshRenderer renderer = GetComponent<MeshRenderer>();
            if (pointCloudMaterial == null)
            {
                pointCloudMaterial = CreateDefaultPointMaterial();
            }
            renderer.material = pointCloudMaterial;
            
            // Apply transform settings
            transform.localPosition = pointCloudOffset;
            transform.localEulerAngles = pointCloudRotation;
            transform.localScale = Vector3.one * pointCloudScale;
            
            Debug.Log("[UnifiedROSPointCloudManager] Visualization initialized");
        }
        
        Material CreateDefaultPointMaterial()
        {
            // Try to find a point cloud shader
            Shader shader = Shader.Find("Custom/PointCloudShader");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/PointCloud");
            }
            if (shader == null)
            {
                // Use Point topology compatible shader
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            
            Material mat = new Material(shader);
            mat.SetFloat("_PointSize", pointSize * 100f); // Scale up for visibility
            mat.color = Color.cyan;
            
            // Enable point rendering settings
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = 2450;
            
            Debug.Log($"[UnifiedROSPointCloudManager] Created material with shader: {shader.name}");
            return mat;
        }
        
        IEnumerator InitializeROSConnection()
        {
            while (true)
            {
                if (!isConnected)
                {
                    connectionStatus = "Connecting to ROS...";
                    Debug.Log($"[UnifiedROSPointCloudManager] Attempting connection to {rosHost}:{rosPort}");
                    
                    // Get or create ROS connection
                    ros = ROSConnection.GetOrCreateInstance();
                    
                    // Configure connection
                    ros.RosIPAddress = rosHost;
                    ros.RosPort = rosPort;
                    
                    // Try to connect
                    ros.Connect();
                    
                    // Wait for connection
                    yield return new WaitForSeconds(2f);
                    
                    // Check if connected
                    if (ros.HasConnectionThread)
                    {
                        isConnected = true;
                        connectionStatus = $"Connected to {rosHost}:{rosPort}";
                        Debug.Log($"[UnifiedROSPointCloudManager] Successfully connected!");
                        
                        // Subscribe to point cloud topic
                        ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
                        Debug.Log($"[UnifiedROSPointCloudManager] Subscribed to {pointCloudTopic}");
                    }
                    else
                    {
                        connectionStatus = "Connection failed, retrying...";
                        Debug.LogWarning("[UnifiedROSPointCloudManager] Connection failed, will retry...");
                    }
                }
                else
                {
                    // Monitor connection
                    if (!ros.HasConnectionThread)
                    {
                        isConnected = false;
                        connectionStatus = "Connection lost";
                        Debug.LogWarning("[UnifiedROSPointCloudManager] Lost connection to ROS");
                    }
                    else
                    {
                        // Update message rate
                        float timeSinceLastMessage = Time.time - lastMessageTime;
                        if (timeSinceLastMessage > 5f)
                        {
                            connectionStatus = $"Connected (no data for {timeSinceLastMessage:F1}s)";
                        }
                        else
                        {
                            connectionStatus = $"Connected ({messageRate:F1} Hz)";
                        }
                    }
                }
                
                yield return new WaitForSeconds(reconnectInterval);
            }
        }
        
        void OnPointCloudReceived(PointCloud2Msg message)
        {
            try
            {
                // Update timing
                float currentTime = Time.time;
                if (lastMessageTime > 0)
                {
                    float interval = currentTime - lastMessageTime;
                    messageIntervals.Enqueue(interval);
                    if (messageIntervals.Count > MAX_INTERVAL_SAMPLES)
                    {
                        messageIntervals.Dequeue();
                    }
                    
                    // Calculate average rate
                    float avgInterval = 0;
                    foreach (float i in messageIntervals)
                    {
                        avgInterval += i;
                    }
                    if (messageIntervals.Count > 0)
                    {
                        avgInterval /= messageIntervals.Count;
                        messageRate = 1f / avgInterval;
                    }
                }
                lastMessageTime = currentTime;
                
                // Log message info
                Debug.Log($"[UnifiedROSPointCloudManager] PointCloud received: {message.width}x{message.height}, " +
                         $"{message.data.Length} bytes, frame: {message.header.frame_id}");
                
                // Only update visualization at specified interval
                frameCounter++;
                if (frameCounter % updateFrameInterval != 0)
                {
                    return;
                }
                
                // Process point cloud
                ProcessPointCloud(message);
            }
            catch (Exception e)
            {
                Debug.LogError($"[UnifiedROSPointCloudManager] Error processing point cloud: {e.Message}");
            }
        }
        
        void ProcessPointCloud(PointCloud2Msg message)
        {
            // Clear previous data
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            
            // Parse fields
            int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
            foreach (var field in message.fields)
            {
                if (field.name == "x") xOffset = (int)field.offset;
                else if (field.name == "y") yOffset = (int)field.offset;
                else if (field.name == "z") zOffset = (int)field.offset;
                else if (field.name == "rgb" || field.name == "rgba") rgbOffset = (int)field.offset;
            }
            
            if (xOffset == -1 || yOffset == -1 || zOffset == -1)
            {
                Debug.LogError("[UnifiedROSPointCloudManager] Missing required fields (x, y, z)");
                return;
            }
            
            // Process points
            int pointStep = (int)message.point_step;
            int totalPoints = message.height == 1 ? (int)message.width : (int)(message.width * message.height);
            byte[] data = message.data;
            
            pointsReceived = totalPoints;
            int validPoints = 0;
            
            for (int i = 0; i < totalPoints; i += decimation)
            {
                if (vertices.Count >= maxPoints) break;
                
                int offset = i * pointStep;
                if (offset + pointStep > data.Length) break;
                
                // Read position
                float x = BitConverter.ToSingle(data, offset + xOffset);
                float y = BitConverter.ToSingle(data, offset + yOffset);
                float z = BitConverter.ToSingle(data, offset + zOffset);
                
                // Skip invalid points
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) ||
                    float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z))
                {
                    continue;
                }
                
                // Skip points too far away
                if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10)
                {
                    continue;
                }
                
                // Skip origin points
                if (x == 0 && y == 0 && z == 0)
                {
                    continue;
                }
                
                // Convert from ROS to Unity coordinate system
                // ROS: X-right, Y-down, Z-forward
                // Unity: X-right, Y-up, Z-forward
                Vector3 point = new Vector3(x, -y, z);
                vertices.Add(point);
                
                // Get color
                Color color = Color.white;
                if (useColorFromPointCloud && rgbOffset != -1 && offset + rgbOffset + 4 <= data.Length)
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
                        // Use depth-based coloring
                        float depth = z;
                        float normalizedDepth = Mathf.Clamp01(depth / 5f);
                        color = Color.Lerp(Color.red, Color.blue, normalizedDepth);
                    }
                }
                else
                {
                    // Use height-based coloring
                    float height = point.y;
                    float normalizedHeight = Mathf.Clamp01((height + 1f) / 2f);
                    color = Color.Lerp(Color.blue, Color.red, normalizedHeight);
                }
                
                colors.Add(color);
                indices.Add(validPoints);
                validPoints++;
            }
            
            pointsDisplayed = vertices.Count;
            
            // Update mesh
            if (vertices.Count > 0)
            {
                UpdateMesh();
                Debug.Log($"[UnifiedROSPointCloudManager] Displaying {vertices.Count} points");
            }
        }
        
        void UpdateMesh()
        {
            if (pointMesh == null || vertices.Count == 0) return;
            
            // Clear the mesh
            pointMesh.Clear();
            
            // Set vertices and colors
            pointMesh.SetVertices(vertices);
            pointMesh.SetColors(colors);
            
            // Create indices for point rendering
            int[] pointIndices = new int[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                pointIndices[i] = i;
            }
            
            // Set mesh data with Points topology
            pointMesh.SetIndices(pointIndices, MeshTopology.Points, 0);
            
            // Important: Set bounds for proper culling
            pointMesh.RecalculateBounds();
            
            // Force mesh to update
            MeshFilter meshFilter = GetComponent<MeshFilter>();
            if (meshFilter != null)
            {
                meshFilter.mesh = pointMesh;
            }
            
            Debug.Log($"[UnifiedROSPointCloudManager] Mesh updated with {vertices.Count} vertices, Bounds: {pointMesh.bounds}");
        }
        
        void OnGUI()
        {
            // Display status
            int y = 10;
            int width = 400;
            int height = 180;
            
            GUI.Box(new Rect(10, y, width, height), "ROS Point Cloud Status");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 20, 20), connectionStatus);
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), $"Host: {rosHost}:{rosPort}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), $"Topic: {pointCloudTopic}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), $"Points Received: {pointsReceived:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), $"Points Displayed: {pointsDisplayed:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, width - 20, 20), $"Message Rate: {messageRate:F1} Hz");
            y += 20;
            
            if (!isConnected)
            {
                if (GUI.Button(new Rect(20, y, 100, 25), "Reconnect"))
                {
                    if (ros != null)
                    {
                        ros.Connect();
                    }
                }
            }
        }
        
        void OnDestroy()
        {
            if (ros != null && isConnected)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
        }
    }
}