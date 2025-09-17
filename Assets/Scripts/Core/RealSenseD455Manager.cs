using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using SmartTeaching.Communication;
using PointCloud2Msg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointCloud2Msg;
using ImageMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.ImageMsg;

namespace SmartTeaching.Core
{
    /// <summary>
    /// Intel RealSense D455 카메라 통합 관리자
    /// 포인트클라우드, RGB, Depth 이미지 수집 및 처리
    /// </summary>
    public class RealSenseD455Manager : MonoBehaviour
    {
        #region Configuration
        [Header("RealSense D455 Settings")]
        [SerializeField] private bool enablePointCloud = true;
        [SerializeField] private bool enableRGBImage = true;
        [SerializeField] private bool enableDepthImage = true;
        #pragma warning disable 0414
        [SerializeField] private bool enableAlignedDepthToColor = true;
        #pragma warning restore 0414
        
        [Header("Camera Parameters")]
        [SerializeField] private int imageWidth = 1280;
        [SerializeField] private int imageHeight = 720;
        [SerializeField] private int depthWidth = 848;
        [SerializeField] private int depthHeight = 480;
        #pragma warning disable 0414
        [SerializeField] private float depthScale = 0.001f; // meters per unit
        [SerializeField] private float frameRate = 30f;
        #pragma warning restore 0414
        
        [Header("Point Cloud Settings")]
        [SerializeField] private int maxPointCount = 1000000;
        [SerializeField] private float voxelSize = 0.005f; // 5mm
        [SerializeField] private float minDepth = 0.3f; // 30cm
        [SerializeField] private float maxDepth = 10.0f; // 10m
        [SerializeField] private bool enableFiltering = true;
        
        [Header("Performance")]
        [SerializeField] private bool useJobSystem = true;
        [SerializeField] private int batchSize = 1024;
        [SerializeField] private float updateInterval = 0.033f; // 30 FPS
        #endregion

        #region Private Fields
        // Data buffers
        private NativeArray<float3> pointPositions;
        private NativeArray<Color32> pointColors;
        private Texture2D rgbTexture;
        private Texture2D depthTexture;
        private RenderTexture depthColorized;
        
        // Processing state
        private bool isProcessing = false;
        private float lastUpdateTime;
        private int currentPointCount = 0;
        
        // Camera intrinsics (D455 default values)
        #pragma warning disable 0414
        private float fx = 644.07f; // focal length x
        private float fy = 644.07f; // focal length y
        private float ppx = 640.0f; // principal point x
        private float ppy = 360.0f; // principal point y
        #pragma warning restore 0414
        
        // ROS2 Bridge reference
        private ROS2Bridge ros2Bridge;
        
        // Statistics
        private int totalPointsReceived = 0;
        private int totalRGBFrames = 0;
        private int totalDepthFrames = 0;
        private float dataRate = 0f;
        
        // Events
        public event Action<Vector3[], Color32[]> OnPointCloudProcessed;
        public event Action<Texture2D> OnRGBImageReceived;
        public event Action<Texture2D> OnDepthImageReceived;
        #pragma warning disable 0067 // Event is never used
        public event Action<CameraInfo> OnCameraInfoReceived;
        #pragma warning restore 0067
        #endregion

        #region Unity Lifecycle
        private void Awake()
        {
            InitializeBuffers();
            InitializeTextures();
        }

        private void Start()
        {
            ConnectToROS2Bridge();
            StartCoroutine(UpdateStatistics());
        }

        private void OnDestroy()
        {
            DisposeBuffers();
            DisconnectFromROS2Bridge();
        }
        #endregion

        #region Initialization
        private void InitializeBuffers()
        {
            pointPositions = new NativeArray<float3>(maxPointCount, Allocator.Persistent);
            pointColors = new NativeArray<Color32>(maxPointCount, Allocator.Persistent);
        }

        private void InitializeTextures()
        {
            rgbTexture = new Texture2D(imageWidth, imageHeight, TextureFormat.RGB24, false);
            depthTexture = new Texture2D(depthWidth, depthHeight, TextureFormat.R16, false);
            depthColorized = new RenderTexture(depthWidth, depthHeight, 0, RenderTextureFormat.ARGB32);
        }

