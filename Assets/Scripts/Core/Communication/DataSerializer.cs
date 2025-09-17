using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Burst;
using Unity.Mathematics;
using UnityEngine;
using RosMessageTypes.Sensor;
using Unity.Robotics.ROSTCPConnector.MessageGeneration;
using PointFieldMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.PointFieldMsg;
using ImageMsg = Unity.Robotics.ROSTCPConnector.MessageGeneration.ImageMsg;

namespace SmartTeaching.Communication
{
    /// <summary>
    /// PointCloud2 및 기타 ROS 메시지의 바이너리 데이터를 디코딩하는 직렬화 클래스
    /// </summary>
    public static class DataSerializer
    {
        #region PointCloud2 Deserialization
        
        /// <summary>
        /// PointCloud2 메시지를 Unity에서 사용할 수 있는 포인트 배열로 변환
        /// </summary>
        public static bool DeserializePointCloud2(
            byte[] data, 
            uint width, 
            uint height, 
            uint point_step,
            PointFieldMsg[] fields,
            bool is_bigendian,
            out Vector3[] positions, 
            out Color32[] colors)
        {
            positions = null;
            colors = null;
            
            if (data == null || data.Length == 0)
            {
                Debug.LogError("[DataSerializer] PointCloud2 data is null or empty");
                return false;
            }
            
            int pointCount = (int)(width * height);
            if (pointCount == 0)
            {
                Debug.LogError("[DataSerializer] Invalid point cloud dimensions");
                return false;
            }
            
            // 필드 오프셋 찾기
            int xOffset = -1, yOffset = -1, zOffset = -1;
            int rgbOffset = -1;
            int rOffset = -1, gOffset = -1, bOffset = -1;
            
            foreach (var field in fields)
            {
                switch (field.name)
                {
                    case "x": xOffset = (int)field.offset; break;
                    case "y": yOffset = (int)field.offset; break;
                    case "z": zOffset = (int)field.offset; break;
                    case "rgb": rgbOffset = (int)field.offset; break;
                    case "r": rOffset = (int)field.offset; break;
                    case "g": gOffset = (int)field.offset; break;
                    case "b": bOffset = (int)field.offset; break;
                }
            }
            
            if (xOffset == -1 || yOffset == -1 || zOffset == -1)
            {
                Debug.LogError("[DataSerializer] XYZ fields not found in PointCloud2");
                return false;
            }
            
            // Job System을 사용한 병렬 처리
            var job = new DeserializePointCloudJob
            {
                data = new NativeArray<byte>(data, Allocator.TempJob),
                pointStep = point_step,
                xOffset = xOffset,
                yOffset = yOffset,
                zOffset = zOffset,
                rgbOffset = rgbOffset,
                rOffset = rOffset,
                gOffset = gOffset,
                bOffset = bOffset,
                isBigEndian = is_bigendian,
                positions = new NativeArray<float3>(pointCount, Allocator.TempJob),
                colors = new NativeArray<Color32>(pointCount, Allocator.TempJob)
            };
            
            var handle = job.Schedule(pointCount, 64);
            handle.Complete();
            
            // NativeArray를 관리형 배열로 복사
            positions = new Vector3[pointCount];
            colors = new Color32[pointCount];
            
            for (int i = 0; i < pointCount; i++)
            {
                positions[i] = job.positions[i];
                colors[i] = job.colors[i];
            }
            
            // 메모리 정리
            job.data.Dispose();
            job.positions.Dispose();
            job.colors.Dispose();
            
            return true;
        }
        
        /// <summary>
        /// Burst 컴파일된 포인트 클라우드 디코딩 작업
        /// </summary>
        [BurstCompile]
        private struct DeserializePointCloudJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> data;
            [ReadOnly] public uint pointStep;
            [ReadOnly] public int xOffset, yOffset, zOffset;
            [ReadOnly] public int rgbOffset, rOffset, gOffset, bOffset;
            [ReadOnly] public bool isBigEndian;
            
            [WriteOnly] public NativeArray<float3> positions;
            [WriteOnly] public NativeArray<Color32> colors;
            
