using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.MotionSystem.IK;
using SmartTeaching.MotionSystem.Serialization;
using Newtonsoft.Json;

namespace SmartTeaching.MotionSystem.Export
{
    /// <summary>
    /// 모션 데이터를 FK 전용 JSON 파일로 내보내는 관리자
    /// IK 데이터를 FK로 변환하여 외부 시스템과의 호환성 확보
    /// </summary>
    public class MotionExportManager : MonoBehaviour
    {
        [Header("Export Settings")]
        public ExportFormat format = ExportFormat.Standard;
        public CompressionLevel compression = CompressionLevel.Medium;
        public bool includeVelocity = true;
        public bool includeAcceleration = false;
        public bool optimizeKeyframes = true;
        
        [Header("Optimization Settings")]
        public float angleTolerance = 0.1f;      // 각도 변화 임계값 (도)
        public float velocityTolerance = 0.5f;   // 속도 변화 임계값
        public int maxKeyframes = 100;           // 최대 키프레임 수
        public bool removeRedundant = true;      // 중복 프레임 제거
        
        [Header("Export Directory")]
        public string exportDirectory = "Assets/MotionData/Exports";
        
        public enum ExportFormat
        {
            Standard,      // 전체 정보 포함
            Compact,       // 최소 정보
            Extended,      // 추가 메타데이터
            ROS2,          // ROS2 호환 형식
            Custom         // 사용자 정의
        }
        
        public enum CompressionLevel
        {
            None,          // 압축 없음
            Low,           // 키프레임만 유지
            Medium,        // 중복 제거 + 키프레임
            High,          // 최대 압축
            Adaptive       // 자동 조절
        }
        
        private IKFKConverter ikfkConverter;
        private JsonMotionSerializer jsonSerializer;
        
        // 이벤트
        public event Action<ExportProgress> OnExportProgress;
        public event Action<ExportResult> OnExportComplete;
        public event Action<string> OnExportError;
        