        private void ConnectToROS2Bridge()
        {
            ros2Bridge = FindFirstObjectByType<ROS2Bridge>();
            if (ros2Bridge != null)
            {
                if (enablePointCloud)
                    ros2Bridge.OnPointCloudReceived += HandlePointCloudMessage;
                if (enableRGBImage)
                    ros2Bridge.OnRGBImageReceived += HandleRGBImageMessage;
                if (enableDepthImage)
                    ros2Bridge.OnDepthImageReceived += HandleDepthImageMessage;
                
                Debug.Log("[RealSenseD455Manager] Connected to ROS2Bridge");
            }
            else
            {
                Debug.LogError("[RealSenseD455Manager] ROS2Bridge not found!");
            }
        }

        private void DisconnectFromROS2Bridge()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.OnPointCloudReceived -= HandlePointCloudMessage;
                ros2Bridge.OnRGBImageReceived -= HandleRGBImageMessage;
                ros2Bridge.OnDepthImageReceived -= HandleDepthImageMessage;
            }
        }

        private void DisposeBuffers()
        {
            if (pointPositions.IsCreated) pointPositions.Dispose();
            if (pointColors.IsCreated) pointColors.Dispose();
        }
        #endregion

        #region Point Cloud Processing
        private void HandlePointCloudMessage(PointCloud2Msg message)
        {
            if (isProcessing || Time.time - lastUpdateTime < updateInterval)
                return;

            StartCoroutine(ProcessPointCloudAsync(message));
        }

        private IEnumerator ProcessPointCloudAsync(PointCloud2Msg message)
        {
            isProcessing = true;
            lastUpdateTime = Time.time;

            // Extract point cloud data
            yield return StartCoroutine(ExtractPointCloudData(message));

            // Apply filtering if enabled
            if (enableFiltering)
            {
                yield return StartCoroutine(ApplyPointCloudFilters());
            }

            // Transform coordinates (ROS to Unity)
            TransformCoordinates();

            // Trigger event with processed data
            if (currentPointCount > 0)
            {
                Vector3[] positions = new Vector3[currentPointCount];
                Color32[] colors = new Color32[currentPointCount];
                
                for (int i = 0; i < currentPointCount; i++)
                {
                    positions[i] = pointPositions[i];
                    colors[i] = pointColors[i];
                }
                
                OnPointCloudProcessed?.Invoke(positions, colors);
                totalPointsReceived += currentPointCount;
            }

            isProcessing = false;
        }

        private IEnumerator ExtractPointCloudData(PointCloud2Msg message)
        {
            if (message.data == null || message.data.Length == 0)
            {
                Debug.LogWarning("[RealSenseD455Manager] Empty point cloud message");
                yield break;
            }

            int pointCount = (int)(message.width * message.height);
            currentPointCount = Mathf.Min(pointCount, maxPointCount);

            if (useJobSystem)
            {
                var job = new ExtractPointCloudJob
                {
                    data = new NativeArray<byte>(message.data, Allocator.TempJob),
                    pointStep = message.point_step,
                    positions = pointPositions,
                    colors = pointColors,
                    minDepth = minDepth,
                    maxDepth = maxDepth
                };

                var handle = job.Schedule(currentPointCount, batchSize);
                yield return new WaitUntil(() => handle.IsCompleted);
                handle.Complete();
                
                job.data.Dispose();
            }
            else
            {
                // Fallback to single-threaded processing
                ExtractPointCloudSingleThreaded(message);
                yield return null;
            }
        }

        private void ExtractPointCloudSingleThreaded(PointCloud2Msg message)
        {
            // Basic extraction without Job System
            int pointStep = (int)message.point_step;
            byte[] data = message.data;
            
            for (int i = 0; i < currentPointCount; i++)
            {
                int offset = i * pointStep;
                
                // Extract XYZ (assuming float32)
                float x = BitConverter.ToSingle(data, offset);
                float y = BitConverter.ToSingle(data, offset + 4);
                float z = BitConverter.ToSingle(data, offset + 8);
                
                // Filter by depth
                if (z < minDepth || z > maxDepth)
                {
                    pointPositions[i] = float3.zero;
                    continue;
                }
                
                pointPositions[i] = new float3(x, y, z);
                
                // Extract RGB if available
                if (pointStep >= 16)
                {
                    uint rgb = BitConverter.ToUInt32(data, offset + 12);
                    byte r = (byte)((rgb >> 16) & 0xFF);
                    byte g = (byte)((rgb >> 8) & 0xFF);
                    byte b = (byte)(rgb & 0xFF);
                    pointColors[i] = new Color32(r, g, b, 255);
                }
                else
                {
                    pointColors[i] = Color.white;
                }
            }
        }

        private IEnumerator ApplyPointCloudFilters()
        {
            // Voxel Grid Filter
            if (voxelSize > 0)
            {
                yield return StartCoroutine(ApplyVoxelGridFilter());
            }
            
            // Remove invalid points
            RemoveInvalidPoints();
        }

        private IEnumerator ApplyVoxelGridFilter()
        {
            // Simple voxel grid implementation
            Dictionary<int3, int> voxelMap = new Dictionary<int3, int>();
            
            for (int i = 0; i < currentPointCount; i++)
            {
                if (pointPositions[i].Equals(float3.zero)) continue;
                
                int3 voxelKey = new int3(
                    (int)(pointPositions[i].x / voxelSize),
                    (int)(pointPositions[i].y / voxelSize),
                    (int)(pointPositions[i].z / voxelSize)
                );
                
                if (!voxelMap.ContainsKey(voxelKey))
                {
                    voxelMap[voxelKey] = i;
                }
            }
            
            // Rebuild filtered arrays
            int newCount = 0;
            foreach (var kvp in voxelMap)
            {
                int sourceIndex = kvp.Value;
                pointPositions[newCount] = pointPositions[sourceIndex];
                pointColors[newCount] = pointColors[sourceIndex];
                newCount++;
            }
            
            currentPointCount = newCount;
            yield return null;
        }

        private void RemoveInvalidPoints()
        {
            int validCount = 0;
            for (int i = 0; i < currentPointCount; i++)
            {
                if (!pointPositions[i].Equals(float3.zero))
                {
                    if (i != validCount)
                    {
                        pointPositions[validCount] = pointPositions[i];
                        pointColors[validCount] = pointColors[i];
                    }
                    validCount++;
                }
            }
            currentPointCount = validCount;
        }

        private void TransformCoordinates()
        {
            // Transform from ROS to Unity coordinate system
            // ROS: X-forward, Y-left, Z-up
            // Unity: X-right, Y-up, Z-forward
            for (int i = 0; i < currentPointCount; i++)
            {
                float3 rosPoint = pointPositions[i];
                pointPositions[i] = new float3(-rosPoint.y, rosPoint.z, rosPoint.x);
            }
        }
        #endregion

        #region Image Processing
        private void HandleRGBImageMessage(ImageMsg message)
        {
            if (message.data == null || message.data.Length == 0)
                return;

            StartCoroutine(ProcessRGBImage(message));
        }

        private IEnumerator ProcessRGBImage(ImageMsg message)
        {
            // Update texture dimensions if needed
            if (rgbTexture.width != message.width || rgbTexture.height != message.height)
            {
                rgbTexture = new Texture2D((int)message.width, (int)message.height, TextureFormat.RGB24, false);
            }

            // Convert image data based on encoding
            if (message.encoding == "rgb8")
            {
                rgbTexture.LoadRawTextureData(message.data);
            }
            else if (message.encoding == "bgr8")
            {
                ConvertBGRToRGB(message.data, rgbTexture);
            }
            
            rgbTexture.Apply();
            
            OnRGBImageReceived?.Invoke(rgbTexture);
            totalRGBFrames++;
            
            yield return null;
        }

        private void HandleDepthImageMessage(ImageMsg message)
        {
            if (message.data == null || message.data.Length == 0)
                return;

            StartCoroutine(ProcessDepthImage(message));
        }

        private IEnumerator ProcessDepthImage(ImageMsg message)
        {
            // Update texture dimensions if needed
            if (depthTexture.width != message.width || depthTexture.height != message.height)
            {
                depthTexture = new Texture2D((int)message.width, (int)message.height, TextureFormat.R16, false);
            }

            // Process depth data (assuming 16-bit depth)
            if (message.encoding == "16UC1" || message.encoding == "mono16")
            {
                depthTexture.LoadRawTextureData(message.data);
                depthTexture.Apply();
                
                // Colorize depth for visualization
                ColorizeDepth(depthTexture, depthColorized);
            }
            
            OnDepthImageReceived?.Invoke(depthTexture);
            totalDepthFrames++;
            
            yield return null;
        }

        private void ConvertBGRToRGB(byte[] bgrData, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            
            for (int i = 0; i < pixels.Length; i++)
            {
                int idx = i * 3;
                pixels[i] = new Color32(
                    bgrData[idx + 2], // R
                    bgrData[idx + 1], // G
                    bgrData[idx],     // B
                    255
                );
            }
            
            texture.SetPixels32(pixels);
        }

        private void ColorizeDepth(Texture2D depth, RenderTexture colorized)
        {
            // Simple depth colorization shader would go here
            // For now, just copy the depth texture
            Graphics.Blit(depth, colorized);
        }
        #endregion

        #region Statistics
        private IEnumerator UpdateStatistics()
        {
            while (true)
            {
                yield return new WaitForSeconds(1.0f);
                
                // Calculate data rate
                dataRate = totalPointsReceived / Time.time;
                
                // Log statistics
                if (Time.frameCount % 300 == 0) // Every 10 seconds at 30 FPS
                {
                    Debug.Log($"[RealSenseD455] Points: {totalPointsReceived}, RGB: {totalRGBFrames}, Depth: {totalDepthFrames}, Rate: {dataRate:F1} pts/s");
                }
            }
        }
        #endregion

        #region Public API
        public int GetCurrentPointCount() => currentPointCount;
        public int GetTotalPointsReceived() => totalPointsReceived;
        public int GetTotalRGBFrames() => totalRGBFrames;
        public int GetTotalDepthFrames() => totalDepthFrames;
        public float GetDataRate() => dataRate;
        
        public Texture2D GetRGBTexture() => rgbTexture;
        public Texture2D GetDepthTexture() => depthTexture;
        public RenderTexture GetColorizedDepth() => depthColorized;
        
        public void SetDepthRange(float min, float max)
        {
            minDepth = Mathf.Max(0.1f, min);
            maxDepth = Mathf.Min(20f, max);
        }
        
        public void SetVoxelSize(float size)
        {
            voxelSize = Mathf.Max(0.001f, size);
        }
        
        public void SetFilteringEnabled(bool enabled)
        {
            enableFiltering = enabled;
        }
        #endregion

        #region Structs
        public struct CameraInfo
        {
            public float fx, fy, ppx, ppy;
            public int width, height;
            public float depthScale;
        }
        #endregion

        #region Jobs
        [BurstCompile]
        private struct ExtractPointCloudJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> data;
            [ReadOnly] public uint pointStep;
            [ReadOnly] public float minDepth;
            [ReadOnly] public float maxDepth;
            
            [NativeDisableParallelForRestriction]
            public NativeArray<float3> positions;
            [NativeDisableParallelForRestriction]
            public NativeArray<Color32> colors;
            
            public void Execute(int index)
            {
                int offset = index * (int)pointStep;
                
                // Extract XYZ
                float x = ReadFloat(offset);
                float y = ReadFloat(offset + 4);
                float z = ReadFloat(offset + 8);
                
                // Filter by depth
                if (z < minDepth || z > maxDepth)
                {
                    positions[index] = float3.zero;
                    colors[index] = new Color32(0, 0, 0, 0);
                    return;
                }
                
                positions[index] = new float3(x, y, z);
                
                // Extract RGB if available
                if (pointStep >= 16)
                {
                    uint rgb = ReadUInt32(offset + 12);
                    byte r = (byte)((rgb >> 16) & 0xFF);
                    byte g = (byte)((rgb >> 8) & 0xFF);
                    byte b = (byte)(rgb & 0xFF);
                    colors[index] = new Color32(r, g, b, 255);
                }
                else
                {
                    colors[index] = new Color32(255, 255, 255, 255);
                }
            }
            
            private float ReadFloat(int offset)
            {
                uint value = (uint)(data[offset] | (data[offset + 1] << 8) | 
                                   (data[offset + 2] << 16) | (data[offset + 3] << 24));
                return math.asfloat(value);
            }
            
            private uint ReadUInt32(int offset)
            {
                return (uint)(data[offset] | (data[offset + 1] << 8) | 
                             (data[offset + 2] << 16) | (data[offset + 3] << 24));
            }
        }
        #endregion
    }
}