            public void Execute(int index)
            {
                int baseOffset = (int)(index * pointStep);
                
                // Position 추출
                float x = ReadFloat(data, baseOffset + xOffset, isBigEndian);
                float y = ReadFloat(data, baseOffset + yOffset, isBigEndian);
                float z = ReadFloat(data, baseOffset + zOffset, isBigEndian);
                
                // NaN 체크
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z))
                {
                    positions[index] = float3.zero;
                }
                else
                {
                    // ROS to Unity 좌표 변환
                    positions[index] = new float3(-y, z, x);
                }
                
                // Color 추출
                Color32 color = new Color32(255, 255, 255, 255);
                
                if (rgbOffset >= 0)
                {
                    // Packed RGB
                    uint rgb = ReadUInt32(data, baseOffset + rgbOffset, isBigEndian);
                    color.r = (byte)((rgb >> 16) & 0xFF);
                    color.g = (byte)((rgb >> 8) & 0xFF);
                    color.b = (byte)(rgb & 0xFF);
                }
                else if (rOffset >= 0 && gOffset >= 0 && bOffset >= 0)
                {
                    // Separate RGB channels
                    color.r = data[baseOffset + rOffset];
                    color.g = data[baseOffset + gOffset];
                    color.b = data[baseOffset + bOffset];
                }
                
