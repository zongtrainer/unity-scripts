using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SmartTeaching.Motion.Yaml
{
    public enum SaveContext
    {
        Recorded,
        Edited,
        Exported
    }

    public class YamlMotionSerializer : MonoBehaviour
    {
        private ISerializer serializer;
        private IDeserializer deserializer;
        private string saveDirectory = "yamlmotion";
        
        public static event Action<string> OnSerializationSuccess;
        public static event Action<string> OnSerializationError;

        void Awake()
        {
            InitializeSerializers();
        }

        private void InitializeSerializers()
        {
            serializer = new SerializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .Build();
                
            deserializer = new DeserializerBuilder()
                .WithNamingConvention(UnderscoredNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();
        }

        /// <summary>
        /// Serialize to ROS2-compatible YAML format
        /// </summary>
        public string SerializeToROS2Yaml(YamlMotionData data)
        {
            try
            {
                if (data == null)
                    throw new ArgumentNullException(nameof(data));

                // Convert to ROS2-compatible format
                var ros2Data = ROS2YamlData.FromUnityData(data);
                
                string yaml = serializer.Serialize(ros2Data);
                OnSerializationSuccess?.Invoke("ROS2 serialization successful");
                return yaml;
            }
            catch (Exception e)
            {
                Debug.LogError($"[YamlSerializer] ROS2 serialization error: {e.Message}");
                OnSerializationError?.Invoke(e.Message);
                return null;
            }
        }

        public string SerializeToYaml(YamlMotionData data)
        {
            try
            {
                if (data == null)
                    throw new ArgumentNullException(nameof(data));

                if (!data.Validate())
                    Debug.LogWarning("[YamlSerializer] Data validation failed");

                string yaml = serializer.Serialize(data);
                OnSerializationSuccess?.Invoke("Serialization successful");
                return yaml;
            }
            catch (Exception e)
            {
                Debug.LogError($"[YamlSerializer] Error: {e.Message}");
                OnSerializationError?.Invoke(e.Message);
                return null;
            }
        }

        public YamlMotionData DeserializeFromYaml(string yamlContent)
        {
            try
            {
                if (string.IsNullOrEmpty(yamlContent))
                    throw new ArgumentException("Empty YAML content");

                var data = deserializer.Deserialize<YamlMotionData>(yamlContent);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogError($"[YamlSerializer] Deserialization error: {e.Message}");
                return null;
            }
        }

        public async Task<bool> SaveYamlFileAsync(YamlMotionData data, string fileName, SaveContext context = SaveContext.Recorded, bool useROS2Format = true)
        {
            try
            {
                // 컨텍스트에 따른 하위 폴더 결정
                string subFolder = context switch
                {
                    SaveContext.Recorded => "recorded",
                    SaveContext.Edited => "edited",
                    SaveContext.Exported => "exported",
                    _ => "recorded"
                };

                string directory = Path.Combine(Application.dataPath, "yamlmotion", subFolder);
                if (!Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                if (!fileName.EndsWith(".yaml"))
                    fileName += ".yaml";

                string path = Path.Combine(directory, fileName);
                
                // Use ROS2 format by default
                string yamlContent = useROS2Format ? SerializeToROS2Yaml(data) : SerializeToYaml(data);

                await File.WriteAllTextAsync(path, yamlContent);

                #if UNITY_EDITOR
                UnityEditor.AssetDatabase.Refresh();
                #endif

                Debug.Log($"[YamlSerializer] Saved to {context} folder ({(useROS2Format ? "ROS2" : "Unity")} format): {path}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[YamlSerializer] Save error: {e.Message}");
                return false;
            }
        }

        // 하위 호환성을 위한 오버로드 메서드
        public async Task<bool> SaveYamlFileAsync(YamlMotionData data, string fileName)
        {
            return await SaveYamlFileAsync(data, fileName, SaveContext.Recorded);
        }

        public async Task<YamlMotionData> LoadYamlFileAsync(string fileName)
        {
            try
            {
                if (!fileName.EndsWith(".yaml"))
                    fileName += ".yaml";

                // 모든 하위 폴더에서 파일 검색
                string[] subFolders = { "", "recorded", "edited", "exported" };
                string foundPath = null;

                foreach (var subFolder in subFolders)
                {
                    string path = string.IsNullOrEmpty(subFolder) 
                        ? Path.Combine(Application.dataPath, "yamlmotion", fileName)
                        : Path.Combine(Application.dataPath, "yamlmotion", subFolder, fileName);

                    if (File.Exists(path))
                    {
                        foundPath = path;
                        Debug.Log($"[YamlSerializer] Found file in {(string.IsNullOrEmpty(subFolder) ? "root" : subFolder)} folder");
                        break;
                    }
                }

                if (foundPath == null)
                {
                    Debug.LogError($"[YamlSerializer] File not found in any subfolder: {fileName}");
                    return null;
                }

                string yamlContent = await File.ReadAllTextAsync(foundPath);
                return DeserializeFromYaml(yamlContent);
            }
            catch (Exception e)
            {
                Debug.LogError($"[YamlSerializer] Load error: {e.Message}");
                return null;
            }
        }

        public bool ValidateYamlStructure(string yamlContent)
        {
            try
            {
                var data = DeserializeFromYaml(yamlContent);
                return data != null && data.Validate();
            }
            catch
            {
                return false;
            }
        }

        public string[] GetAvailableYamlFiles()
        {
            string path = Path.Combine(Application.dataPath, saveDirectory);
            if (Directory.Exists(path))
            {
                var files = Directory.GetFiles(path, "*.yaml", SearchOption.AllDirectories);
                var fileNames = new string[files.Length];
                for (int i = 0; i < files.Length; i++)
                {
                    fileNames[i] = Path.GetFileNameWithoutExtension(files[i]);
                }
                return fileNames;
            }
            return new string[0];
        }

        public static YamlMotionData CreateSampleData()
        {
            var data = new YamlMotionData
            {
                Version = "1.0",
                Metadata = new Dictionary<string, object>
                {
                    ["created_at"] = System.DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    ["description"] = "Sample motion data",
                    ["robot_type"] = "ur5"
                },
                Motions = new List<MotionDefinition>
                {
                    new MotionDefinition
                    {
                        Name = "sample_motion",
                        Parameters = new MotionParameters
                        {
                            LinearSpeed = 0.5f,
                            AngularSpeed = 1.0f,
                            Acceleration = 1.2f,
                            BlendRadius = 0.1f,
                            MotionType = "linear",
                            CoordinateFrame = "base"
                        },
                        Waypoints = new List<Waypoint>
                        {
                            new Waypoint
                            {
                                Id = 1,
                                Type = "cartesian",
                                Pose = new PoseData
                                {
                                    Position = new PositionData { X = 0.5f, Y = 0.3f, Z = 0.2f },
                                    Orientation = new OrientationData { Rx = 0, Ry = 0, Rz = 0 }
                                },
                                Speed = 0.5f,
                                BlendRadius = 0.05f
                            }
                        }
                    }
                }
            };
            
            return data;
        }
    }
}