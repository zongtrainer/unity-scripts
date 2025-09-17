using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Newtonsoft.Json;
using SmartTeaching.MotionSystem.Core;
using SmartTeaching.Motion.Yaml;
using System.IO.Compression;
using System.Text;

namespace SmartTeaching.MotionSystem.Serialization
{
    /// <summary>
    /// JSON 기반 모션 직렬화 시스템
    /// YAML 시스템과의 호환성을 유지하면서 점진적 마이그레이션 지원
    /// </summary>
    public class JsonMotionSerializer : MonoBehaviour
    {
        private static JsonMotionSerializer _instance;
        public static JsonMotionSerializer Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<JsonMotionSerializer>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("JsonMotionSerializer");
                        _instance = go.AddComponent<JsonMotionSerializer>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _instance;
            }
        }
        
        public enum SerializationFormat
        {
            Compact,      // 최소화된 JSON
            Pretty,       // 들여쓰기 포함
            Compressed    // GZip 압축
        }
        
        private JsonSerializerSettings jsonSettings;
        private YamlMotionSerializer yamlSerializer;
        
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
            
            InitializeSettings();
            
            // YAML 시리얼라이저 참조 (호환성 유지)
            yamlSerializer = GetComponent<YamlMotionSerializer>();
            if (yamlSerializer == null)
            {
                yamlSerializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
        }
        
        private void InitializeSettings()
        {
            jsonSettings = new JsonSerializerSettings
            {
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                NullValueHandling = NullValueHandling.Ignore,
                Formatting = Formatting.Indented,
                DateFormatHandling = DateFormatHandling.IsoDateFormat,
                ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver()
            };
        }
        
        /// <summary>
        /// MotionDataJson을 JSON 문자열로 직렬화
        /// </summary>
        public string SerializeMotion(MotionDataJson data, SerializationFormat format = SerializationFormat.Pretty)
        {
            if (data == null)
            {
                Debug.LogError("[JsonSerializer] Null data provided for serialization");
                return null;
            }
            
            try
            {
                // 통계 업데이트
                if (data.motion?.statistics != null && data.motion.keyframes != null)
                {
                    data.motion.statistics.Calculate(data.motion.keyframes);
                }
                
                // 유효성 검사
                if (!data.Validate())
                {
                    Debug.LogWarning("[JsonSerializer] Data validation failed, but continuing serialization");
                }
                
                string json;
                switch (format)
                {
                    case SerializationFormat.Compact:
                        json = JsonConvert.SerializeObject(data, Formatting.None, jsonSettings);
                        break;
                    
                    case SerializationFormat.Pretty:
                        json = JsonConvert.SerializeObject(data, Formatting.Indented, jsonSettings);
                        break;
                    
                    case SerializationFormat.Compressed:
                        json = JsonConvert.SerializeObject(data, Formatting.None, jsonSettings);
                        json = CompressString(json);
                        break;
                    
                    default:
                        json = JsonConvert.SerializeObject(data, jsonSettings);
                        break;
                }
                
                Debug.Log($"[JsonSerializer] Serialization successful - Format: {format}, Size: {json.Length} bytes");
                return json;
            }
            catch (Exception e)
            {
                Debug.LogError($"[JsonSerializer] Serialization error: {e.Message}\n{e.StackTrace}");
                return null;
            }
        }
        
        /// <summary>
        /// JSON 문자열을 MotionDataJson으로 역직렬화
        /// </summary>
        public MotionDataJson DeserializeMotion(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[JsonSerializer] Empty JSON string provided");
                return null;
            }
            
            try
            {
                // 압축된 데이터 확인 및 해제
                if (IsCompressed(json))
                {
                    json = DecompressString(json);
                }
                
                var data = JsonConvert.DeserializeObject<MotionDataJson>(json, jsonSettings);
                
                if (data != null && data.Validate())
                {
                    Debug.Log($"[JsonSerializer] Deserialization successful - Version: {data.version}");
                }
                
                return data;
            }
            catch (Exception e)
            {
                Debug.LogError($"[JsonSerializer] Deserialization error: {e.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 모션 데이터를 파일로 저장
        /// </summary>
        public async Task<bool> SaveMotionFile(MotionDataJson data, string filePath, SerializationFormat format = SerializationFormat.Pretty)
        {
            try
            {
                if (data == null)
                {
                    Debug.LogError("[JsonSerializer] Cannot save null data");
                    return false;
                }
                
                // 디렉토리 생성
                string directory = Path.GetDirectoryName(filePath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                // 파일 확장자 확인
                if (!filePath.EndsWith(".json"))
                {
                    filePath += ".json";
                }
                
                // 직렬화
                string json = SerializeMotion(data, format);
                if (string.IsNullOrEmpty(json))
                {
                    return false;
                }
                
                // 파일 저장
                await File.WriteAllTextAsync(filePath, json);
                
                #if UNITY_EDITOR
                UnityEditor.AssetDatabase.Refresh();
                #endif
                
                Debug.Log($"[JsonSerializer] File saved: {filePath} ({new FileInfo(filePath).Length / 1024f:F2} KB)");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[JsonSerializer] Save error: {e.Message}");
                return false;
            }
        }
        
        /// <summary>
        /// 파일에서 모션 데이터 로드
        /// </summary>
        public async Task<MotionDataJson> LoadMotionFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    Debug.LogError($"[JsonSerializer] File not found: {filePath}");
                    return null;
                }
                
                string json = await File.ReadAllTextAsync(filePath);
                var data = DeserializeMotion(json);
                
                if (data != null)
                {
                    Debug.Log($"[JsonSerializer] File loaded: {filePath}");
                }
                
                return data;
            }
            catch (Exception e)
            {
                Debug.LogError($"[JsonSerializer] Load error: {e.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// YAML 데이터를 JSON 포맷으로 변환
        /// </summary>
        public MotionDataJson ConvertFromYaml(YamlMotionData yamlData)
        {
            if (yamlData == null)
            {
                Debug.LogError("[JsonSerializer] Null YAML data provided");
                return null;
            }
            
            try
            {
                var jsonData = new MotionDataJson
                {
                    version = "2.0",
                    format = "json",
                    metadata = new MotionMetadata
                    {
                        robotModel = yamlData.Metadata?.GetValueOrDefault("robot_type", "RB10-1300e")?.ToString() ?? "RB10-1300e",
                        coordinateSystem = "FK", // 기존 YAML 데이터는 FK 기반
                        createdDate = yamlData.Metadata?.GetValueOrDefault("created_at", DateTime.Now.ToString())?.ToString(),
                        description = yamlData.Metadata?.GetValueOrDefault("description", "Converted from YAML")?.ToString(),
                        fps = 60
                    },
                    motion = new MotionContent
                    {
                        keyframes = new List<Core.MotionKeyframe>(),
                        interpolationType = "linear"
                    }
                };
                
                // 모션 데이터 변환
                if (yamlData.Motions != null && yamlData.Motions.Count > 0)
                {
                    var firstMotion = yamlData.Motions[0];
                    
                    // 웨이포인트를 키프레임으로 변환
                    if (firstMotion.Waypoints != null)
                    {
                        float currentTime = 0;
                        foreach (var waypoint in firstMotion.Waypoints)
                        {
                            var keyframe = new Core.MotionKeyframe
                            {
                                time = currentTime,
                                speed = waypoint.Speed,
                                type = waypoint.Type == "cartesian" ? "smooth" : "sharp"
                            };
                            
                            // IK 데이터 (TCP 위치)
                            if (waypoint.Pose != null)
                            {
                                keyframe.ikData = new IKData
                                {
                                    position = new Vector3Json(new Vector3(
                                        waypoint.Pose.Position.X,
                                        waypoint.Pose.Position.Y,
                                        waypoint.Pose.Position.Z
                                    )),
                                    rotation = new QuaternionJson(Quaternion.Euler(
                                        waypoint.Pose.Orientation.Rx,
                                        waypoint.Pose.Orientation.Ry,
                                        waypoint.Pose.Orientation.Rz
                                    ))
                                };
                            }
                            
                            // FK 데이터 (조인트 각도)
                            if (waypoint.JointAngles != null && waypoint.JointAngles.Length > 0)
                            {
                                keyframe.fkData = new FKData
                                {
                                    jointAngles = waypoint.JointAngles
                                };
                            }
                            
                            jsonData.motion.keyframes.Add(keyframe);
                            currentTime += 0.1f; // 기본 시간 간격
                        }
                    }
                    
                    // 파라미터 변환
                    if (firstMotion.Parameters != null)
                    {
                        jsonData.motion.interpolationType = firstMotion.Parameters.MotionType == "linear" ? "linear" : "cubic";
                    }
                    
                    // 전체 시간 계산
                    if (jsonData.motion.keyframes.Count > 0)
                    {
                        jsonData.motion.duration = jsonData.motion.keyframes[jsonData.motion.keyframes.Count - 1].time;
                    }
                }
                
                // 통계 계산
                jsonData.motion.statistics?.Calculate(jsonData.motion.keyframes);
                
                Debug.Log($"[JsonSerializer] Successfully converted YAML to JSON - {jsonData.motion.keyframes.Count} keyframes");
                return jsonData;
            }
            catch (Exception e)
            {
                Debug.LogError($"[JsonSerializer] YAML conversion error: {e.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// 프리셋 데이터 변환
        /// </summary>
        public PresetDataJson ConvertPreset(Motion.Yaml.MotionPreset oldPreset)
        {
            if (oldPreset == null)
                return null;
                
            var presetData = new PresetDataJson
            {
                presetId = oldPreset.presetId ?? Guid.NewGuid().ToString(),
                presetName = oldPreset.presetName,
                category = oldPreset.category.ToString(),
                createdDate = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
            
            // 모션 데이터 생성
            presetData.motionData = new MotionDataJson
            {
                metadata = new MotionMetadata
                {
                    description = oldPreset.description
                },
                motion = new MotionContent
                {
                    keyframes = new List<Core.MotionKeyframe>()
                }
            };
            
            // 기존 프리셋의 keyframes를 변환
            if (oldPreset.motionData?.keyframes != null)
            {
                foreach (var oldKf in oldPreset.motionData.keyframes)
                {
                    var newKf = new Core.MotionKeyframe
                    {
                        time = oldKf.time,
                        ikData = new IKData(oldKf.tcpPosition, oldKf.tcpRotation),
                        fkData = new FKData { jointAngles = oldKf.jointValues ?? new float[6] },
                        speed = oldKf.speed
                    };
                    presetData.motionData.motion.keyframes.Add(newKf);
                }
            }
            
            return presetData;
        }
        
        /// <summary>
        /// 유효성 검사
        /// </summary>
        public ValidationResult ValidateJsonData(MotionDataJson data)
        {
            var result = new ValidationResult();
            
            if (data == null)
            {
                result.AddError("Data is null");
                return result;
            }
            
            if (string.IsNullOrEmpty(data.version))
            {
                result.AddError("Version is missing");
            }
            
            if (data.metadata == null)
            {
                result.AddError("Metadata is missing");
            }
            
            if (data.motion == null)
            {
                result.AddError("Motion data is missing");
            }
            else if (data.motion.keyframes == null || data.motion.keyframes.Count == 0)
            {
                result.AddError("No keyframes found");
            }
            
            // 키프레임 검사
            if (data.motion?.keyframes != null)
            {
                for (int i = 0; i < data.motion.keyframes.Count; i++)
                {
                    var kf = data.motion.keyframes[i];
                    if (kf.ikData == null && kf.fkData == null)
                    {
                        result.AddWarning($"Keyframe {i} has no IK or FK data");
                    }
                    
                    if (i > 0 && kf.time <= data.motion.keyframes[i - 1].time)
                    {
                        result.AddError($"Keyframe {i} has invalid time sequence");
                    }
                }
            }
            
            result.isValid = result.errors.Count == 0;
            return result;
        }
        
        // 압축 유틸리티
        private string CompressString(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            using (var mso = new MemoryStream())
            {
                using (var gs = new GZipStream(mso, CompressionMode.Compress))
                {
                    gs.Write(bytes, 0, bytes.Length);
                }
                return Convert.ToBase64String(mso.ToArray());
            }
        }
        
        private string DecompressString(string compressedText)
        {
            byte[] bytes = Convert.FromBase64String(compressedText);
            using (var msi = new MemoryStream(bytes))
            using (var gs = new GZipStream(msi, CompressionMode.Decompress))
            using (var mso = new MemoryStream())
            {
                gs.CopyTo(mso);
                return Encoding.UTF8.GetString(mso.ToArray());
            }
        }
        
        private bool IsCompressed(string text)
        {
            try
            {
                Convert.FromBase64String(text);
                return true;
            }
            catch
            {
                return false;
            }
        }
        
        /// <summary>
        /// 사용 가능한 JSON 파일 목록 가져오기
        /// </summary>
        public string[] GetAvailableJsonFiles()
        {
            string directory = Path.Combine(Application.dataPath, "MotionData", "JSON");
            if (Directory.Exists(directory))
            {
                var files = Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories);
                var fileNames = new string[files.Length];
                for (int i = 0; i < files.Length; i++)
                {
                    fileNames[i] = Path.GetFileNameWithoutExtension(files[i]);
                }
                return fileNames;
            }
            return new string[0];
        }
    }
    
    public class ValidationResult
    {
        public bool isValid { get; set; }
        public List<string> errors { get; private set; }
        public List<string> warnings { get; private set; }
        
        public ValidationResult()
        {
            errors = new List<string>();
            warnings = new List<string>();
            isValid = true;
        }
        
        public void AddError(string error)
        {
            errors.Add(error);
            isValid = false;
        }
        
        public void AddWarning(string warning)
        {
            warnings.Add(warning);
        }
    }
}