                colors[index] = color;
            }
            
            private float ReadFloat(NativeArray<byte> buffer, int offset, bool bigEndian)
            {
                if (offset + 4 > buffer.Length) return 0f;
                
                uint value = ReadUInt32(buffer, offset, bigEndian);
                return UnsafeUtility.As<uint, float>(ref value);
            }
            
            private uint ReadUInt32(NativeArray<byte> buffer, int offset, bool bigEndian)
            {
                if (offset + 4 > buffer.Length) return 0;
                
                uint value = (uint)(buffer[offset] | 
                                   (buffer[offset + 1] << 8) | 
                                   (buffer[offset + 2] << 16) | 
                                   (buffer[offset + 3] << 24));
                
                if (bigEndian != BitConverter.IsLittleEndian)
                {
                    value = SwapEndianness(value);
                }
                
                return value;
            }
            
            private uint SwapEndianness(uint value)
            {
                return ((value & 0x000000FF) << 24) |
                       ((value & 0x0000FF00) << 8) |
                       ((value & 0x00FF0000) >> 8) |
                       ((value & 0xFF000000) >> 24);
            }
        }
        #endregion
        
        #region Image Deserialization
        
        /// <summary>
        /// ROS Image 메시지를 Unity Texture2D로 변환
        /// </summary>
        public static Texture2D DeserializeImage(ImageMsg imageMsg)
        {
            if (imageMsg.data == null || imageMsg.data.Length == 0)
            {
                Debug.LogError("[DataSerializer] Image data is null or empty");
                return null;
            }
            
            Texture2D texture = new Texture2D((int)imageMsg.width, (int)imageMsg.height);
            
            switch (imageMsg.encoding)
            {
                case "rgb8":
                    ConvertRGB8ToTexture(imageMsg.data, texture);
                    break;
                case "bgr8":
                    ConvertBGR8ToTexture(imageMsg.data, texture);
                    break;
                case "rgba8":
                    ConvertRGBA8ToTexture(imageMsg.data, texture);
                    break;
                case "bgra8":
                    ConvertBGRA8ToTexture(imageMsg.data, texture);
                    break;
                case "mono8":
                    ConvertMono8ToTexture(imageMsg.data, texture);
                    break;
                case "16UC1":
                case "mono16":
                    ConvertMono16ToTexture(imageMsg.data, texture, imageMsg.is_bigendian != 0);
                    break;
                default:
                    Debug.LogWarning($"[DataSerializer] Unsupported image encoding: {imageMsg.encoding}");
                    return null;
            }
            
            texture.Apply();
            return texture;
        }
        
        private static void ConvertRGB8ToTexture(byte[] data, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            int pixelIndex = 0;
            
            for (int i = 0; i < data.Length; i += 3)
            {
                if (pixelIndex < pixels.Length)
                {
                    pixels[pixelIndex] = new Color32(data[i], data[i + 1], data[i + 2], 255);
                    pixelIndex++;
                }
            }
            
            texture.SetPixels32(pixels);
        }
        
        private static void ConvertBGR8ToTexture(byte[] data, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            int pixelIndex = 0;
            
            for (int i = 0; i < data.Length; i += 3)
            {
                if (pixelIndex < pixels.Length)
                {
                    pixels[pixelIndex] = new Color32(data[i + 2], data[i + 1], data[i], 255);
                    pixelIndex++;
                }
            }
            
            texture.SetPixels32(pixels);
        }
        
        private static void ConvertRGBA8ToTexture(byte[] data, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            int pixelIndex = 0;
            
            for (int i = 0; i < data.Length; i += 4)
            {
                if (pixelIndex < pixels.Length)
                {
                    pixels[pixelIndex] = new Color32(data[i], data[i + 1], data[i + 2], data[i + 3]);
                    pixelIndex++;
                }
            }
            
            texture.SetPixels32(pixels);
        }
        
        private static void ConvertBGRA8ToTexture(byte[] data, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            int pixelIndex = 0;
            
            for (int i = 0; i < data.Length; i += 4)
            {
                if (pixelIndex < pixels.Length)
                {
                    pixels[pixelIndex] = new Color32(data[i + 2], data[i + 1], data[i], data[i + 3]);
                    pixelIndex++;
                }
            }
            
            texture.SetPixels32(pixels);
        }
        
        private static void ConvertMono8ToTexture(byte[] data, Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            
            for (int i = 0; i < data.Length && i < pixels.Length; i++)
            {
                byte gray = data[i];
                pixels[i] = new Color32(gray, gray, gray, 255);
            }
            
            texture.SetPixels32(pixels);
        }
        
        private static void ConvertMono16ToTexture(byte[] data, Texture2D texture, bool isBigEndian)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            int pixelIndex = 0;
            
            for (int i = 0; i < data.Length - 1; i += 2)
            {
                if (pixelIndex < pixels.Length)
                {
                    ushort depth16;
                    if (isBigEndian)
                    {
                        depth16 = (ushort)((data[i] << 8) | data[i + 1]);
                    }
                    else
                    {
                        depth16 = (ushort)(data[i] | (data[i + 1] << 8));
                    }
                    
                    // 16-bit depth를 8-bit grayscale로 변환 (0-5000mm 범위 가정)
                    byte gray = (byte)(depth16 * 255 / 5000);
                    pixels[pixelIndex] = new Color32(gray, gray, gray, 255);
                    pixelIndex++;
                }
            }
            
            texture.SetPixels32(pixels);
        }
        #endregion
        
        #region Compression
        
        /// <summary>
        /// 데이터 압축 (선택적)
        /// </summary>
        public static byte[] CompressData(byte[] data)
        {
            // 간단한 RLE 압축 구현 (필요시 더 복잡한 압축 알고리즘 사용 가능)
            List<byte> compressed = new List<byte>();
            
            if (data.Length == 0) return data;
            
            byte currentByte = data[0];
            int count = 1;
            
            for (int i = 1; i < data.Length; i++)
            {
                if (data[i] == currentByte && count < 255)
                {
                    count++;
                }
                else
                {
                    compressed.Add((byte)count);
                    compressed.Add(currentByte);
                    currentByte = data[i];
                    count = 1;
                }
            }
            
            compressed.Add((byte)count);
            compressed.Add(currentByte);
            
            return compressed.ToArray();
        }
        
        /// <summary>
        /// 데이터 압축 해제
        /// </summary>
        public static byte[] DecompressData(byte[] compressedData)
        {
            List<byte> decompressed = new List<byte>();
            
            for (int i = 0; i < compressedData.Length - 1; i += 2)
            {
                byte count = compressedData[i];
                byte value = compressedData[i + 1];
                
                for (int j = 0; j < count; j++)
                {
                    decompressed.Add(value);
                }
            }
            
            return decompressed.ToArray();
        }
        #endregion
    }
}