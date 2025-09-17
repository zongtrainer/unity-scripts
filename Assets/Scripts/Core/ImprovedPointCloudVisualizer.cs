using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using RosMessageTypes.Std;
using System.Collections.Generic;
using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Burst;
using Unity.Mathematics;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Improved point cloud visualizer with optimized rendering and data processing
    /// </summary>
    public class ImprovedPointCloudVisualizer : MonoBehaviour
    {
        [Header("ROS Connection")]
        [SerializeField] private string rosHost = "192.168.1.100";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Visualization")]
        [SerializeField] private GameObject pointPrefab;
        [SerializeField] private Material pointCloudMaterial;
        [SerializeField] private float pointSize = 0.003f;
        [SerializeField] private int maxPoints = 200000;
        [SerializeField] private int pointSkip = 1; // Process every Nth point
        
        [Header("Transform")]
        [SerializeField] private bool autoAlign = true;
        [SerializeField] private Vector3 manualOffset = Vector3.zero;
        [SerializeField] private Vector3 manualRotation = Vector3.zero;
        [SerializeField] private float scale = 1f;
        
        [Header("Performance")]
        #pragma warning disable 0414
        [SerializeField] private bool useJobSystem = true;
        [SerializeField] private bool useMeshInstancing = true;
        #pragma warning restore 0414
        [SerializeField] private int meshBatchSize = 1023; // Max instances per draw call
        
        [Header("Debug")]
        [SerializeField] private bool showDebugInfo = true;
        [SerializeField] private bool logDetailedInfo = false;
        
        // Runtime variables
        private ROSConnection ros;
        private Mesh pointMesh;
        private Matrix4x4[] matrices;
        private MaterialPropertyBlock propertyBlock;
        private Vector4[] colors;
        private List<Vector3> pointPositions = new List<Vector3>();
        private List<Color32> pointColors = new List<Color32>();
        
        // Statistics
        private int frameCount = 0;
        private float lastMessageTime = 0;
        private int lastPointCount = 0;
        private float fps = 0;
        
        void Start()
        {
            InitializeROS();
            InitializeVisualization();
        }
        
        void InitializeROS()
        {
            Debug.Log($"[ImprovedPointCloudVisualizer] Connecting to ROS at {rosHost}:{rosPort}");
            
            // Get or create ROS connection with specific host
            ros = ROSConnection.GetOrCreateInstance();
            ros.ConnectOnStart = true;
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            
            // Subscribe to point cloud topic
            ros.Subscribe<PointCloud2Msg>(pointCloudTopic, ProcessPointCloud);
            
            Debug.Log($"[ImprovedPointCloudVisualizer] Subscribed to {pointCloudTopic}");
        }
        
        void InitializeVisualization()
        {
            // Create simple point mesh
            pointMesh = CreatePointMesh();
            
            // Initialize arrays for instanced rendering
            matrices = new Matrix4x4[meshBatchSize];
            colors = new Vector4[meshBatchSize];
            propertyBlock = new MaterialPropertyBlock();
            
            // Create default material if not assigned
            if (pointCloudMaterial == null)
            {
                pointCloudMaterial = CreateDefaultMaterial();
            }
            
            Debug.Log("[ImprovedPointCloudVisualizer] Visualization initialized");
        }
        
        Mesh CreatePointMesh()
        {
            Mesh mesh = new Mesh();
            
            // Create a simple quad for each point
            Vector3[] vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0),
                new Vector3(0.5f, -0.5f, 0),
                new Vector3(0.5f, 0.5f, 0),
                new Vector3(-0.5f, 0.5f, 0)
            };
            
            int[] triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            
            return mesh;
        }
        
        Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            
            Material mat = new Material(shader);
            mat.enableInstancing = true;
            return mat;
        }
        
        void ProcessPointCloud(PointCloud2Msg msg)
        {
            frameCount++;
            lastMessageTime = Time.time;
            
            if (logDetailedInfo)
            {
                Debug.Log($"[ImprovedPointCloudVisualizer] Frame {frameCount}: Received {msg.width}x{msg.height} points");
                Debug.Log($"[ImprovedPointCloudVisualizer] Data size: {msg.data.Length} bytes, Point step: {msg.point_step}");
            }
            
            // Clear previous data
            pointPositions.Clear();
            pointColors.Clear();
            
            // Parse the point cloud data
            ParsePointCloudData(msg);
            
            lastPointCount = pointPositions.Count;
            
            // Update FPS
            if (frameCount % 30 == 0)
            {
                fps = 30f / (Time.time - lastMessageTime);
            }
        }
        
        void ParsePointCloudData(PointCloud2Msg msg)
        {
            // Find field offsets
            int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
            
            foreach (var field in msg.fields)
            {
                switch (field.name)
                {
                    case "x": xOffset = (int)field.offset; break;
                    case "y": yOffset = (int)field.offset; break;
                    case "z": zOffset = (int)field.offset; break;
                    case "rgb": rgbOffset = (int)field.offset; break;
                }
            }
            
            if (xOffset == -1 || yOffset == -1 || zOffset == -1)
            {
                Debug.LogError("[ImprovedPointCloudVisualizer] Missing XYZ fields in point cloud");
                return;
            }
            
            // Process points
            int pointStep = (int)msg.point_step;
            int totalPoints = (int)(msg.width * msg.height);
            byte[] data = msg.data;
            
            for (int i = 0; i < totalPoints; i += pointSkip)
            {
                if (pointPositions.Count >= maxPoints) break;
                
                int offset = i * pointStep;
                if (offset + pointStep > data.Length) break;
                
                // Read position
                float x = BitConverter.ToSingle(data, offset + xOffset);
                float y = BitConverter.ToSingle(data, offset + yOffset);
                float z = BitConverter.ToSingle(data, offset + zOffset);
                
                // Skip invalid points
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                if (x == 0 && y == 0 && z == 0) continue;
                
                // Filter outliers
                if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10) continue;
                
                // Convert RealSense coordinate system to Unity
                // RealSense: X-right, Y-down, Z-forward
                // Unity: X-right, Y-up, Z-forward
                Vector3 unityPos = new Vector3(x, -y, z) * scale;
                
                // Apply transform
                if (autoAlign)
                {
                    // Auto-align based on camera position
                    unityPos = transform.TransformPoint(unityPos);
                }
                else
                {
                    // Manual transform
                    unityPos = Quaternion.Euler(manualRotation) * unityPos + manualOffset;
                }
                
                pointPositions.Add(unityPos);
                
                // Read color
                Color32 color = Color.white;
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
                        color = Color32.Lerp(new Color32(255, 0, 0, 255), new Color32(0, 0, 255, 255), normalizedDepth);
                    }
                }
                
                pointColors.Add(color);
            }
            
            if (logDetailedInfo && pointPositions.Count > 0)
            {
                Debug.Log($"[ImprovedPointCloudVisualizer] Processed {pointPositions.Count} valid points");
                Debug.Log($"[ImprovedPointCloudVisualizer] First point: {pointPositions[0]}, Color: {pointColors[0]}");
            }
        }
        
        void Update()
        {
            if (pointPositions.Count == 0) return;
            
            // Render points using instanced mesh rendering
            RenderPointsInstanced();
        }
        
        void RenderPointsInstanced()
        {
            if (pointCloudMaterial == null || pointMesh == null) return;
            
            int pointCount = pointPositions.Count;
            int batchCount = Mathf.CeilToInt((float)pointCount / meshBatchSize);
            
            for (int batch = 0; batch < batchCount; batch++)
            {
                int startIdx = batch * meshBatchSize;
                int endIdx = Mathf.Min(startIdx + meshBatchSize, pointCount);
                int batchSize = endIdx - startIdx;
                
                // Prepare matrices and colors for this batch
                for (int i = 0; i < batchSize; i++)
                {
                    int pointIdx = startIdx + i;
                    Vector3 pos = pointPositions[pointIdx];
                    
                    // Create transform matrix for this point
                    matrices[i] = Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one * pointSize);
                    
                    // Set color
                    Color32 c = pointColors[pointIdx];
                    colors[i] = new Vector4(c.r / 255f, c.g / 255f, c.b / 255f, 1f);
                }
                
                // Set colors in property block
                propertyBlock.SetVectorArray("_Color", colors);
                
                // Draw instanced mesh
                Graphics.DrawMeshInstanced(
                    pointMesh,
                    0,
                    pointCloudMaterial,
                    matrices,
                    batchSize,
                    propertyBlock,
                    UnityEngine.Rendering.ShadowCastingMode.Off,
                    false
                );
            }
        }
        
        void OnGUI()
        {
            if (!showDebugInfo) return;
            
            int y = 10;
            int lineHeight = 20;
            int width = 400;
            
            GUI.Box(new Rect(10, y, width, 180), "Point Cloud Visualizer Status");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"ROS Connection: {(ros != null && ros.HasConnectionThread ? "Connected" : "Disconnected")}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Topic: {pointCloudTopic}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Points: {lastPointCount:N0} / {maxPoints:N0}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Frames Received: {frameCount}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"FPS: {fps:F1}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Point Skip: {pointSkip} (every {pointSkip} points)");
            y += lineHeight;
            
            if (lastMessageTime > 0)
            {
                GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                    $"Last Update: {Time.time - lastMessageTime:F1}s ago");
            }
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
            
            if (pointMesh != null)
            {
                DestroyImmediate(pointMesh);
            }
        }
    }
}