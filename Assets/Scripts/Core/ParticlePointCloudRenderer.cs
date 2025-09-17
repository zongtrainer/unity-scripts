using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using System.Collections;
using System.Collections.Generic;
using System;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Particle-based point cloud renderer for efficient visualization
    /// Uses Unity's ParticleSystem for better performance with large point clouds
    /// </summary>
    public class ParticlePointCloudRenderer : MonoBehaviour
    {
        [Header("ROS Connection")]
        [SerializeField] private string rosHost = "127.0.0.1";
        [SerializeField] private int rosPort = 10000;
        [SerializeField] private string pointCloudTopic = "/camera/depth/color/points";
        
        [Header("Particle Settings")]
        [SerializeField] private int maxParticles = 100000;
        [SerializeField] private float particleSize = 0.01f;
        [SerializeField] private int decimation = 2;
        [SerializeField] private Material particleMaterial;
        
        [Header("Transform")]
        [SerializeField] private Vector3 offset = new Vector3(0, 0, 0);
        [SerializeField] private Vector3 rotation = new Vector3(0, 0, 0);
        [SerializeField] private float scale = 1f;
        
        [Header("Debug Visualization")]
        [SerializeField] private bool createTestParticles = true;
        [SerializeField] private int testParticleCount = 1000;
        
        [Header("Status")]
        [SerializeField] private bool isConnected = false;
        [SerializeField] private int pointsReceived = 0;
        [SerializeField] private int particlesActive = 0;
        [SerializeField] private string connectionStatus = "Initializing...";
        
        private ROSConnection ros;
        private new ParticleSystem particleSystem;  // 'new' keyword to hide inherited member
        private ParticleSystem.Particle[] particles;
        private GameObject particleContainer;
        
        void Start()
        {
            Debug.Log("[ParticlePointCloudRenderer] Initializing...");
            
            // Setup particle system
            SetupParticleSystem();
            
            // Create test particles to verify rendering
            if (createTestParticles)
            {
                CreateTestVisualization();
            }
            
            // Start ROS connection
            StartCoroutine(ConnectToROS());
        }
        
        void SetupParticleSystem()
        {
            // Create container
            particleContainer = new GameObject("ParticleContainer");
            particleContainer.transform.SetParent(transform);
            particleContainer.transform.localPosition = offset;
            particleContainer.transform.localEulerAngles = rotation;
            particleContainer.transform.localScale = Vector3.one * scale;
            
            // Create particle system
            GameObject psObj = new GameObject("PointCloudParticles");
            psObj.transform.SetParent(particleContainer.transform);
            psObj.transform.localPosition = Vector3.zero;
            
            particleSystem = psObj.AddComponent<ParticleSystem>();
            
            // Configure main module
            var main = particleSystem.main;
            main.startLifetime = Mathf.Infinity;
            main.startSpeed = 0;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = false;
            main.prewarm = false;
            main.loop = false;
            main.startSize = particleSize;
            main.startColor = Color.white;
            
            // Disable unnecessary modules
            var emission = particleSystem.emission;
            emission.enabled = false;
            
            var shape = particleSystem.shape;
            shape.enabled = false;
            
            var velocityOverLifetime = particleSystem.velocityOverLifetime;
            velocityOverLifetime.enabled = false;
            
            var limitVelocityOverLifetime = particleSystem.limitVelocityOverLifetime;
            limitVelocityOverLifetime.enabled = false;
            
            var inheritVelocity = particleSystem.inheritVelocity;
            inheritVelocity.enabled = false;
            
            var forceOverLifetime = particleSystem.forceOverLifetime;
            forceOverLifetime.enabled = false;
            
            var colorOverLifetime = particleSystem.colorOverLifetime;
            colorOverLifetime.enabled = false;
            
            var sizeOverLifetime = particleSystem.sizeOverLifetime;
            sizeOverLifetime.enabled = false;
            
            // Configure renderer
            var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
            
            // Create default material if not assigned
            if (particleMaterial == null)
            {
                particleMaterial = CreateDefaultMaterial();
            }
            renderer.material = particleMaterial;
            
            // Set render mode to Billboard
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortMode = ParticleSystemSortMode.None;
            renderer.minParticleSize = 0.0001f;
            renderer.maxParticleSize = 1f;
            
            // Initialize particle array
            particles = new ParticleSystem.Particle[maxParticles];
            
            Debug.Log("[ParticlePointCloudRenderer] Particle system configured");
        }
        
        Material CreateDefaultMaterial()
        {
            // Try different shaders
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Mobile/Particles/Additive");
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
            mat.color = new Color(0, 1, 1, 1); // Cyan
            
            Debug.Log($"[ParticlePointCloudRenderer] Created material with shader: {shader.name}");
            return mat;
        }
        
        void CreateTestVisualization()
        {
            Debug.Log($"[ParticlePointCloudRenderer] Creating {testParticleCount} test particles...");
            
            int particleCount = Mathf.Min(testParticleCount, maxParticles);
            
            for (int i = 0; i < particleCount; i++)
            {
                // Create a sphere of test particles
                float angle = i * Mathf.PI * 2 / particleCount;
                float radius = 2f;
                float height = (i / (float)particleCount - 0.5f) * 2f;
                
                particles[i].position = new Vector3(
                    Mathf.Cos(angle) * radius * (1f - Mathf.Abs(height)),
                    height,
                    Mathf.Sin(angle) * radius * (1f - Mathf.Abs(height))
                );
                
                // Color based on position
                float hue = i / (float)particleCount;
                particles[i].startColor = Color.HSVToRGB(hue, 1f, 1f);
                particles[i].startSize = particleSize;
                particles[i].remainingLifetime = Mathf.Infinity;
            }
            
            particleSystem.SetParticles(particles, particleCount);
            particlesActive = particleCount;
            
            Debug.Log($"[ParticlePointCloudRenderer] Test particles created and set");
        }
        
        IEnumerator ConnectToROS()
        {
            yield return new WaitForSeconds(0.5f);
            
            connectionStatus = "Connecting...";
            Debug.Log($"[ParticlePointCloudRenderer] Connecting to {rosHost}:{rosPort}");
            
            ros = ROSConnection.GetOrCreateInstance();
            ros.RosIPAddress = rosHost;
            ros.RosPort = rosPort;
            ros.Connect();
            
            yield return new WaitForSeconds(1f);
            
            if (ros.HasConnectionThread)
            {
                isConnected = true;
                connectionStatus = $"Connected to {rosHost}:{rosPort}";
                Debug.Log("[ParticlePointCloudRenderer] Successfully connected to ROS");
                
                // Subscribe to point cloud topic
                ros.Subscribe<PointCloud2Msg>(pointCloudTopic, OnPointCloudReceived);
                Debug.Log($"[ParticlePointCloudRenderer] Subscribed to {pointCloudTopic}");
            }
            else
            {
                connectionStatus = "Connection failed, retrying...";
                Debug.LogWarning("[ParticlePointCloudRenderer] Connection failed, retrying...");
                yield return new WaitForSeconds(3f);
                StartCoroutine(ConnectToROS());
            }
        }
        
        void OnPointCloudReceived(PointCloud2Msg message)
        {
            try
            {
                Debug.Log($"[ParticlePointCloudRenderer] PointCloud received: {message.width}x{message.height}");
                
                // Find field offsets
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
                    Debug.LogError("[ParticlePointCloudRenderer] Missing position fields");
                    return;
                }
                
                // Process points
                int pointStep = (int)message.point_step;
                int totalPoints = message.height == 1 ? (int)message.width : (int)(message.width * message.height);
                byte[] data = message.data;
                
                pointsReceived = totalPoints;
                int particleIndex = 0;
                
                for (int i = 0; i < totalPoints && particleIndex < maxParticles; i += decimation)
                {
                    int offset = i * pointStep;
                    if (offset + pointStep > data.Length) break;
                    
                    // Read position
                    float x = BitConverter.ToSingle(data, offset + xOffset);
                    float y = BitConverter.ToSingle(data, offset + yOffset);
                    float z = BitConverter.ToSingle(data, offset + zOffset);
                    
                    // Validate point
                    if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) continue;
                    if (float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) continue;
                    if (Math.Abs(x) > 10 || Math.Abs(y) > 10 || Math.Abs(z) > 10) continue;
                    if (x == 0 && y == 0 && z == 0) continue;
                    
                    // Convert from ROS to Unity coordinates
                    particles[particleIndex].position = new Vector3(x, -y, z);
                    
                    // Set color
                    if (rgbOffset != -1 && offset + rgbOffset + 4 <= data.Length)
                    {
                        float rgbFloat = BitConverter.ToSingle(data, offset + rgbOffset);
                        uint rgb = BitConverter.ToUInt32(BitConverter.GetBytes(rgbFloat), 0);
                        
                        byte r = (byte)((rgb >> 16) & 0xFF);
                        byte g = (byte)((rgb >> 8) & 0xFF);
                        byte b = (byte)(rgb & 0xFF);
                        
                        if (r > 0 || g > 0 || b > 0)
                        {
                            particles[particleIndex].startColor = new Color32(r, g, b, 255);
                        }
                        else
                        {
                            // Depth-based color
                            float depth = z;
                            float normalizedDepth = Mathf.Clamp01(depth / 5f);
                            particles[particleIndex].startColor = Color.Lerp(Color.red, Color.blue, normalizedDepth);
                        }
                    }
                    else
                    {
                        // Default color based on height
                        float height = particles[particleIndex].position.y;
                        float normalizedHeight = Mathf.Clamp01((height + 1f) / 2f);
                        particles[particleIndex].startColor = Color.Lerp(Color.blue, Color.red, normalizedHeight);
                    }
                    
                    particles[particleIndex].startSize = particleSize;
                    particles[particleIndex].remainingLifetime = Mathf.Infinity;
                    
                    particleIndex++;
                }
                
                // Update particle system
                particlesActive = particleIndex;
                particleSystem.SetParticles(particles, particlesActive);
                
                Debug.Log($"[ParticlePointCloudRenderer] Updated {particlesActive} particles");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ParticlePointCloudRenderer] Error: {e.Message}");
            }
        }
        
        void OnGUI()
        {
            int y = 200;
            GUI.Box(new Rect(10, y, 350, 140), "Particle PointCloud Renderer");
            y += 25;
            
            GUI.Label(new Rect(20, y, 330, 20), connectionStatus);
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Topic: {pointCloudTopic}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Points Received: {pointsReceived:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Particles Active: {particlesActive:N0}");
            y += 20;
            
            GUI.Label(new Rect(20, y, 330, 20), $"Max Particles: {maxParticles:N0}");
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