        private static MotionExportManager _instance;
        public static MotionExportManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<MotionExportManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("MotionExportManager");
                        _instance = go.AddComponent<MotionExportManager>();
                    }
                }
                return _instance;
            }
        }
        
        void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            // 컴포넌트 초기화
            ikfkConverter = IKFKConverter.Instance;
            jsonSerializer = JsonMotionSerializer.Instance;
        }
        
        /// <summary>
        /// 메인 내보내기 메서드
        /// </summary>
        public async Task<ExportResult> ExportMotion(
            MotionDataJson sourceData, 
            string exportPath,
            ExportOptions options = null)
        {
            if (options == null)
            {
                options = GetDefaultOptions();
            }
            
            ExportResult result = new ExportResult
            {
                startTime = DateTime.Now
            };
            
            try
            {
                // 진행률 보고
                ReportProgress(new ExportProgress
                {
                    phase = "Starting",
                    progress = 0,
                    message = "Initializing export process"
                });
                
                // 1단계: IK → FK 변환
                Debug.Log("[Export] Converting IK to FK...");
                ReportProgress(new ExportProgress
                {
                    phase = "Conversion",
                    progress = 0.2f,
                    message = "Converting IK to FK"
                });
                
                FKMotionData fkData = await ConvertToFK(sourceData);
                result.conversionTime = (float)(DateTime.Now - result.startTime).TotalSeconds;
                
                // 2단계: 데이터 최적화
                Debug.Log("[Export] Optimizing data...");
                ReportProgress(new ExportProgress
                {
                    phase = "Optimization",
                    progress = 0.4f,
                    message = "Optimizing motion data"
                });
                
                fkData = OptimizeData(fkData, options);
                result.optimizationTime = (float)(DateTime.Now - result.startTime).TotalSeconds - result.conversionTime;
                
                // 3단계: 포맷 변환
                Debug.Log("[Export] Formatting for export...");
                ReportProgress(new ExportProgress
                {
                    phase = "Formatting",
                    progress = 0.6f,
                    message = "Formatting export data"
                });
                
                string jsonContent = FormatForExport(fkData, format);
                
                // 4단계: 압축 (선택적)
                if (compression != CompressionLevel.None)
                {
                    Debug.Log("[Export] Compressing data...");
                    ReportProgress(new ExportProgress
                    {
                        phase = "Compression",
                        progress = 0.8f,
                        message = "Compressing data"
                    });
                    
                    jsonContent = CompressData(jsonContent, compression);
                }
                
                // 5단계: 파일 저장
                Debug.Log($"[Export] Saving to {exportPath}...");
                ReportProgress(new ExportProgress
                {
                    phase = "Saving",
                    progress = 0.9f,
                    message = "Saving file"
                });
                
                await SaveExportFile(jsonContent, exportPath);
                
                // 결과 정보 설정
                result.success = true;
                result.filePath = exportPath;
                result.fileSize = new FileInfo(exportPath).Length;
                result.frameCount = fkData.frames.Count;
                result.compressionRatio = CalculateCompressionRatio(sourceData, fkData);
                result.exportTime = (float)(DateTime.Now - result.startTime).TotalSeconds;
                
                ReportProgress(new ExportProgress
                {
                    phase = "Complete",
                    progress = 1.0f,
                    message = $"Export complete: {result.frameCount} frames ({result.fileSize / 1024f:F2} KB)"
                });
                
                Debug.Log($"[Export] Success! Exported {result.frameCount} frames ({result.fileSize / 1024f:F2} KB)");
                
                OnExportComplete?.Invoke(result);
            }
            catch (Exception e)
            {
                result.success = false;
                result.errorMessage = e.Message;
                Debug.LogError($"[Export] Failed: {e.Message}\n{e.StackTrace}");
                OnExportError?.Invoke(e.Message);
            }
            
            return result;
        }
        
        /// <summary>
        /// IK → FK 변환
        /// </summary>
        private async Task<FKMotionData> ConvertToFK(MotionDataJson ikData)
        {
            FKMotionData fkData = new FKMotionData
            {
                name = ikData.metadata.description ?? "Exported Motion",
                robotModel = ikData.metadata.robotModel,
                duration = ikData.motion.duration,
                frameRate = ikData.metadata.fps,
                frames = new List<FKFrame>()
            };
            
            // 병렬 처리로 성능 향상
            var tasks = new List<Task<FKFrame>>();
            
            foreach (var ikFrame in ikData.motion.keyframes)
            {
                tasks.Add(Task.Run(() => ConvertFrameToFK(ikFrame)));
            }
            
            var fkFrames = await Task.WhenAll(tasks);
            fkData.frames.AddRange(fkFrames);
            
            // 시간순 정렬
            fkData.frames = fkData.frames.OrderBy(f => f.time).ToList();
            
            return fkData;
        }
        
        /// <summary>
        /// 개별 프레임 변환
        /// </summary>
        private FKFrame ConvertFrameToFK(MotionKeyframe ikFrame)
        {
            FKFrame fkFrame = new FKFrame
            {
                time = ikFrame.time,
                interpolation = ikFrame.type
            };
            
            if (ikFrame.fkData != null)
            {
                // FK 데이터가 이미 있는 경우
                fkFrame.jointAngles = ikFrame.fkData.jointAngles;
                fkFrame.jointVelocities = ikFrame.fkData.jointVelocities;
                fkFrame.jointAccelerations = ikFrame.fkData.jointAccelerations;
            }
            else if (ikFrame.ikData != null)
            {
                // IK에서 FK 계산
                FKData calculated = ikfkConverter.ConvertIKToFK(ikFrame.ikData);
                
                if (calculated != null)
                {
                    fkFrame.jointAngles = calculated.jointAngles;
                    fkFrame.jointVelocities = calculated.jointVelocities;
                    fkFrame.jointAccelerations = calculated.jointAccelerations;
                }
                else
                {
                    // 변환 실패시 기본값
                    fkFrame.jointAngles = new float[] { 0, -90, 90, 0, 90, 0 };
                    fkFrame.jointVelocities = new float[6];
                    fkFrame.jointAccelerations = new float[6];
                }
            }
            
            return fkFrame;
        }
        
        /// <summary>
        /// 데이터 최적화
        /// </summary>
        private FKMotionData OptimizeData(FKMotionData data, ExportOptions options)
        {
            if (!optimizeKeyframes)
                return data;
            
            FKMotionData optimized = data.Clone();
            
            // 1. 중복 프레임 제거
            if (removeRedundant)
            {
                optimized = RemoveRedundantFrames(optimized);
            }
            
            // 2. 키프레임 추출
            if (options.keyframeOnly)
            {
                optimized = ExtractKeyframes(optimized);
            }
            
            // 3. 다운샘플링
            if (options.targetFrameRate > 0 && options.targetFrameRate < data.frameRate)
            {
                optimized = Downsample(optimized, options.targetFrameRate);
            }
            
            // 4. 곡선 간소화
            if (options.simplifyTrajectory)
            {
                optimized = SimplifyTrajectory(optimized);
            }
            
            // 5. 데이터 정밀도 조정
            if (options.reducePrecision)
            {
                optimized = ReducePrecision(optimized, options.precisionDigits);
            }
            
            Debug.Log($"[Export] Optimization: {data.frames.Count} → {optimized.frames.Count} frames");
            
            return optimized;
        }
        
        /// <summary>
        /// 중복 프레임 제거
        /// </summary>
        private FKMotionData RemoveRedundantFrames(FKMotionData data)
        {
            List<FKFrame> filtered = new List<FKFrame>();
            FKFrame lastFrame = null;
            
            foreach (var frame in data.frames)
            {
                if (lastFrame == null || !IsRedundant(frame, lastFrame))
                {
                    filtered.Add(frame);
                    lastFrame = frame;
                }
            }
            
            data.frames = filtered;
            Debug.Log($"[Export] Removed {data.frames.Count - filtered.Count} redundant frames");
            
            return data;
        }
        
        /// <summary>
        /// 프레임 중복 여부 확인
        /// </summary>
        private bool IsRedundant(FKFrame frame1, FKFrame frame2)
        {
            if (frame1.jointAngles == null || frame2.jointAngles == null)
                return false;
            
            for (int i = 0; i < frame1.jointAngles.Length; i++)
            {
                if (Mathf.Abs(frame1.jointAngles[i] - frame2.jointAngles[i]) > angleTolerance)
                {
                    return false;
                }
            }
            
            return true;
        }
        
        /// <summary>
        /// 키프레임 추출 (Douglas-Peucker 알고리즘)
        /// </summary>
        private FKMotionData ExtractKeyframes(FKMotionData data)
        {
            List<FKFrame> keyframes = new List<FKFrame>();
            
            if (data.frames.Count <= 2)
            {
                return data;
            }
            
            // 시작과 끝 프레임은 항상 포함
            keyframes.Add(data.frames[0]);
            
            // 각 조인트별로 키프레임 추출
            for (int joint = 0; joint < 6; joint++)
            {
                var jointKeyframes = ExtractJointKeyframes(data.frames, joint);
                MergeKeyframes(keyframes, jointKeyframes);
            }
            
            keyframes.Add(data.frames[data.frames.Count - 1]);
            
            // 시간순 정렬
            keyframes = keyframes.OrderBy(f => f.time).Distinct().ToList();
            
            // 최대 키프레임 수 제한
            if (keyframes.Count > maxKeyframes)
            {
                keyframes = ResampleKeyframes(keyframes, maxKeyframes);
            }
            
            data.frames = keyframes;
            Debug.Log($"[Export] Extracted {keyframes.Count} keyframes");
            
            return data;
        }
        
        /// <summary>
        /// 조인트별 키프레임 추출
        /// </summary>
        private List<FKFrame> ExtractJointKeyframes(List<FKFrame> frames, int jointIndex)
        {
            if (frames.Count < 3)
                return frames;
            
            List<FKFrame> keyframes = new List<FKFrame>();
            keyframes.Add(frames[0]);
            
            // Ramer-Douglas-Peucker 알고리즘 적용
            RDPSimplify(frames, 0, frames.Count - 1, jointIndex, angleTolerance, keyframes);
            
            keyframes.Add(frames[frames.Count - 1]);
            
            return keyframes;
        }
        
        /// <summary>
        /// Ramer-Douglas-Peucker 재귀 간소화
        /// </summary>
        private void RDPSimplify(List<FKFrame> frames, int start, int end, int jointIndex, 
                                 float epsilon, List<FKFrame> result)
        {
            if (end <= start + 1)
                return;
            
            float maxDistance = 0;
            int maxIndex = 0;
            
            for (int i = start + 1; i < end; i++)
            {
                float distance = PerpendicularDistance(
                    frames[i], frames[start], frames[end], jointIndex
                );
                
                if (distance > maxDistance)
                {
                    maxDistance = distance;
                    maxIndex = i;
                }
            }
            
            if (maxDistance > epsilon)
            {
                result.Add(frames[maxIndex]);
                RDPSimplify(frames, start, maxIndex, jointIndex, epsilon, result);
                RDPSimplify(frames, maxIndex, end, jointIndex, epsilon, result);
            }
        }
        
        /// <summary>
        /// 점과 선 사이의 수직 거리 계산
        /// </summary>
        private float PerpendicularDistance(FKFrame point, FKFrame lineStart, FKFrame lineEnd, int jointIndex)
        {
            float x0 = point.time;
            float y0 = point.jointAngles[jointIndex];
            
            float x1 = lineStart.time;
            float y1 = lineStart.jointAngles[jointIndex];
            
            float x2 = lineEnd.time;
            float y2 = lineEnd.jointAngles[jointIndex];
            
            float A = y2 - y1;
            float B = x1 - x2;
            float C = x2 * y1 - x1 * y2;
            
            float distance = Mathf.Abs(A * x0 + B * y0 + C) / Mathf.Sqrt(A * A + B * B);
            
            return distance;
        }
        
        /// <summary>
        /// 키프레임 병합
        /// </summary>
        private void MergeKeyframes(List<FKFrame> target, List<FKFrame> source)
        {
            foreach (var frame in source)
            {
                if (!target.Any(f => Mathf.Abs(f.time - frame.time) < 0.001f))
                {
                    target.Add(frame);
                }
            }
        }
        
        /// <summary>
        /// 키프레임 리샘플링
        /// </summary>
        private List<FKFrame> ResampleKeyframes(List<FKFrame> keyframes, int targetCount)
        {
            if (keyframes.Count <= targetCount)
                return keyframes;
            
            List<FKFrame> resampled = new List<FKFrame>();
            float step = (keyframes.Count - 1) / (float)(targetCount - 1);
            
            for (int i = 0; i < targetCount; i++)
            {
                int index = Mathf.RoundToInt(i * step);
                index = Mathf.Clamp(index, 0, keyframes.Count - 1);
                resampled.Add(keyframes[index]);
            }
            
            return resampled;
        }
        
        /// <summary>
        /// 다운샘플링
        /// </summary>
        private FKMotionData Downsample(FKMotionData data, int targetFrameRate)
        {
            float ratio = targetFrameRate / (float)data.frameRate;
            int step = Mathf.Max(1, Mathf.RoundToInt(1 / ratio));
            
            List<FKFrame> downsampled = new List<FKFrame>();
            
            for (int i = 0; i < data.frames.Count; i += step)
            {
                downsampled.Add(data.frames[i]);
            }
            
            data.frames = downsampled;
            data.frameRate = targetFrameRate;
            
            return data;
        }
        
        /// <summary>
        /// 궤적 간소화
        /// </summary>
        private FKMotionData SimplifyTrajectory(FKMotionData data)
        {
            // 베지어 곡선 또는 스플라인을 사용한 간소화
            // 여기서는 기본적인 스무딩 적용
            
            if (data.frames.Count < 3)
                return data;
            
            for (int i = 1; i < data.frames.Count - 1; i++)
            {
                var prev = data.frames[i - 1];
                var curr = data.frames[i];
                var next = data.frames[i + 1];
                
                // 각 조인트에 대해 스무딩
                for (int j = 0; j < curr.jointAngles.Length; j++)
                {
                    curr.jointAngles[j] = (prev.jointAngles[j] + curr.jointAngles[j] * 2 + next.jointAngles[j]) / 4;
                }
            }
            
            return data;
        }
        
        /// <summary>
        /// 정밀도 감소
        /// </summary>
        private FKMotionData ReducePrecision(FKMotionData data, int digits)
        {
            float multiplier = Mathf.Pow(10, digits);
            
            foreach (var frame in data.frames)
            {
                for (int i = 0; i < frame.jointAngles.Length; i++)
                {
                    frame.jointAngles[i] = Mathf.Round(frame.jointAngles[i] * multiplier) / multiplier;
                }
                
                if (frame.jointVelocities != null)
                {
                    for (int i = 0; i < frame.jointVelocities.Length; i++)
                    {
                        frame.jointVelocities[i] = Mathf.Round(frame.jointVelocities[i] * multiplier) / multiplier;
                    }
                }
            }
            
            return data;
        }
        
        /// <summary>
        /// 내보내기 포맷 지정
        /// </summary>
        private string FormatForExport(FKMotionData data, ExportFormat format)
        {
            switch (format)
            {
                case ExportFormat.Standard:
                    return FormatStandard(data);
                
                case ExportFormat.Compact:
                    return FormatCompact(data);
                
                case ExportFormat.ROS2:
                    return FormatROS2(data);
                
                case ExportFormat.Extended:
                    return FormatExtended(data);
                
                default:
                    return FormatStandard(data);
            }
        }
        
        /// <summary>
        /// 표준 포맷
        /// </summary>
        private string FormatStandard(FKMotionData data)
        {
            var exportData = new
            {
                header = new
                {
                    version = "1.0",
                    format = "FK_ONLY",
                    exportDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    exportTool = "Unity Motion Exporter v2.0"
                },
                robot = new
                {
                    model = data.robotModel,
                    dof = 6,
                    jointNames = new[] { "joint1", "joint2", "joint3", "joint4", "joint5", "joint6" }
                },
                motion = new
                {
                    name = data.name,
                    duration = data.duration,
                    frameRate = data.frameRate,
                    frames = data.frames.Select(f => new
                    {
                        time = f.time,
                        joints = f.jointAngles,
                        velocity = includeVelocity ? f.jointVelocities : null,
                        acceleration = includeAcceleration ? f.jointAccelerations : null
                    })
                },
                statistics = CalculateStatistics(data)
            };
            
            return JsonConvert.SerializeObject(exportData, Formatting.Indented);
        }
        
        /// <summary>
        /// 컴팩트 포맷
        /// </summary>
        private string FormatCompact(FKMotionData data)
        {
            var exportData = new
            {
                h = new { v = "1.0", f = "FK_COMPACT" },
                r = new { m = data.robotModel, j = 6 },
                m = new
                {
                    d = data.duration,
                    fps = data.frameRate,
                    f = data.frames.Select(f => new
                    {
                        t = f.time,
                        j = f.jointAngles
                    })
                }
            };
            
            return JsonConvert.SerializeObject(exportData, Formatting.None);
        }
        
        /// <summary>
        /// ROS2 호환 포맷
        /// </summary>
        private string FormatROS2(FKMotionData data)
        {
            var ros2Data = new
            {
                header = new
                {
                    frame_id = "base_link",
                    stamp = GetROSTimestamp()
                },
                joint_names = new[] { "joint_1", "joint_2", "joint_3", "joint_4", "joint_5", "joint_6" },
                points = data.frames.Select(f => new
                {
                    positions = f.jointAngles.Select(a => a * Mathf.Deg2Rad).ToArray(),
                    velocities = f.jointVelocities?.Select(v => v * Mathf.Deg2Rad).ToArray(),
                    accelerations = f.jointAccelerations?.Select(a => a * Mathf.Deg2Rad).ToArray(),
                    time_from_start = new
                    {
                        secs = (int)f.time,
                        nsecs = (int)((f.time - (int)f.time) * 1000000000)
                    }
                }).ToArray()
            };
            
            return JsonConvert.SerializeObject(ros2Data, Formatting.Indented);
        }
        
        /// <summary>
        /// 확장 포맷
        /// </summary>
        private string FormatExtended(FKMotionData data)
        {
            var exportData = new
            {
                header = new
                {
                    version = "2.0",
                    format = "FK_EXTENDED",
                    exportDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    exportTool = "Unity Motion Exporter v2.0",
                    metadata = new
                    {
                        compression = compression.ToString(),
                        optimization = optimizeKeyframes,
                        originalFrameCount = data.originalFrameCount,
                        exportSettings = new
                        {
                            angleTolerance,
                            velocityTolerance,
                            maxKeyframes,
                            removeRedundant
                        }
                    }
                },
                robot = new
                {
                    model = data.robotModel,
                    dof = 6,
                    jointNames = new[] { "joint1", "joint2", "joint3", "joint4", "joint5", "joint6" },
                    jointLimits = new[]
                    {
                        new { min = -180, max = 180 },
                        new { min = -130, max = 130 },
                        new { min = -162, max = 162 },
                        new { min = -180, max = 180 },
                        new { min = -180, max = 180 },
                        new { min = -180, max = 180 }
                    }
                },
                motion = new
                {
                    name = data.name,
                    duration = data.duration,
                    frameRate = data.frameRate,
                    interpolation = data.interpolationType,
                    frames = data.frames.Select(f => new
                    {
                        time = f.time,
                        joints = f.jointAngles,
                        velocity = f.jointVelocities,
                        acceleration = f.jointAccelerations,
                        interpolation = f.interpolation
                    })
                },
                statistics = CalculateDetailedStatistics(data)
            };
            
            return JsonConvert.SerializeObject(exportData, Formatting.Indented);
        }
        
        /// <summary>
        /// 통계 계산
        /// </summary>
        private object CalculateStatistics(FKMotionData data)
        {
            return new
            {
                totalFrames = data.frames.Count,
                keyframes = data.frames.Count(f => f.interpolation == "sharp"),
                compressionRatio = data.originalFrameCount > 0 ? 
                    (float)data.frames.Count / data.originalFrameCount : 1,
                maxVelocity = CalculateMaxVelocity(data),
                maxAcceleration = CalculateMaxAcceleration(data),
                averageVelocity = CalculateAverageVelocity(data)
            };
        }
        
        /// <summary>
        /// 상세 통계 계산
        /// </summary>
        private object CalculateDetailedStatistics(FKMotionData data)
        {
            var basic = CalculateStatistics(data);
            
            return new
            {
                basic,
                jointStatistics = CalculateJointStatistics(data),
                pathLength = CalculatePathLength(data),
                smoothness = CalculateSmoothness(data),
                complexity = CalculateComplexity(data)
            };
        }
        
        // 통계 계산 헬퍼 메서드들
        private float[] CalculateMaxVelocity(FKMotionData data)
        {
            float[] maxVel = new float[6];
            foreach (var frame in data.frames)
            {
                if (frame.jointVelocities != null)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        maxVel[i] = Mathf.Max(maxVel[i], Mathf.Abs(frame.jointVelocities[i]));
                    }
                }
            }
            return maxVel;
        }
        
        private float[] CalculateMaxAcceleration(FKMotionData data)
        {
            float[] maxAcc = new float[6];
            foreach (var frame in data.frames)
            {
                if (frame.jointAccelerations != null)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        maxAcc[i] = Mathf.Max(maxAcc[i], Mathf.Abs(frame.jointAccelerations[i]));
                    }
                }
            }
            return maxAcc;
        }
        
        private float[] CalculateAverageVelocity(FKMotionData data)
        {
            float[] avgVel = new float[6];
            int count = 0;
            
            foreach (var frame in data.frames)
            {
                if (frame.jointVelocities != null)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        avgVel[i] += Mathf.Abs(frame.jointVelocities[i]);
                    }
                    count++;
                }
            }
            
            if (count > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    avgVel[i] /= count;
                }
            }
            
            return avgVel;
        }
        
        private object CalculateJointStatistics(FKMotionData data)
        {
            // 각 조인트별 통계
            var stats = new List<object>();
            
            for (int i = 0; i < 6; i++)
            {
                float min = float.MaxValue;
                float max = float.MinValue;
                float sum = 0;
                
                foreach (var frame in data.frames)
                {
                    if (frame.jointAngles != null && frame.jointAngles.Length > i)
                    {
                        min = Mathf.Min(min, frame.jointAngles[i]);
                        max = Mathf.Max(max, frame.jointAngles[i]);
                        sum += frame.jointAngles[i];
                    }
                }
                
                stats.Add(new
                {
                    joint = i + 1,
                    min,
                    max,
                    range = max - min,
                    average = sum / data.frames.Count
                });
            }
            
            return stats;
        }
        
        private float CalculatePathLength(FKMotionData data)
        {
            // 조인트 공간에서의 경로 길이
            float length = 0;
            
            for (int i = 1; i < data.frames.Count; i++)
            {
                float distance = 0;
                for (int j = 0; j < 6; j++)
                {
                    float diff = data.frames[i].jointAngles[j] - data.frames[i - 1].jointAngles[j];
                    distance += diff * diff;
                }
                length += Mathf.Sqrt(distance);
            }
            
            return length;
        }
        
        private float CalculateSmoothness(FKMotionData data)
        {
            // Jerk 기반 smoothness 측정
            if (data.frames.Count < 3)
                return 1.0f;
            
            float totalJerk = 0;
            
            for (int i = 2; i < data.frames.Count; i++)
            {
                for (int j = 0; j < 6; j++)
                {
                    if (data.frames[i].jointAccelerations != null && 
                        data.frames[i - 1].jointAccelerations != null)
                    {
                        float jerk = data.frames[i].jointAccelerations[j] - 
                                    data.frames[i - 1].jointAccelerations[j];
                        totalJerk += Mathf.Abs(jerk);
                    }
                }
            }
            
            // Normalize and invert (lower jerk = higher smoothness)
            return 1.0f / (1.0f + totalJerk / data.frames.Count);
        }
        
        private float CalculateComplexity(FKMotionData data)
        {
            // 모션의 복잡도 계산
            float complexity = 0;
            
            // 키프레임 비율
            float keyframeRatio = (float)data.frames.Count / data.originalFrameCount;
            complexity += (1 - keyframeRatio) * 0.3f;
            
            // 경로 길이
            float pathLength = CalculatePathLength(data);
            complexity += Mathf.Min(pathLength / 1000f, 1.0f) * 0.3f;
            
            // 속도 변화
            float velocityVariance = CalculateVelocityVariance(data);
            complexity += velocityVariance * 0.4f;
            
            return Mathf.Clamp01(complexity);
        }
        
        private float CalculateVelocityVariance(FKMotionData data)
        {
            if (data.frames.Count < 2)
                return 0;
            
            float[] avgVel = CalculateAverageVelocity(data);
            float variance = 0;
            int count = 0;
            
            foreach (var frame in data.frames)
            {
                if (frame.jointVelocities != null)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float diff = frame.jointVelocities[i] - avgVel[i];
                        variance += diff * diff;
                    }
                    count++;
                }
            }
            
            if (count > 0)
            {
                variance /= count;
            }
            
            return Mathf.Sqrt(variance) / 180f; // Normalize
        }
        
        /// <summary>
        /// 데이터 압축
        /// </summary>
        private string CompressData(string jsonContent, CompressionLevel level)
        {
            // 압축 레벨에 따른 처리
            switch (level)
            {
                case CompressionLevel.Low:
                    // 공백 제거
                    return jsonContent.Replace(" ", "").Replace("\n", "").Replace("\r", "");
                
                case CompressionLevel.Medium:
                    // JSON 최소화
                    var parsed = JsonConvert.DeserializeObject(jsonContent);
                    return JsonConvert.SerializeObject(parsed, Formatting.None);
                
                case CompressionLevel.High:
                    // Base64 인코딩 (실제 압축은 JsonMotionSerializer에서 처리)
                    return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(jsonContent));
                
                default:
                    return jsonContent;
            }
        }
        
        /// <summary>
        /// 파일 저장
        /// </summary>
        private async Task SaveExportFile(string content, string filePath)
        {
            // 디렉토리 생성
            string directory = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
            
            // 파일 저장
            await File.WriteAllTextAsync(filePath, content);
            
            #if UNITY_EDITOR
            UnityEditor.AssetDatabase.Refresh();
            #endif
        }
        
        /// <summary>
        /// 압축률 계산
        /// </summary>
        private float CalculateCompressionRatio(MotionDataJson original, FKMotionData compressed)
        {
            int originalFrames = original.motion?.keyframes?.Count ?? 0;
            int compressedFrames = compressed.frames.Count;
            
            if (originalFrames == 0)
                return 1.0f;
            
            return (float)compressedFrames / originalFrames;
        }
        
        /// <summary>
        /// ROS 타임스탬프 생성
        /// </summary>
        private object GetROSTimestamp()
        {
            var now = DateTime.UtcNow;
            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var elapsed = now - epoch;
            
            return new
            {
                secs = (int)elapsed.TotalSeconds,
                nsecs = (int)((elapsed.TotalSeconds - (int)elapsed.TotalSeconds) * 1000000000)
            };
        }
        
        /// <summary>
        /// 기본 옵션 생성
        /// </summary>
        private ExportOptions GetDefaultOptions()
        {
            return new ExportOptions
            {
                format = format,
                compression = compression,
                includeVelocity = includeVelocity,
                includeAcceleration = includeAcceleration,
                keyframeOnly = optimizeKeyframes,
                targetFrameRate = 0,
                simplifyTrajectory = false,
                reducePrecision = false,
                precisionDigits = 3
            };
        }
        
        /// <summary>
        /// 진행률 보고
        /// </summary>
        private void ReportProgress(ExportProgress progress)
        {
            OnExportProgress?.Invoke(progress);
        }
        
        /// <summary>
        /// 배치 내보내기
        /// </summary>
        public async Task<BatchExportResult> ExportMultiple(
            List<MotionDataJson> motions, 
            string outputDirectory,
            ExportOptions options)
        {
            BatchExportResult result = new BatchExportResult
            {
                totalFiles = motions.Count
            };
            
            var tasks = new List<Task<ExportResult>>();
            
            for (int i = 0; i < motions.Count; i++)
            {
                var motion = motions[i];
                string fileName = $"motion_{i:D3}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                string path = Path.Combine(outputDirectory, fileName);
                
                tasks.Add(ExportMotion(motion, path, options));
            }
            
            var results = await Task.WhenAll(tasks);
            
            result.successCount = results.Count(r => r.success);
            result.failedCount = results.Count(r => !r.success);
            result.totalSize = results.Sum(r => r.fileSize);
            result.totalTime = results.Sum(r => r.exportTime);
            
            Debug.Log($"[Export] Batch export complete: {result.successCount}/{result.totalFiles} succeeded");
            
            return result;
        }
    }
    
    // 지원 클래스들
    
    [Serializable]
    public class FKMotionData
    {
        public string name;
        public string robotModel;
        public float duration;
        public int frameRate;
        public string interpolationType = "linear";
        public List<FKFrame> frames;
        public int originalFrameCount;
        
        public FKMotionData Clone()
        {
            var clone = new FKMotionData
            {
                name = name,
                robotModel = robotModel,
                duration = duration,
                frameRate = frameRate,
                interpolationType = interpolationType,
                originalFrameCount = originalFrameCount,
                frames = new List<FKFrame>()
            };
            
            foreach (var frame in frames)
            {
                clone.frames.Add(frame.Clone());
            }
            
            return clone;
        }
    }
    
    [Serializable]
    public class FKFrame
    {
        public float time;
        public float[] jointAngles;
        public float[] jointVelocities;
        public float[] jointAccelerations;
        public string interpolation = "smooth";
        
        public FKFrame Clone()
        {
            return new FKFrame
            {
                time = time,
                jointAngles = (float[])jointAngles?.Clone(),
                jointVelocities = (float[])jointVelocities?.Clone(),
                jointAccelerations = (float[])jointAccelerations?.Clone(),
                interpolation = interpolation
            };
        }
    }
    
    [Serializable]
    public class ExportOptions
    {
        public MotionExportManager.ExportFormat format;
        public MotionExportManager.CompressionLevel compression;
        public bool includeVelocity;
        public bool includeAcceleration;
        public bool keyframeOnly;
        public int targetFrameRate;
        public bool simplifyTrajectory;
        public bool reducePrecision;
        public int precisionDigits = 3;
        public string fileName;
    }
    
    [Serializable]
    public class ExportResult
    {
        public bool success;
        public string filePath;
        public long fileSize;
        public int frameCount;
        public float compressionRatio;
        public float conversionTime;
        public float optimizationTime;
        public float exportTime;
        public string errorMessage;
        public DateTime startTime;
    }
    
    [Serializable]
    public class BatchExportResult
    {
        public int totalFiles;
        public int successCount;
        public int failedCount;
        public long totalSize;
        public float totalTime;
    }
    
    [Serializable]
    public class ExportProgress
    {
        public string phase;
        public float progress;
        public string message;
    }
}