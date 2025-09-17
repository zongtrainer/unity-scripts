using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Collections;
using SmartTeaching.Core;

namespace SmartTeaching.Visualization
{
    /// <summary>
    /// GPU 기반 고성능 포인트 클라우드 렌더링 컴포넌트
    /// </summary>
    public class PointCloudRenderer : MonoBehaviour
    {
        #region Render Settings
        public enum RenderMode 
        { 
            Points,      // 포인트 스프라이트
            Mesh,        // 메시 생성
            Voxels,      // 보셀 큐브
            Billboards   // 빌보드 쿼드
        }
        [Header("Rendering Mode")]
        [SerializeField] private RenderMode renderMode = RenderMode.Points;
        
        [Header("Visual Settings")]
        [SerializeField] private float pointSize = 2.0f;
        [SerializeField] private Material pointCloudMaterial;
        [SerializeField] private Shader pointCloudShader;
        
        public enum ColorMode
        {
            RGB,          // 원본 RGB 색상
            Depth,        // 깊이 기반 색상
            Height,       // 높이 기반 색상
            Normal,       // 법선 기반 색상
            Uniform       // 단일 색상
        }
        [Header("Color Mode")]
        [SerializeField] private ColorMode colorMode = ColorMode.RGB;
        [SerializeField] private Gradient depthGradient;
        [SerializeField] private Color uniformColor = Color.white;
        
        [Header("Performance")]
        [SerializeField] private int lodLevels = 3;
        [SerializeField] private bool enableFrustumCulling = true;
        #pragma warning disable 0414
        [SerializeField] private bool enableOcclusionCulling = false;
        #pragma warning restore 0414
        [SerializeField] private float lodDistance0 = 10f;
        [SerializeField] private float lodDistance1 = 25f;
        [SerializeField] private float lodDistance2 = 50f;
        #endregion

        #region Private Fields
        // 렌더링 버퍼
        private ComputeBuffer pointBuffer;
        private ComputeBuffer colorBuffer;
        private ComputeBuffer argsBuffer;
        
        // 메시 렌더링
        private Mesh pointMesh;
        private List<Matrix4x4> matrices;
        private MaterialPropertyBlock propertyBlock;
        
        // 데이터
        private Vector3[] currentPoints;
        private Color32[] currentColors;
        private int currentPointCount = 0;
        
        // LOD 관리
        private Camera mainCamera;
        private float[] lodDistances;
        private int currentLODLevel = 0;
        
        // 렌더링 상태
        private bool isInitialized = false;
        private Bounds renderBounds;
        
        // PointCloudManager 참조
        private PointCloudManager pointCloudManager;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                mainCamera = FindFirstObjectByType<Camera>();
            }
            
