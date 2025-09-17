using System.Collections.Generic;
using UnityEngine;

namespace SmartTeaching.Visualization
{
    /// <summary>
    /// High-performance point cloud renderer using GPU instancing
    /// </summary>
    public class OptimizedPointCloudRenderer : MonoBehaviour
    {
        [Header("Rendering Settings")]
        [SerializeField] private Material pointMaterial;
        [SerializeField] private Mesh pointMesh;
        [SerializeField] private int maxPoints = 10000;
        [SerializeField] private float pointSize = 0.05f;
        [SerializeField] private bool useGPUInstancing = true;
        
        [Header("Performance")]
        [SerializeField] private int batchSize = 1023; // GPU instancing limit
        [SerializeField] private bool useLOD = true;
        [SerializeField] private float lodDistance = 50f;
        
        [Header("Debug")]
        [SerializeField] private bool showStats = true;
        
        // Data arrays
        private Matrix4x4[] matrices;
        private Vector4[] colors;
        private MaterialPropertyBlock propertyBlock;
        
        // Current data
        private Vector3[] currentPoints;
        private Color[] currentColors;
        private int activePointCount = 0;
        
        // Stats
        private int framesRendered = 0;
        private float lastFPSUpdate = 0f;
        private float currentFPS = 0f;
        
        private void Start()
        {
            InitializeRenderer();
        }
        
        private void InitializeRenderer()
        {
            // Create default material if not assigned
            if (pointMaterial == null)
            {
                CreateDefaultMaterial();
            }
            
            // Create default mesh if not assigned
            if (pointMesh == null)
            {
                CreateDefaultMesh();
            }
            
            // Initialize arrays
            matrices = new Matrix4x4[batchSize];
            colors = new Vector4[batchSize];
            propertyBlock = new MaterialPropertyBlock();
            
            Debug.Log($"[OptimizedRenderer] Initialized with batch size: {batchSize}");
        }
        
        private void CreateDefaultMaterial()
        {
            pointMaterial = new Material(Shader.Find("Standard"));
            pointMaterial.enableInstancing = true;
            pointMaterial.SetFloat("_Metallic", 0f);
            pointMaterial.SetFloat("_Glossiness", 0.5f);
            
            Debug.Log("[OptimizedRenderer] Created default material");
        }
        
        private void CreateDefaultMesh()
        {
            pointMesh = CreateSphereMesh(8, 6); // Low-poly sphere for performance
            Debug.Log("[OptimizedRenderer] Created default sphere mesh");
        }
        
        private Mesh CreateSphereMesh(int longitudeSegments, int latitudeSegments)
        {
            Mesh mesh = new Mesh();
            
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            
            float radius = 0.5f;
            
            // Generate vertices
            for (int lat = 0; lat <= latitudeSegments; lat++)
            {
                float theta = lat * Mathf.PI / latitudeSegments;
                float sinTheta = Mathf.Sin(theta);
                float cosTheta = Mathf.Cos(theta);
                
                for (int lon = 0; lon <= longitudeSegments; lon++)
                {
                    float phi = lon * 2 * Mathf.PI / longitudeSegments;
                    float sinPhi = Mathf.Sin(phi);
                    float cosPhi = Mathf.Cos(phi);
                    
                    Vector3 vertex = new Vector3(
                        radius * sinTheta * cosPhi,
                        radius * cosTheta,
                        radius * sinTheta * sinPhi
                    );
                    
                    vertices.Add(vertex);
                    normals.Add(vertex.normalized);
                    uvs.Add(new Vector2((float)lon / longitudeSegments, (float)lat / latitudeSegments));
                }
            }
            
            // Generate triangles
            for (int lat = 0; lat < latitudeSegments; lat++)
            {
                for (int lon = 0; lon < longitudeSegments; lon++)
                {
                    int current = lat * (longitudeSegments + 1) + lon;
                    int next = current + longitudeSegments + 1;
                    
                    triangles.Add(current);
                    triangles.Add(next);
                    triangles.Add(current + 1);
                    
                    triangles.Add(current + 1);
                    triangles.Add(next);
                    triangles.Add(next + 1);
                }
            }
            
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.normals = normals.ToArray();
            mesh.uv = uvs.ToArray();
            
            return mesh;
        }
        
        public void UpdatePointCloud(Vector3[] points, Color[] colors)
        {
            if (points == null || points.Length == 0)
            {
                activePointCount = 0;
                return;
            }
            
            currentPoints = points;
            currentColors = colors;
            activePointCount = Mathf.Min(points.Length, maxPoints);
            
            Debug.Log($"[OptimizedRenderer] Updated with {activePointCount} points");
        }
        
