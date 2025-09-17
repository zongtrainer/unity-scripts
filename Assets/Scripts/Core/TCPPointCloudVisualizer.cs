using UnityEngine;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace SmartTeaching.Core
{
    [RequireComponent(typeof(UnityTCPClient))]
    public class TCPPointCloudVisualizer : MonoBehaviour
    {
        [Header("Visualization Settings")]
        [SerializeField] private GameObject pointPrefab;
        [SerializeField] private float pointSize = 0.01f;
        [SerializeField] private Material pointMaterial;
        [SerializeField] private int maxPoints = 10000;
        [SerializeField] private bool useParticleSystem = true;
        
        [Header("Transform Settings")]
        [SerializeField] private Vector3 pointCloudOffset = Vector3.zero;
        [SerializeField] private Vector3 pointCloudRotation = new Vector3(0, 0, 0);
        [SerializeField] private float pointCloudScale = 1f;
        
        [Header("Debug")]
        [SerializeField] private bool showDebugInfo = true;
        [SerializeField] private int totalPointsReceived = 0;
        [SerializeField] private int currentPointCount = 0;
        [SerializeField] private float lastUpdateTime = 0;
        
        private UnityTCPClient tcpClient;
        private new ParticleSystem particleSystem;  // 'new' keyword to hide inherited member
        private ParticleSystem.Particle[] particles;
        private List<GameObject> pointObjects = new List<GameObject>();
        private Mesh pointCloudMesh;
        private List<Vector3> vertices = new List<Vector3>();
        private List<Color> colors = new List<Color>();
        
        void Start()
        {
            tcpClient = GetComponent<UnityTCPClient>();
            if (tcpClient == null)
            {
                Debug.LogError("[TCPPointCloudVisualizer] UnityTCPClient component not found!");
                return;
            }
            
            // Subscribe to point cloud events
            tcpClient.OnPointCloudReceived += OnPointCloudReceived;
            tcpClient.OnConnectionStatusChanged += OnConnectionStatusChanged;
            
            SetupVisualization();
        }
        
        void SetupVisualization()
        {
            if (useParticleSystem)
            {
                // Create particle system for efficient rendering
                GameObject psGO = new GameObject("PointCloudParticles");
                psGO.transform.SetParent(transform);
                psGO.transform.localPosition = pointCloudOffset;
                psGO.transform.localEulerAngles = pointCloudRotation;
                
                particleSystem = psGO.AddComponent<ParticleSystem>();
                var main = particleSystem.main;
                main.loop = false;
                main.playOnAwake = false;
                main.maxParticles = maxPoints;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                
                var emission = particleSystem.emission;
                emission.enabled = false;
                
                var shape = particleSystem.shape;
                shape.enabled = false;
                
                var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
                renderer.material = pointMaterial ?? CreateDefaultMaterial();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                
                particles = new ParticleSystem.Particle[maxPoints];
            }
            else
            {
                // Create mesh for point cloud
                GameObject meshGO = new GameObject("PointCloudMesh");
                meshGO.transform.SetParent(transform);
                meshGO.transform.localPosition = pointCloudOffset;
                meshGO.transform.localEulerAngles = pointCloudRotation;
                
                var meshFilter = meshGO.AddComponent<MeshFilter>();
                var meshRenderer = meshGO.AddComponent<MeshRenderer>();
                
                pointCloudMesh = new Mesh();
                pointCloudMesh.name = "PointCloud";
                meshFilter.mesh = pointCloudMesh;
                meshRenderer.material = pointMaterial ?? CreateDefaultMaterial();
            }
            
            Debug.Log("[TCPPointCloudVisualizer] Visualization setup complete");
        }
        
        Material CreateDefaultMaterial()
        {
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = Color.cyan;
            return mat;
        }
        
        void OnPointCloudReceived(JObject pointCloudData)
        {
            try
            {
                // Parse point cloud data
                JArray pointsArray = pointCloudData["points"] as JArray;
                if (pointsArray == null)
                {
                    Debug.LogWarning("[TCPPointCloudVisualizer] No points array in message");
                    return;
                }
                
                int width = pointCloudData["width"]?.Value<int>() ?? 0;
                int height = pointCloudData["height"]?.Value<int>() ?? 0;
                float timestamp = pointCloudData["timestamp"]?.Value<float>() ?? 0;
                
                // Clear previous points
                vertices.Clear();
                colors.Clear();
                
                // Parse points
                int pointCount = 0;
                foreach (JArray point in pointsArray)
                {
                    if (pointCount >= maxPoints) break;
                    
                    float x = point[0].Value<float>();
                    float y = point[1].Value<float>();
                    float z = point[2].Value<float>();
                    
                    // Transform from ROS coordinate system to Unity
                    // ROS: X-forward, Y-left, Z-up
                    // Unity: X-right, Y-up, Z-forward
                    Vector3 unityPoint = new Vector3(-y, z, x) * pointCloudScale;
                    
                    vertices.Add(unityPoint);
                    colors.Add(GetColorFromDepth(z));
                    
                    pointCount++;
                }
                
                currentPointCount = pointCount;
                totalPointsReceived += pointCount;
                lastUpdateTime = Time.time;
                
                // Update visualization
                UpdateVisualization();
                
                if (showDebugInfo)
                {
                    Debug.Log($"[TCPPointCloudVisualizer] Received {pointCount} points (timestamp: {timestamp})");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[TCPPointCloudVisualizer] Error processing point cloud: {e.Message}");
            }
        }
        
        void UpdateVisualization()
        {
            if (useParticleSystem && particleSystem != null)
            {
                // Update particle system
                int particleCount = Mathf.Min(vertices.Count, maxPoints);
                
                for (int i = 0; i < particleCount; i++)
                {
                    particles[i].position = vertices[i];
                    particles[i].startColor = colors[i];
                    particles[i].startSize = pointSize;
                    particles[i].remainingLifetime = 1000f;
                }
                
                particleSystem.SetParticles(particles, particleCount);
            }
            else if (pointCloudMesh != null)
            {
                // Update mesh
                pointCloudMesh.Clear();
                
                if (vertices.Count > 0)
                {
                    pointCloudMesh.SetVertices(vertices);
                    pointCloudMesh.SetColors(colors);
                    
                    // Create indices for point topology
                    int[] indices = new int[vertices.Count];
                    for (int i = 0; i < vertices.Count; i++)
                    {
                        indices[i] = i;
                    }
                    
                    pointCloudMesh.SetIndices(indices, MeshTopology.Points, 0);
                    pointCloudMesh.RecalculateBounds();
                }
            }
        }
        
        Color GetColorFromDepth(float depth)
        {
            // Color based on depth
            float normalizedDepth = Mathf.Clamp01(depth / 5f); // Assume max depth of 5 meters
            return Color.Lerp(Color.red, Color.blue, normalizedDepth);
        }
        
        void OnConnectionStatusChanged(bool connected)
        {
            if (connected)
            {
                Debug.Log("[TCPPointCloudVisualizer] Connected to unity_bridge_node");
            }
            else
            {
                Debug.LogWarning("[TCPPointCloudVisualizer] Disconnected from unity_bridge_node");
            }
        }
        
        void OnDestroy()
        {
            if (tcpClient != null)
            {
                tcpClient.OnPointCloudReceived -= OnPointCloudReceived;
                tcpClient.OnConnectionStatusChanged -= OnConnectionStatusChanged;
            }
            
            // Clean up
            if (pointCloudMesh != null)
            {
                Destroy(pointCloudMesh);
            }
            
            foreach (var point in pointObjects)
            {
                if (point != null) Destroy(point);
            }
        }
        
        void OnGUI()
        {
            if (!showDebugInfo) return;
            
            int y = 140;
            int lineHeight = 20;
            
            GUI.Box(new Rect(10, y, 300, 100), "Point Cloud Visualizer");
            y += 25;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Current Points: {currentPointCount}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Total Received: {totalPointsReceived}");
            y += lineHeight;
            
            GUI.Label(new Rect(20, y, 280, lineHeight), 
                $"Last Update: {Time.time - lastUpdateTime:F1}s ago");
        }
    }
}