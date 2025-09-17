using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Communication;
using PointCloud2Msg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointCloud2Msg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Intel RealSense D455 포인트 클라우드 데이터 관리 및 처리
    /// </summary>
    public class PointCloudManager : MonoBehaviour
    {
        #region Configuration
        [Header("Point Cloud Settings")]
        [SerializeField] private int maxPointCount = 1000000;
        [SerializeField] private float voxelSize = 0.005f; // 5mm
        [SerializeField] private bool enableDownsampling = true;
        [SerializeField] private bool enableFiltering = true;
        
        [Header("Filtering Options")]
        [SerializeField] private bool applyVoxelFilter = true;
        [SerializeField] private bool applyStatisticalOutlierRemoval = false;
        #pragma warning disable 0414
        [SerializeField] private int statisticalNeighbors = 20;
        [SerializeField] private float statisticalStdDevMultiplier = 2.0f;
        #pragma warning restore 0414
        [SerializeField] private bool applyRadiusOutlierRemoval = false;
        [SerializeField] private float radiusSearchRadius = 0.05f;
        [SerializeField] private int radiusMinNeighbors = 10;
        
        [Header("Performance")]
        [SerializeField] private bool useJobSystem = true;
        [SerializeField] private int batchSize = 1024;
        [SerializeField] private float updateInterval = 0.033f; // 30 FPS
        #endregion

        #region Private Fields
        private NativeArray<float3> pointPositions;
        private NativeArray<Color32> pointColors;
        private NativeArray<float3> pointNormals;
        
        private List<Vector3> processedPoints;
        private List<Color32> processedColors;
        private List<Vector3> processedNormals;
        
        private float lastUpdateTime;
        private bool isProcessing = false;
        
        // ROS2 Bridge reference
        private ROS2Bridge ros2Bridge;
        
        // 이벤트
        public event Action<Vector3[], Color32[], Vector3[]> OnPointCloudProcessed;
        public event Action<int> OnPointCountChanged;
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            InitializeBuffers();
            processedPoints = new List<Vector3>(maxPointCount);
            processedColors = new List<Color32>(maxPointCount);
            processedNormals = new List<Vector3>(maxPointCount);
        }

        private void Start()
        {
            // ROS2Bridge 컴포넌트 찾기
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            if (ros2Bridge != null)
            {
                ros2Bridge.OnPointCloudReceived += HandlePointCloudMessage;
            }
            else
            {
                Debug.LogError("[PointCloudManager] ROS2Bridge not found!");
            }
        }

        private void OnDestroy()
        {
            DisposeBuffers();
            
            if (ros2Bridge != null)
            {
                ros2Bridge.OnPointCloudReceived -= HandlePointCloudMessage;
            }
        }
        #endregion

        #region Initialization
        private void InitializeBuffers()
        {
            pointPositions = new NativeArray<float3>(maxPointCount, Allocator.Persistent);
            pointColors = new NativeArray<Color32>(maxPointCount, Allocator.Persistent);
            pointNormals = new NativeArray<float3>(maxPointCount, Allocator.Persistent);
        }

        private void DisposeBuffers()
        {
            if (pointPositions.IsCreated) pointPositions.Dispose();
            if (pointColors.IsCreated) pointColors.Dispose();
            if (pointNormals.IsCreated) pointNormals.Dispose();
        }
        #endregion

        #region PointCloud Processing
        private void HandlePointCloudMessage(PointCloud2Msg message)
        {
            if (isProcessing || Time.time - lastUpdateTime < updateInterval)
            {
                return;
            }

            StartCoroutine(ProcessPointCloudAsync(message));
        }

        private IEnumerator ProcessPointCloudAsync(PointCloud2Msg message)
        {
            isProcessing = true;
            lastUpdateTime = Time.time;

            // 1. 포인트 클라우드 디코딩
            yield return StartCoroutine(DecodePointCloud(message));

            // 2. 좌표계 변환 (ROS -> Unity)
            if (useJobSystem)
            {
                var transformJob = new TransformPointsJob
                {
                    points = pointPositions,
                    rosToUnityMatrix = GetROSToUnityMatrix()
                };
                
                var handle = transformJob.Schedule(processedPoints.Count, batchSize);
                handle.Complete();
            }
            else
            {
                TransformPointsToUnity();
            }

            // 3. 필터링 적용
            if (enableFiltering)
            {
                if (applyVoxelFilter)
                {
                    yield return StartCoroutine(ApplyVoxelFilterAsync());
                }
                
                if (applyStatisticalOutlierRemoval)
                {
                    yield return StartCoroutine(ApplyStatisticalOutlierRemovalAsync());
                }
                
                if (applyRadiusOutlierRemoval)
                {
                    yield return StartCoroutine(ApplyRadiusOutlierRemovalAsync());
                }
            }

            // 4. 다운샘플링
            if (enableDownsampling && processedPoints.Count > maxPointCount)
            {
                DownsamplePoints();
            }

            // 5. 이벤트 발생
            OnPointCloudProcessed?.Invoke(
                processedPoints.ToArray(),
                processedColors.ToArray(),
                processedNormals.ToArray()
            );
            
            OnPointCountChanged?.Invoke(processedPoints.Count);

            isProcessing = false;
        }

        private IEnumerator DecodePointCloud(PointCloud2Msg message)
        {
            processedPoints.Clear();
            processedColors.Clear();
            processedNormals.Clear();

            int pointStep = (int)message.point_step;
            int numPoints = (int)(message.width * message.height);
            
            // 필드 오프셋 찾기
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
                Debug.LogError("[PointCloudManager] Invalid PointCloud2 format: missing xyz fields");
                yield break;
            }

            // 포인트 데이터 추출
            for (int i = 0; i < numPoints && processedPoints.Count < maxPointCount; i++)
            {
                int baseIndex = i * pointStep;
                
                // 위치 추출
                float x = BitConverter.ToSingle(message.data, baseIndex + xOffset);
                float y = BitConverter.ToSingle(message.data, baseIndex + yOffset);
                float z = BitConverter.ToSingle(message.data, baseIndex + zOffset);
                
                // NaN 체크
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z))
                {
                    continue;
                }
                
                processedPoints.Add(new Vector3(x, y, z));
                
                // 색상 추출
                if (rgbOffset != -1)
                {
                    uint rgb = BitConverter.ToUInt32(message.data, baseIndex + rgbOffset);
                    byte r = (byte)((rgb >> 16) & 0xFF);
                    byte g = (byte)((rgb >> 8) & 0xFF);
                    byte b = (byte)(rgb & 0xFF);
                    processedColors.Add(new Color32(r, g, b, 255));
                }
                else
                {
                    // 깊이 기반 색상
                    float depth = z;
                    byte intensity = (byte)Mathf.Clamp(255 - (depth * 50), 0, 255);
                    processedColors.Add(new Color32(intensity, intensity, intensity, 255));
                }
                
                // 프레임 간격으로 yield
                if (i % 10000 == 0)
                {
                    yield return null;
                }
            }
        }

        private void TransformPointsToUnity()
        {
            // ROS 좌표계 -> Unity 좌표계 변환
            // ROS: X-forward, Y-left, Z-up
            // Unity: X-right, Y-up, Z-forward
            for (int i = 0; i < processedPoints.Count; i++)
            {
                Vector3 rosPoint = processedPoints[i];
                Vector3 unityPoint = new Vector3(
                    -rosPoint.y,  // ROS Y -> Unity -X
                    rosPoint.z,   // ROS Z -> Unity Y
                    rosPoint.x    // ROS X -> Unity Z
                );
                processedPoints[i] = unityPoint;
            }
        }

        private float4x4 GetROSToUnityMatrix()
        {
            // ROS to Unity 변환 행렬
            return new float4x4(
                0, -1, 0, 0,  // X axis
                0, 0, 1, 0,   // Y axis
                1, 0, 0, 0,   // Z axis
                0, 0, 0, 1    // Translation
            );
        }
        #endregion

        #region Filtering Methods
        private IEnumerator ApplyVoxelFilterAsync()
        {
            Dictionary<Vector3Int, List<int>> voxelGrid = new Dictionary<Vector3Int, List<int>>();
            
            // 포인트를 보셀 그리드에 할당
            for (int i = 0; i < processedPoints.Count; i++)
            {
                Vector3Int voxelKey = new Vector3Int(
                    Mathf.FloorToInt(processedPoints[i].x / voxelSize),
                    Mathf.FloorToInt(processedPoints[i].y / voxelSize),
                    Mathf.FloorToInt(processedPoints[i].z / voxelSize)
                );
                
                if (!voxelGrid.ContainsKey(voxelKey))
                {
                    voxelGrid[voxelKey] = new List<int>();
                }
                voxelGrid[voxelKey].Add(i);
                
                if (i % 10000 == 0)
                {
                    yield return null;
                }
            }
            
            // 각 보셀의 중심점 계산
            List<Vector3> filteredPoints = new List<Vector3>();
            List<Color32> filteredColors = new List<Color32>();
            
            foreach (var voxel in voxelGrid)
            {
                Vector3 avgPoint = Vector3.zero;
                Color32 avgColor = new Color32(0, 0, 0, 255);
                int r = 0, g = 0, b = 0;
                
                foreach (int idx in voxel.Value)
                {
                    avgPoint += processedPoints[idx];
                    r += processedColors[idx].r;
                    g += processedColors[idx].g;
                    b += processedColors[idx].b;
                }
                
                int count = voxel.Value.Count;
                avgPoint /= count;
                avgColor = new Color32(
                    (byte)(r / count),
                    (byte)(g / count),
                    (byte)(b / count),
                    255
                );
                
                filteredPoints.Add(avgPoint);
                filteredColors.Add(avgColor);
            }
            
            processedPoints = filteredPoints;
            processedColors = filteredColors;
        }

        private IEnumerator ApplyStatisticalOutlierRemovalAsync()
        {
            // KD-Tree를 사용한 통계적 이상치 제거
            // 구현 간소화를 위해 기본 구현
            yield return null;
            
            // TODO: KD-Tree 기반 최근접 이웃 탐색 및 통계적 필터링 구현
        }

        private IEnumerator ApplyRadiusOutlierRemovalAsync()
        {
            List<Vector3> filteredPoints = new List<Vector3>();
            List<Color32> filteredColors = new List<Color32>();
            
            for (int i = 0; i < processedPoints.Count; i++)
            {
                int neighborCount = 0;
                Vector3 currentPoint = processedPoints[i];
                
                // 반경 내 이웃 카운트
                for (int j = 0; j < processedPoints.Count; j++)
                {
                    if (i != j)
                    {
                        float distance = Vector3.Distance(currentPoint, processedPoints[j]);
                        if (distance <= radiusSearchRadius)
                        {
                            neighborCount++;
                            if (neighborCount >= radiusMinNeighbors)
                            {
                                break;
                            }
                        }
                    }
                }
                
                // 최소 이웃 수 조건 충족 시 포인트 유지
                if (neighborCount >= radiusMinNeighbors)
                {
                    filteredPoints.Add(processedPoints[i]);
                    filteredColors.Add(processedColors[i]);
                }
                
                if (i % 1000 == 0)
                {
                    yield return null;
                }
            }
            
            processedPoints = filteredPoints;
            processedColors = filteredColors;
        }

        private void DownsamplePoints()
        {
            float ratio = (float)maxPointCount / processedPoints.Count;
            List<Vector3> downsampledPoints = new List<Vector3>();
            List<Color32> downsampledColors = new List<Color32>();
            
            for (int i = 0; i < processedPoints.Count; i++)
            {
                if (UnityEngine.Random.value < ratio)
                {
                    downsampledPoints.Add(processedPoints[i]);
                    downsampledColors.Add(processedColors[i]);
                }
            }
            
            processedPoints = downsampledPoints;
            processedColors = downsampledColors;
        }
        #endregion

        #region Job System
        [BurstCompile]
        private struct TransformPointsJob : IJobParallelFor
        {
            public NativeArray<float3> points;
            [ReadOnly] public float4x4 rosToUnityMatrix;

            public void Execute(int index)
            {
                float4 point = new float4(points[index], 1.0f);
                float4 transformed = math.mul(rosToUnityMatrix, point);
                points[index] = transformed.xyz;
            }
        }
        #endregion

        #region Public API
        public Vector3[] GetCurrentPoints() => processedPoints.ToArray();
        public Color32[] GetCurrentColors() => processedColors.ToArray();
        public int GetPointCount() => processedPoints.Count;
        
        public void SetMaxPoints(int max)
        {
            maxPointCount = Mathf.Max(1000, max);
            // 버퍼 재할당
            DisposeBuffers();
            InitializeBuffers();
        }
        
        public void SetVoxelSize(float size)
        {
            voxelSize = Mathf.Max(0.001f, size);
        }
        
        public void ToggleFiltering(bool enable)
        {
            enableFiltering = enable;
        }
        #endregion
    }
}