            InitializeLOD();
            InitializeMaterials();
            propertyBlock = new MaterialPropertyBlock();
        }

        private void Start()
        {
            // PointCloudManager 연결
            pointCloudManager = FindFirstObjectByType<PointCloudManager>();
            if (pointCloudManager != null)
            {
                pointCloudManager.OnPointCloudProcessed += UpdatePointCloud;
            }
            else
            {
                Debug.LogError("[PointCloudRenderer] PointCloudManager not found!");
            }
            
            CreatePointMesh();
        }

        private void Update()
        {
            if (!isInitialized || currentPointCount == 0) return;
            
            // LOD 업데이트
            UpdateLOD();
            
            // 렌더링 모드에 따른 렌더링
            switch (renderMode)
            {
                case RenderMode.Points:
                    RenderAsPoints();
                    break;
                case RenderMode.Mesh:
                    RenderAsMesh();
                    break;
                case RenderMode.Voxels:
                    RenderAsVoxels();
                    break;
                case RenderMode.Billboards:
                    RenderAsBillboards();
                    break;
            }
        }

        private void OnDestroy()
        {
            ReleaseBuffers();
            
            if (pointCloudManager != null)
            {
                pointCloudManager.OnPointCloudProcessed -= UpdatePointCloud;
            }
        }

        private void OnRenderObject()
        {
            if (renderMode == RenderMode.Points && isInitialized && currentPointCount > 0)
            {
                RenderPointsGPU();
            }
        }
        #endregion

        #region Initialization
        private void InitializeLOD()
        {
            lodDistances = new float[] { lodDistance0, lodDistance1, lodDistance2 };
        }

        private void InitializeMaterials()
        {
            if (pointCloudMaterial == null)
            {
                // 기본 머테리얼 생성
                if (pointCloudShader == null)
                {
                    pointCloudShader = Shader.Find("Unlit/Color");
                }
                pointCloudMaterial = new Material(pointCloudShader);
            }
            
            // 그래디언트 초기화
            if (depthGradient == null)
            {
                depthGradient = new Gradient();
                GradientColorKey[] colorKeys = new GradientColorKey[3];
                colorKeys[0] = new GradientColorKey(Color.red, 0.0f);
                colorKeys[1] = new GradientColorKey(Color.yellow, 0.5f);
                colorKeys[2] = new GradientColorKey(Color.green, 1.0f);
                
                GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
                alphaKeys[0] = new GradientAlphaKey(1.0f, 0.0f);
                alphaKeys[1] = new GradientAlphaKey(1.0f, 1.0f);
                
                depthGradient.SetKeys(colorKeys, alphaKeys);
            }
        }

        private void CreatePointMesh()
        {
            // 포인트 렌더링용 기본 메시 생성
            pointMesh = new Mesh();
            pointMesh.name = "PointCloudMesh";
            
            // 단일 포인트 버텍스
            Vector3[] vertices = new Vector3[] { Vector3.zero };
            int[] indices = new int[] { 0 };
            
            pointMesh.vertices = vertices;
            pointMesh.SetIndices(indices, MeshTopology.Points, 0);
        }
        #endregion

        #region Point Cloud Update
        private void UpdatePointCloud(Vector3[] points, Color32[] colors, Vector3[] normals)
        {
            if (points == null || points.Length == 0) return;
            
            currentPoints = points;
            currentColors = colors;
            currentPointCount = points.Length;
            
            // 렌더링 바운드 계산
            CalculateBounds();
            
            // GPU 버퍼 업데이트
            UpdateGPUBuffers();
            
            isInitialized = true;
        }

        private void CalculateBounds()
        {
            if (currentPoints == null || currentPoints.Length == 0) return;
            
            Vector3 min = currentPoints[0];
            Vector3 max = currentPoints[0];
            
            for (int i = 1; i < currentPoints.Length; i++)
            {
                min = Vector3.Min(min, currentPoints[i]);
                max = Vector3.Max(max, currentPoints[i]);
            }
            
            renderBounds = new Bounds((min + max) * 0.5f, max - min);
        }

        private void UpdateGPUBuffers()
        {
            // 기존 버퍼 해제
            ReleaseBuffers();
            
            // LOD에 따른 포인트 수 계산
            int pointCount = GetLODPointCount();
            
            // 포인트 버퍼 생성
            pointBuffer = new ComputeBuffer(pointCount, sizeof(float) * 3);
            colorBuffer = new ComputeBuffer(pointCount, sizeof(byte) * 4);
            
            // 데이터 업로드
            if (currentLODLevel == 0)
            {
                pointBuffer.SetData(currentPoints, 0, 0, pointCount);
                colorBuffer.SetData(currentColors, 0, 0, pointCount);
            }
            else
            {
                // LOD 적용된 데이터 업로드
                UploadLODData(pointCount);
            }
            
            // 머테리얼에 버퍼 설정
            if (pointCloudMaterial != null)
            {
                pointCloudMaterial.SetBuffer("_PointBuffer", pointBuffer);
                pointCloudMaterial.SetBuffer("_ColorBuffer", colorBuffer);
                pointCloudMaterial.SetFloat("_PointSize", pointSize);
                pointCloudMaterial.SetInt("_ColorMode", (int)colorMode);
            }
        }

        private void UploadLODData(int targetCount)
        {
            int skipRate = Mathf.Max(1, currentPointCount / targetCount);
            List<Vector3> lodPoints = new List<Vector3>();
            List<Color32> lodColors = new List<Color32>();
            
            for (int i = 0; i < currentPointCount; i += skipRate)
            {
                lodPoints.Add(currentPoints[i]);
                lodColors.Add(currentColors[i]);
            }
            
            pointBuffer.SetData(lodPoints.ToArray());
            colorBuffer.SetData(lodColors.ToArray());
        }
        #endregion

        #region LOD Management
        private void UpdateLOD()
        {
            if (mainCamera == null) return;
            
            float distance = Vector3.Distance(mainCamera.transform.position, renderBounds.center);
            
            int newLODLevel = 0;
            for (int i = 0; i < lodDistances.Length; i++)
            {
                if (distance > lodDistances[i])
                {
                    newLODLevel = i + 1;
                }
            }
            
            newLODLevel = Mathf.Clamp(newLODLevel, 0, lodLevels - 1);
            
            if (newLODLevel != currentLODLevel)
            {
                currentLODLevel = newLODLevel;
                UpdateGPUBuffers();
            }
        }

        private int GetLODPointCount()
        {
            if (currentLODLevel == 0) return currentPointCount;
            
            float reduction = Mathf.Pow(0.5f, currentLODLevel);
            return Mathf.Max(100, Mathf.RoundToInt(currentPointCount * reduction));
        }
        #endregion

        #region Rendering Methods
        private void RenderAsPoints()
        {
            if (!enableFrustumCulling || GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(mainCamera), renderBounds))
            {
                // GPU 인스턴싱을 사용한 포인트 렌더링은 OnRenderObject에서 처리
            }
        }

        private void RenderPointsGPU()
        {
            if (pointCloudMaterial == null || pointBuffer == null) return;
            
            pointCloudMaterial.SetPass(0);
            
            // Draw Procedural을 사용한 GPU 렌더링
            Graphics.DrawProceduralNow(MeshTopology.Points, GetLODPointCount());
        }

        private void RenderAsMesh()
        {
            // 메시 생성 및 렌더링 (간소화된 구현)
            if (matrices == null)
            {
                matrices = new List<Matrix4x4>();
            }
            
            matrices.Clear();
            
            int pointCount = GetLODPointCount();
            int batchSize = 1023; // Graphics.DrawMeshInstanced 제한
            
            for (int i = 0; i < pointCount && i < batchSize; i++)
            {
                Matrix4x4 matrix = Matrix4x4.TRS(
                    currentPoints[i],
                    Quaternion.identity,
                    Vector3.one * pointSize * 0.01f
                );
                matrices.Add(matrix);
            }
            
            if (matrices.Count > 0)
            {
                Graphics.DrawMeshInstanced(pointMesh, 0, pointCloudMaterial, matrices);
            }
        }

        private void RenderAsVoxels()
        {
            // 보셀 큐브 렌더링 (간소화된 구현)
            GameObject voxelPrefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            voxelPrefab.transform.localScale = Vector3.one * pointSize * 0.01f;
            
            // 실제 구현에서는 오브젝트 풀링 사용
            // 여기서는 개념적 구현만 제공
            
            Destroy(voxelPrefab);
        }

        private void RenderAsBillboards()
        {
            // 빌보드 쿼드 렌더링 (카메라 방향)
            if (mainCamera == null) return;
            
            Vector3 cameraForward = mainCamera.transform.forward;
            Vector3 cameraUp = mainCamera.transform.up;
            
            // 빌보드 쿼드 생성 및 렌더링
            // 실제 구현에서는 Geometry Shader 사용 권장
        }
        #endregion

        #region Color Processing
        private Color32 ProcessColor(Vector3 point, Color32 originalColor, Vector3 normal)
        {
            switch (colorMode)
            {
                case ColorMode.RGB:
                    return originalColor;
                    
                case ColorMode.Depth:
                    float depth = Vector3.Distance(mainCamera.transform.position, point);
                    float normalizedDepth = Mathf.Clamp01(depth / 10f);
                    Color depthColor = depthGradient.Evaluate(normalizedDepth);
                    return depthColor;
                    
                case ColorMode.Height:
                    float height = point.y;
                    float normalizedHeight = Mathf.Clamp01((height + 5f) / 10f);
                    Color heightColor = depthGradient.Evaluate(normalizedHeight);
                    return heightColor;
                    
                case ColorMode.Normal:
                    Color normalColor = new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f
                    );
                    return normalColor;
                    
                case ColorMode.Uniform:
                    return uniformColor;
                    
                default:
                    return originalColor;
            }
        }
        #endregion

        #region Cleanup
        private void ReleaseBuffers()
        {
            if (pointBuffer != null)
            {
                pointBuffer.Release();
                pointBuffer = null;
            }
            
            if (colorBuffer != null)
            {
                colorBuffer.Release();
                colorBuffer = null;
            }
            
            if (argsBuffer != null)
            {
                argsBuffer.Release();
                argsBuffer = null;
            }
        }
        #endregion

        #region Public API
        public void SetRenderMode(RenderMode mode)
        {
            renderMode = mode;
        }

        public void SetColorMode(ColorMode mode)
        {
            colorMode = mode;
            if (isInitialized)
            {
                UpdateGPUBuffers();
            }
        }

        public void SetPointSize(float size)
        {
            pointSize = Mathf.Max(0.1f, size);
            if (pointCloudMaterial != null)
            {
                pointCloudMaterial.SetFloat("_PointSize", pointSize);
            }
        }

        public int GetCurrentPointCount()
        {
            return GetLODPointCount();
        }

        public Bounds GetRenderBounds()
        {
            return renderBounds;
        }
        #endregion
    }
}