        // Overload for Color32 arrays
        public void UpdatePointCloud(Vector3[] points, Color32[] colors)
        {
            if (points == null || points.Length == 0)
            {
                activePointCount = 0;
                return;
            }
            
            currentPoints = points;
            currentColors = new Color[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                currentColors[i] = colors[i];
            }
            activePointCount = Mathf.Min(points.Length, maxPoints);
            
            Debug.Log($"[OptimizedRenderer] Updated with {activePointCount} points (Color32)");
        }
        
        private void Update()
        {
            if (activePointCount > 0)
            {
                RenderPointCloud();
            }
            
            UpdateStats();
        }
        
        private void RenderPointCloud()
        {
            if (!useGPUInstancing || !SystemInfo.supportsInstancing)
            {
                RenderIndividualPoints();
                return;
            }
            
            Camera cam = Camera.main;
            if (cam == null) return;
            
            Vector3 cameraPos = cam.transform.position;
            
            // Render in batches
            int remaining = activePointCount;
            int offset = 0;
            
            while (remaining > 0)
            {
                int batchCount = Mathf.Min(remaining, batchSize);
                
                // Prepare batch data
                for (int i = 0; i < batchCount; i++)
                {
                    Vector3 point = currentPoints[offset + i];
                    Color color = (currentColors != null && offset + i < currentColors.Length) 
                        ? currentColors[offset + i] 
                        : Color.white;
                    
                    // Apply LOD
                    float distance = Vector3.Distance(point, cameraPos);
                    float scale = useLOD ? GetLODScale(distance) : pointSize;
                    
                    matrices[i] = Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * scale);
                    colors[i] = new Vector4(color.r, color.g, color.b, color.a);
                }
                
                // Set color array
                propertyBlock.SetVectorArray("_Color", colors);
                
                // Render batch
                Graphics.DrawMeshInstanced(
                    pointMesh,
                    0,
                    pointMaterial,
                    matrices,
                    batchCount,
                    propertyBlock
                );
                
                remaining -= batchCount;
                offset += batchCount;
            }
        }
        
        private void RenderIndividualPoints()
        {
            // Fallback for systems that don't support GPU instancing
            for (int i = 0; i < activePointCount; i++)
            {
                Vector3 point = currentPoints[i];
                Color color = (currentColors != null && i < currentColors.Length) 
                    ? currentColors[i] 
                    : Color.white;
                
                Matrix4x4 matrix = Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * pointSize);
                
                propertyBlock.SetColor("_Color", color);
                
                Graphics.DrawMesh(pointMesh, matrix, pointMaterial, 0, null, 0, propertyBlock);
            }
        }
        
        private float GetLODScale(float distance)
        {
            if (distance < lodDistance * 0.5f)
                return pointSize;
            else if (distance < lodDistance)
                return pointSize * 0.7f;
            else if (distance < lodDistance * 2f)
                return pointSize * 0.5f;
            else
                return pointSize * 0.3f;
        }
        
        private void UpdateStats()
        {
            framesRendered++;
            
            if (Time.time - lastFPSUpdate >= 1f)
            {
                currentFPS = framesRendered / (Time.time - lastFPSUpdate);
                framesRendered = 0;
                lastFPSUpdate = Time.time;
            }
        }
        
        private void OnGUI()
        {
            if (!showStats) return;
            
            GUI.Box(new Rect(10, 10, 200, 100), "Point Cloud Stats");
            GUI.Label(new Rect(20, 30, 180, 20), $"Points: {activePointCount}");
            GUI.Label(new Rect(20, 50, 180, 20), $"FPS: {currentFPS:F1}");
            GUI.Label(new Rect(20, 70, 180, 20), $"GPU Instancing: {(useGPUInstancing && SystemInfo.supportsInstancing ? "ON" : "OFF")}");
        }
        
        // Public properties
        public int ActivePointCount => activePointCount;
        public float CurrentFPS => currentFPS;
        public bool IsGPUInstancingSupported => SystemInfo.supportsInstancing;
        
        // Public methods
        public void SetPointSize(float size)
        {
            pointSize = Mathf.Max(0.01f, size);
        }
        
        public void SetMaxPoints(int count)
        {
            maxPoints = Mathf.Max(1, count);
        }
        
        public void EnableLOD(bool enable)
        {
            useLOD = enable;
        }
        
        public void ClearPointCloud()
        {
            activePointCount = 0;
            currentPoints = null;
            currentColors = null;
        }
    }
}