using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Debug visualizer for point cloud data with detailed logging and analysis
    /// </summary>
    public class PointCloudDebugVisualizer : MonoBehaviour
    {
        [Header("Debug Settings")]
        [SerializeField] private bool enableDetailedLogging = true;
        [SerializeField] private bool showFirstNPoints = true;
        [SerializeField] private int pointsToShow = 10;
        #pragma warning disable 0414
        [SerializeField] private bool analyzeDataStructure = true;
        #pragma warning restore 0414
        [SerializeField] private bool createDebugSpheres = true;
        [SerializeField] private int maxDebugSpheres = 100;
        
        [Header("Topic")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Statistics")]
        [SerializeField] private int totalMessagesReceived = 0;
        [SerializeField] private float minX, maxX, minY, maxY, minZ, maxZ;
        [SerializeField] private int validPoints = 0;
        [SerializeField] private int invalidPoints = 0;
        
        private ROSConnection ros;
        private List<GameObject> debugSpheres = new List<GameObject>();
        private bool firstMessageReceived = false;
        
        void Start()
        {
            Debug.Log("[PointCloudDebugVisualizer] Starting debug visualizer");
            
            ros = ROSConnection.GetOrCreateInstance();
            ros.Subscribe<PointCloud2Msg>(pointCloudTopic, AnalyzePointCloud);
            
            ResetStatistics();
        }
        
        void ResetStatistics()
        {
            minX = minY = minZ = float.MaxValue;
            maxX = maxY = maxZ = float.MinValue;
            validPoints = 0;
            invalidPoints = 0;
        }
        
        void AnalyzePointCloud(PointCloud2Msg msg)
        {
            totalMessagesReceived++;
            
            Debug.Log($"[PointCloudDebugVisualizer] === Message #{totalMessagesReceived} ===");
            Debug.Log($"  Dimensions: {msg.width} x {msg.height}");
            Debug.Log($"  Point Step: {msg.point_step} bytes");
            Debug.Log($"  Row Step: {msg.row_step} bytes");
            Debug.Log($"  Data Size: {msg.data.Length} bytes");
            Debug.Log($"  Is Dense: {msg.is_dense}");
            Debug.Log($"  Is Big Endian: {msg.is_bigendian}");
            Debug.Log($"  Frame ID: {msg.header.frame_id}");
            
            // Analyze fields
            Debug.Log("  Fields:");
            Dictionary<string, int> fieldOffsets = new Dictionary<string, int>();
            foreach (var field in msg.fields)
            {
                string datatypeName = GetDataTypeName(field.datatype);
                Debug.Log($"    - {field.name}: offset={field.offset}, datatype={datatypeName} ({field.datatype}), count={field.count}");
                fieldOffsets[field.name] = (int)field.offset;
            }
            
            if (!fieldOffsets.ContainsKey("x") || !fieldOffsets.ContainsKey("y") || !fieldOffsets.ContainsKey("z"))
            {
                Debug.LogError("[PointCloudDebugVisualizer] Missing required XYZ fields!");
                return;
            }
            
            // Reset statistics for this message
            ResetStatistics();
            
            // Parse and analyze points
            List<Vector3> points = new List<Vector3>();
            List<Color32> colors = new List<Color32>();
            
            int pointStep = (int)msg.point_step;
            int totalPoints = (int)(msg.width * msg.height);
            byte[] data = msg.data;
            
            // Analyze first few points in detail
            if (showFirstNPoints && !firstMessageReceived)
            {
                Debug.Log($"[PointCloudDebugVisualizer] First {pointsToShow} points raw data:");
                for (int i = 0; i < Math.Min(pointsToShow, totalPoints); i++)
                {
                    int offset = i * pointStep;
                    if (offset + pointStep > data.Length) break;
                    
                    float x = BitConverter.ToSingle(data, offset + fieldOffsets["x"]);
                    float y = BitConverter.ToSingle(data, offset + fieldOffsets["y"]);
                    float z = BitConverter.ToSingle(data, offset + fieldOffsets["z"]);
                    
                    Debug.Log($"  Point {i}: Raw XYZ=({x:F3}, {y:F3}, {z:F3})");
                    
                    // Show raw bytes for debugging
                    if (i < 3 && enableDetailedLogging)
                    {
                        string hexBytes = BitConverter.ToString(data, offset, Math.Min(32, pointStep));
                        Debug.Log($"    Raw bytes: {hexBytes}");
                    }
                }
                firstMessageReceived = true;
            }
            
            // Process all points for statistics
            for (int i = 0; i < totalPoints; i++)
            {
                int offset = i * pointStep;
                if (offset + pointStep > data.Length) break;
                
                float x = BitConverter.ToSingle(data, offset + fieldOffsets["x"]);
                float y = BitConverter.ToSingle(data, offset + fieldOffsets["y"]);
                float z = BitConverter.ToSingle(data, offset + fieldOffsets["z"]);
                
                // Check validity
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) ||
                    float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z))
                {
                    invalidPoints++;
                    continue;
                }
                
                if (x == 0 && y == 0 && z == 0)
                {
                    invalidPoints++;
                    continue;
                }
                
                validPoints++;
                
                // Update statistics
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                minZ = Math.Min(minZ, z);
                maxZ = Math.Max(maxZ, z);
                
                // Store for visualization
                if (points.Count < maxDebugSpheres)
                {
                    // Convert to Unity coordinates
                    Vector3 unityPoint = new Vector3(x, -y, z);
                    points.Add(unityPoint);
                    
                    // Get color if available
                    Color32 color = Color.white;
                    if (fieldOffsets.ContainsKey("rgb"))
                    {
                        float rgbFloat = BitConverter.ToSingle(data, offset + fieldOffsets["rgb"]);
                        uint rgb = BitConverter.ToUInt32(BitConverter.GetBytes(rgbFloat), 0);
                        
                        byte r = (byte)((rgb >> 16) & 0xFF);
                        byte g = (byte)((rgb >> 8) & 0xFF);
                        byte b = (byte)(rgb & 0xFF);
                        
                        if (r > 0 || g > 0 || b > 0)
                        {
                            color = new Color32(r, g, b, 255);
                        }
                    }
                    colors.Add(color);
                }
            }
            
            // Log statistics
            Debug.Log($"[PointCloudDebugVisualizer] Point Statistics:");
            Debug.Log($"  Valid Points: {validPoints}");
            Debug.Log($"  Invalid Points: {invalidPoints}");
            Debug.Log($"  X Range: [{minX:F3}, {maxX:F3}]");
            Debug.Log($"  Y Range: [{minY:F3}, {maxY:F3}]");
            Debug.Log($"  Z Range: [{minZ:F3}, {maxZ:F3}]");
            Debug.Log($"  Bounding Box Size: ({maxX-minX:F3}, {maxY-minY:F3}, {maxZ-minZ:F3})");
            
            // Create debug spheres
            if (createDebugSpheres && points.Count > 0)
            {
                CreateDebugSpheres(points, colors);
            }
        }
        
        void CreateDebugSpheres(List<Vector3> points, List<Color32> colors)
        {
            // Clear existing spheres
            foreach (var sphere in debugSpheres)
            {
                if (sphere != null)
                    Destroy(sphere);
            }
            debugSpheres.Clear();
            
            // Create new spheres
            GameObject container = GameObject.Find("DebugPointContainer");
            if (container == null)
            {
                container = new GameObject("DebugPointContainer");
                container.transform.position = new Vector3(0, 0, 2);
            }
            
            for (int i = 0; i < Math.Min(points.Count, maxDebugSpheres); i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"DebugPoint_{i}";
                sphere.transform.parent = container.transform;
                sphere.transform.localPosition = points[i];
                sphere.transform.localScale = Vector3.one * 0.01f;
                
                var renderer = sphere.GetComponent<Renderer>();
                renderer.material.color = colors[i];
                
                // Remove collider for performance
                Destroy(sphere.GetComponent<Collider>());
                
                debugSpheres.Add(sphere);
            }
            
            Debug.Log($"[PointCloudDebugVisualizer] Created {debugSpheres.Count} debug spheres");
        }
        
        string GetDataTypeName(uint datatype)
        {
            switch (datatype)
            {
                case 1: return "INT8";
                case 2: return "UINT8";
                case 3: return "INT16";
                case 4: return "UINT16";
                case 5: return "INT32";
                case 6: return "UINT32";
                case 7: return "FLOAT32";
                case 8: return "FLOAT64";
                default: return $"UNKNOWN({datatype})";
            }
        }
        
        void OnGUI()
        {
            int y = 10;
            int lineHeight = 20;
            
            GUI.Box(new Rect(Screen.width - 310, y, 300, 200), "Point Cloud Debug Info");
            y += 25;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Messages: {totalMessagesReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Valid Points: {validPoints}");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Invalid Points: {invalidPoints}");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"X: [{minX:F2}, {maxX:F2}]");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Y: [{minY:F2}, {maxY:F2}]");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Z: [{minZ:F2}, {maxZ:F2}]");
            y += lineHeight;
            
            GUI.Label(new Rect(Screen.width - 300, y, 280, lineHeight),
                $"Debug Spheres: {debugSpheres.Count}");
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Unsubscribe(pointCloudTopic);
            }
            
            foreach (var sphere in debugSpheres)
            {
                if (sphere != null)
                    Destroy(sphere);
            }
        }
    }
}