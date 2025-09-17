using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using RosMessageTypes.Std;
using System.Collections.Generic;
using System;
using System.Net;
using System.Net.Sockets;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Enhanced ROS2 point cloud subscriber with DDS configuration support
    /// Compatible with Docker container using FastDDS and domain ID 42
    /// </summary>
    public class EnhancedPointCloudSubscriber : MonoBehaviour
    {
        [Header("ROS Connection Settings")]
        [SerializeField] private string rosHost = "localhost"; // or Docker container IP
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private int rosDomainId = 42; // Match Docker container setting
        [SerializeField] private bool autoDetectDocker = true;
        
        [Header("Topic Configuration")]
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        [SerializeField] private string compressedPointCloudTopic = "/compressed_pointcloud";
        [SerializeField] private bool useCompressedTopic = false;
        
        [Header("Visualization Settings")]
        [SerializeField] private float pointSize = 0.003f;
        [SerializeField] private Material pointMaterial;
        [SerializeField] private int maxPoints = 200000;
        [SerializeField] private int decimation = 1;
        [SerializeField] private bool autoAdjustDecimation = true;
        
        [Header("Transform Settings")]
        [SerializeField] private Vector3 pointCloudOffset = new Vector3(0, 0, 2);
        [SerializeField] private Vector3 pointCloudRotation = new Vector3(0, 0, 0);
        [SerializeField] private float pointCloudScale = 1f;
        #pragma warning disable 0414
        [SerializeField] private bool autoAlignWithCamera = true;
        #pragma warning restore 0414
        
        [Header("Performance")]
        [SerializeField] private bool useGPUInstancing = true;
        [SerializeField] private int batchSize = 1023;
        [SerializeField] private float targetFPS = 30f;
        
        [Header("Debug")]
        [SerializeField] private bool showDebugInfo = true;
        [SerializeField] private bool logDetailedMessages = false;
        [SerializeField] private int frameCount = 0;
        [SerializeField] private int pointsReceived = 0;
        [SerializeField] private float dataRate = 0f;
        [SerializeField] private string connectionStatus = "Disconnected";
        
        // Private members
        private ROSConnection ros;
        private new ParticleSystem particleSystem;  // 'new' keyword to hide inherited member
        private ParticleSystem.Particle[] particles;
        private GameObject pointCloudContainer;
        private Mesh pointMesh;
        private Matrix4x4[] matrices;
        private MaterialPropertyBlock propertyBlock;
        private Vector4[] colors;
        private List<Vector3> currentPoints = new List<Vector3>();
        private List<Color32> currentColors = new List<Color32>();
        #pragma warning disable 0414
        private float lastUpdateTime = 0;
        #pragma warning restore 0414
        private float lastDataTime = 0;
        private int dataBytes = 0;
        private bool isConnected = false;
        
        void Start()
        {
            Debug.Log($"[EnhancedPointCloudSubscriber] Starting with Domain ID: {rosDomainId}");
            
            // Auto-detect Docker environment
            if (autoDetectDocker)
            {
                DetectDockerEnvironment();
            }
            
            // Configure ROS connection with DDS settings
            ConfigureROSConnection();
            
            // Setup visualization
            SetupVisualization();
            
            // Subscribe to topics
            SubscribeToTopics();
            
            // Start monitoring
            InvokeRepeating(nameof(MonitorConnection), 1f, 2f);
            InvokeRepeating(nameof(CalculateDataRate), 1f, 1f);
        }
        
        void DetectDockerEnvironment()
        {
            // Check if running in Docker or connecting to Docker
            try
            {
                // Try to resolve Docker host
                var dockerHosts = new string[] { "host.docker.internal", "172.17.0.1", "docker0" };
                foreach (var host in dockerHosts)
                {
                    try
                    {
                        var addresses = Dns.GetHostAddresses(host);
                        if (addresses.Length > 0)
                        {
                            rosHost = host;
                            Debug.Log($"[EnhancedPointCloudSubscriber] Docker host detected: {host}");
                            break;
                        }
                    }
                    catch { }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EnhancedPointCloudSubscriber] Docker detection failed: {e.Message}");
            }
        }
        
        void ConfigureROSConnection()
        {
            // Set environment variables for DDS
            Environment.SetEnvironmentVariable("ROS_DOMAIN_ID", rosDomainId.ToString());
            Environment.SetEnvironmentVariable("ROS_LOCALHOST_ONLY", "0");
            Environment.SetEnvironmentVariable("RMW_IMPLEMENTATION", "rmw_fastrtps_cpp");
            
            // Configure ROS-TCP connection
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            ros.ConnectOnStart = true;
            // ShowHUD property removed in newer versions - use debug info instead
            ros.KeepaliveTime = 1f;
            ros.NetworkTimeoutSeconds = 5f;
            ros.SleepTimeSeconds = 0.001f; // 1ms for low latency
            
            Debug.Log($"[EnhancedPointCloudSubscriber] ROS configured - Host: {rosHost}:{rosPort}, Domain: {rosDomainId}");
        }
        
        void SetupVisualization()
        {
            // Create container
            pointCloudContainer = new GameObject("PointCloudContainer");
            pointCloudContainer.transform.SetParent(transform);
            pointCloudContainer.transform.localPosition = pointCloudOffset;
            pointCloudContainer.transform.localEulerAngles = pointCloudRotation;
            pointCloudContainer.transform.localScale = Vector3.one * pointCloudScale;
            
            if (useGPUInstancing)
            {
                SetupGPUInstancing();
            }
            else
            {
                SetupParticleSystem();
            }
        }
        
        void SetupGPUInstancing()
        {
            // Create point mesh
            pointMesh = CreateQuadMesh();
            
            // Initialize arrays
            matrices = new Matrix4x4[batchSize];
            colors = new Vector4[batchSize];
            propertyBlock = new MaterialPropertyBlock();
            
            // Create material if not assigned
            if (pointMaterial == null)
            {
                pointMaterial = CreateDefaultMaterial();
            }
            
            // Enable instancing on material
            pointMaterial.enableInstancing = true;
            
            Debug.Log("[EnhancedPointCloudSubscriber] GPU instancing setup complete");
        }
        
        void SetupParticleSystem()
        {
            GameObject psObj = new GameObject("PointCloudParticles");
            psObj.transform.SetParent(pointCloudContainer.transform);
            psObj.transform.localPosition = Vector3.zero;
            
            particleSystem = psObj.AddComponent<ParticleSystem>();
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
            
            particles = new ParticleSystem.Particle[maxPoints];
            
            Debug.Log("[EnhancedPointCloudSubscriber] Particle system setup complete");
        }
        
        Mesh CreateQuadMesh()
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0),
                new Vector3(0.5f, -0.5f, 0),
                new Vector3(0.5f, 0.5f, 0),
                new Vector3(-0.5f, 0.5f, 0)
            };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new Vector2[]
            {
                new Vector2(0, 0),
                new Vector2(1, 0),
                new Vector2(1, 1),
                new Vector2(0, 1)
            };
            return mesh;
        }
        
        Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            
            Material mat = new Material(shader);
            mat.color = Color.cyan;
            mat.enableInstancing = true;
            return mat;
        }
        
        void SubscribeToTopics()
        {
            string topicToUse = useCompressedTopic ? compressedPointCloudTopic : pointCloudTopic;
            
            ros.Subscribe<RosMessageTypes.Sensor.PointCloud2Msg>(topicToUse, OnPointCloudReceived);
            
            Debug.Log($"[EnhancedPointCloudSubscriber] Subscribed to: {topicToUse}");
            
            // Also subscribe to connection status
            StartCoroutine(CheckConnectionStatus());
        }
        
        void OnPointCloudReceived(RosMessageTypes.Sensor.PointCloud2Msg message)
        {
            try
            {
                isConnected = true;
                connectionStatus = "Connected";
                frameCount++;
                lastDataTime = Time.time;
                dataBytes += message.data.Length;
                
                if (logDetailedMessages)
                {
                    Debug.Log($"[EnhancedPointCloudSubscriber] Frame {frameCount}: {message.width}x{message.height} points, {message.data.Length} bytes");
                }
                
                // Parse point cloud
                ParsePointCloud(message);
                
                // Update visualization
                UpdateVisualization();
                
                pointsReceived = currentPoints.Count;
            }
            catch (Exception e)
            {
                Debug.LogError($"[EnhancedPointCloudSubscriber] Error processing point cloud: {e.Message}");
            }
        }
        
        void ParsePointCloud(RosMessageTypes.Sensor.PointCloud2Msg message)
        {
            currentPoints.Clear();
            currentColors.Clear();
            
            // Find field offsets
            int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;
            foreach (var field in message.fields)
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
                Debug.LogWarning("[EnhancedPointCloudSubscriber] Missing XYZ fields");
                return;
            }
            
            // Auto-adjust decimation based on performance
            if (autoAdjustDecimation && Time.deltaTime > 1f / targetFPS)
            {
                decimation = Math.Min(decimation + 1, 10);
            }
            else if (autoAdjustDecimation && decimation > 1 && Time.deltaTime < 0.8f / targetFPS)
            {
                decimation = Math.Max(decimation - 1, 1);
            }
            
            // Parse points
            int pointStep = (int)message.point_step;
            int totalPoints = (int)(message.width * message.height);
            byte[] data = message.data;
            
            for (int i = 0; i < totalPoints; i += decimation)
            {
                if (currentPoints.Count >= maxPoints) break;
                
                int offset = i * pointStep;
                if (offset + pointStep > data.Length) break;
                
                // Read position
                float x = BitConverter.ToSingle(data, offset + xOffset);
                float y = BitConverter.ToSingle(data, offset + yOffset);
                float z = BitConverter.ToSingle(data, offset + zOffset);
                
                // Validate point
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                if (x == 0 && y == 0 && z == 0) continue;
                if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10) continue;
                
                // Transform to Unity coordinates (RealSense to Unity)
                Vector3 unityPoint = new Vector3(x, -y, z);
                currentPoints.Add(unityPoint);
                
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
                currentColors.Add(color);
            }
        }
        
        void UpdateVisualization()
        {
            if (currentPoints.Count == 0) return;
            
            if (useGPUInstancing)
            {
                RenderWithGPUInstancing();
            }
            else
            {
                RenderWithParticleSystem();
            }
        }
        
        void RenderWithGPUInstancing()
        {
            if (pointMaterial == null || pointMesh == null) return;
            
            int pointCount = currentPoints.Count;
            int batchCount = Mathf.CeilToInt((float)pointCount / batchSize);
            
            for (int batch = 0; batch < batchCount; batch++)
            {
                int startIdx = batch * batchSize;
                int endIdx = Mathf.Min(startIdx + batchSize, pointCount);
                int currentBatchSize = endIdx - startIdx;
                
                // Prepare matrices and colors
                for (int i = 0; i < currentBatchSize; i++)
                {
                    int pointIdx = startIdx + i;
                    Vector3 worldPos = pointCloudContainer.transform.TransformPoint(currentPoints[pointIdx]);
                    
                    // Face camera
                    Quaternion rotation = Quaternion.LookRotation(Camera.main.transform.position - worldPos);
                    
                    matrices[i] = Matrix4x4.TRS(worldPos, rotation, Vector3.one * pointSize);
                    
                    Color32 c = currentColors[pointIdx];
                    colors[i] = new Vector4(c.r / 255f, c.g / 255f, c.b / 255f, 1f);
                }
                
                // Set colors in property block
                propertyBlock.SetVectorArray("_Color", colors);
                
                // Draw instanced mesh
                Graphics.DrawMeshInstanced(
                    pointMesh,
                    0,
                    pointMaterial,
                    matrices,
                    currentBatchSize,
                    propertyBlock,
                    UnityEngine.Rendering.ShadowCastingMode.Off,
                    false
                );
            }
        }
        
        void RenderWithParticleSystem()
        {
            if (particleSystem == null || currentPoints.Count == 0) return;
            
            int particleCount = Mathf.Min(currentPoints.Count, maxPoints);
            
            for (int i = 0; i < particleCount; i++)
            {
                particles[i].position = pointCloudContainer.transform.TransformPoint(currentPoints[i]);
                particles[i].startColor = currentColors[i];
                particles[i].startSize = pointSize;
                particles[i].remainingLifetime = 1000f;
            }
            
            particleSystem.SetParticles(particles, particleCount);
        }
        
        void Update()
        {
            // Update visualization every frame
            if (currentPoints.Count > 0)
            {
                UpdateVisualization();
            }
        }
        
        void MonitorConnection()
        {
            if (ros != null && ros.HasConnectionThread)
            {
                if (!isConnected)
                {
                    isConnected = true;
                    connectionStatus = "Connected";
                    Debug.Log("[EnhancedPointCloudSubscriber] ROS connection established");
                }
            }
            else
            {
                if (isConnected)
                {
                    isConnected = false;
                    connectionStatus = "Disconnected";
                    Debug.LogWarning("[EnhancedPointCloudSubscriber] ROS connection lost");
                }
            }
            
            // Check for timeout
            if (isConnected && Time.time - lastDataTime > 5f)
            {
                connectionStatus = "Connected (No Data)";
            }
        }
        
        void CalculateDataRate()
        {
            if (dataBytes > 0)
            {
                dataRate = dataBytes / 1024f / 1024f; // MB/s
                dataBytes = 0;
            }
        }
        
        System.Collections.IEnumerator CheckConnectionStatus()
        {
            while (true)
            {
                yield return new WaitForSeconds(2f);
                
                if (!isConnected && ros != null)
                {
                    Debug.Log("[EnhancedPointCloudSubscriber] Attempting to reconnect...");
                    ros.Connect();
                }
            }
        }
        
        void OnGUI()
        {
            if (!showDebugInfo) return;
            
            int y = 10;
            int lineHeight = 20;
            int width = 450;
            
            GUI.Box(new Rect(10, y, width, 240), "Enhanced Point Cloud Status");
            y += 25;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Connection: {connectionStatus}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"ROS Host: {rosHost}:{rosPort} (Domain: {rosDomainId})");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Topic: {(useCompressedTopic ? compressedPointCloudTopic : pointCloudTopic)}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Points: {pointsReceived:N0} / {maxPoints:N0}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Frames: {frameCount}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Data Rate: {dataRate:F2} MB/s");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Decimation: {decimation} (Auto: {autoAdjustDecimation})");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"FPS: {(1f / Time.deltaTime):F1} (Target: {targetFPS})");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, width - 20, lineHeight), 
                $"Rendering: {(useGPUInstancing ? "GPU Instancing" : "Particle System")}");
        }
        
        void OnDestroy()
        {
            if (ros != null)
            {
                ros.Unsubscribe(pointCloudTopic);
                ros.Unsubscribe(compressedPointCloudTopic);
            }
            
            if (pointMesh != null)
            {
                DestroyImmediate(pointMesh);
            }
        }
    }
}