using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace SmartTeaching.RobotMotion.Presets
{
    public class PresetManager : MonoBehaviour
    {
        #region Singleton
        private static PresetManager _instance;
        public static PresetManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<PresetManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("PresetManager");
                        _instance = go.AddComponent<PresetManager>();
                    }
                }
                return _instance;
            }
        }
        #endregion

        #region Constants
        private const int MAX_PRESETS = 10;
        private const string PRESET_FOLDER = "RobotMotionPresets";
        private const string PRESET_EXTENSION = ".rmp";
        private const int CURRENT_VERSION = 1;
        #endregion

        #region Public Properties
        public List<MotionPreset> LoadedPresets { get; private set; }
        public int PresetCount => LoadedPresets?.Count ?? 0;
        public bool HasAvailableSlot => PresetCount < MAX_PRESETS;
        #endregion

        #region Events
        public event Action<MotionPreset> OnPresetCreated;
        public event Action<MotionPreset> OnPresetUpdated;
        public event Action<string> OnPresetDeleted;
        public event Action<MotionPreset> OnPresetLoaded;
        public event Action<List<MotionPreset>> OnPresetsRefreshed;
        #endregion

        #region Private Fields
        private string presetDirectory;
        private Dictionary<string, MotionPreset> presetCache;
        private PresetValidator validator;
        #endregion

        #region Unity Lifecycle
        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            InitializePresetSystem();
        }

        void Start()
        {
            LoadAllPresets();
        }
        #endregion

        #region Initialization
        private void InitializePresetSystem()
        {
            presetDirectory = Path.Combine(Application.persistentDataPath, PRESET_FOLDER);
            if (!Directory.Exists(presetDirectory))
            {
                Directory.CreateDirectory(presetDirectory);
            }

            LoadedPresets = new List<MotionPreset>();
            presetCache = new Dictionary<string, MotionPreset>();
            validator = new PresetValidator();

            Debug.Log($"[PresetManager] Initialized. Directory: {presetDirectory}");
        }
        #endregion

        #region Public Methods - CRUD Operations
        
        public async Task<MotionPreset> CreatePresetFromRecording(
            MotionRecordingManager.RecordingSession session,
            string name,
            string description = "",
            PresetCategory category = PresetCategory.Custom)
        {
            if (!HasAvailableSlot)
            {
                Debug.LogError("[PresetManager] Maximum preset limit reached!");
                return null;
            }

            var preset = new MotionPreset
            {
                presetId = GeneratePresetId(),
                presetName = name,
                description = description,
                category = category,
                createdDate = DateTime.Now,
                modifiedDate = DateTime.Now,
                createdBy = SystemInfo.deviceName,
                modifiedBy = SystemInfo.deviceName,
                tags = ExtractAutoTags(session)
            };

            preset.motionData = ConvertSessionToMotionData(session);
            preset.metadata = GenerateMetadata(session, preset.motionData);
            preset.thumbnailData = await GenerateThumbnail(preset);
            
            preset.validation = validator.ValidatePreset(preset);
            preset.isValidated = preset.validation.isValid;

            if (!preset.isValidated)
            {
                Debug.LogWarning($"[PresetManager] Preset validation failed: {preset.validation.errors.Count} errors");
            }

            await SavePreset(preset);
            
            LoadedPresets.Add(preset);
            presetCache[preset.presetId] = preset;
            
            OnPresetCreated?.Invoke(preset);
            
            return preset;
        }

        public async Task<bool> UpdatePreset(MotionPreset preset)
        {
            if (preset == null || !presetCache.ContainsKey(preset.presetId))
            {
                Debug.LogError("[PresetManager] Invalid preset for update");
                return false;
            }

            preset.modifiedDate = DateTime.Now;
            preset.modifiedBy = SystemInfo.deviceName;
            
            preset.validation = validator.ValidatePreset(preset);
            preset.isValidated = preset.validation.isValid;
            
            await SavePreset(preset);
            presetCache[preset.presetId] = preset;
            
            OnPresetUpdated?.Invoke(preset);
            
            return true;
        }

        public bool DeletePreset(string presetId)
        {
            var preset = GetPreset(presetId);
            if (preset == null)
            {
                Debug.LogError($"[PresetManager] Preset not found: {presetId}");
                return false;
            }

            LoadedPresets.Remove(preset);
            presetCache.Remove(presetId);
            
            string filePath = GetPresetFilePath(presetId);
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
            
            OnPresetDeleted?.Invoke(presetId);
            
            Debug.Log($"[PresetManager] Deleted preset: {presetId}");
            return true;
        }

        public MotionPreset GetPreset(string presetId)
        {
            if (presetCache.TryGetValue(presetId, out MotionPreset preset))
            {
                return preset;
            }
            return null;
        }

        public List<MotionPreset> GetAllPresets()
        {
            return new List<MotionPreset>(LoadedPresets);
        }

        public List<MotionPreset> GetPresetsByCategory(PresetCategory category)
        {
            return LoadedPresets.Where(p => p.category == category).ToList();
        }

        public List<MotionPreset> SearchPresetsByTag(string tag)
        {
            return LoadedPresets.Where(p => p.tags != null && p.tags.Contains(tag)).ToList();
        }

        public void LoadPreset(MotionPreset preset)
        {
            if (preset != null)
            {
                OnPresetLoaded?.Invoke(preset);
                Debug.Log($"[PresetManager] Loaded preset: {preset.presetName}");
            }
        }
        #endregion

        #region File Operations
        
        private async Task SavePreset(MotionPreset preset)
        {
            string filePath = GetPresetFilePath(preset.presetId);
            
            await Task.Run(() =>
            {
                try
                {
                    string json = JsonUtility.ToJson(preset, true);
                    File.WriteAllText(filePath, json);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[PresetManager] Failed to save preset: {e.Message}");
                }
            });
            
            Debug.Log($"[PresetManager] Saved preset: {preset.presetName} ({preset.presetId})");
        }

        private void LoadAllPresets()
        {
            LoadedPresets.Clear();
            presetCache.Clear();

            if (!Directory.Exists(presetDirectory))
            {
                Directory.CreateDirectory(presetDirectory);
                CreateSamplePresets();
                return;
            }

            string[] files = Directory.GetFiles(presetDirectory, "*" + PRESET_EXTENSION);
            
            foreach (string file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    MotionPreset preset = JsonUtility.FromJson<MotionPreset>(json);
                    
                    if (preset != null)
                    {
                        LoadedPresets.Add(preset);
                        presetCache[preset.presetId] = preset;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[PresetManager] Failed to load preset: {file}\n{e.Message}");
                }
            }
            
            if (LoadedPresets.Count == 0)
            {
                CreateSamplePresets();
            }
            
            LoadedPresets.Sort((a, b) => b.createdDate.CompareTo(a.createdDate));
            
            if (LoadedPresets.Count > MAX_PRESETS)
            {
                LoadedPresets = LoadedPresets.Take(MAX_PRESETS).ToList();
            }
            
            OnPresetsRefreshed?.Invoke(LoadedPresets);
            
            Debug.Log($"[PresetManager] Loaded {LoadedPresets.Count} presets");
        }

        private void CreateSamplePresets()
        {
            var samplePresets = new List<MotionPreset>
            {
                CreateSamplePreset("Basic Pick and Place", "Simple pick and place operation", PresetCategory.PickAndPlace, 45.5f),
                CreateSamplePreset("Assembly Line Demo", "Complex assembly line demonstration", PresetCategory.Assembly, 120.0f),
                CreateSamplePreset("Welding Pattern A", "Standard welding pattern for Type A joints", PresetCategory.Welding, 85.2f)
            };

            foreach (var preset in samplePresets)
            {
                LoadedPresets.Add(preset);
                presetCache[preset.presetId] = preset;
                _ = SavePreset(preset);
            }

            OnPresetsRefreshed?.Invoke(LoadedPresets);
        }

        private MotionPreset CreateSamplePreset(string name, string description, PresetCategory category, float duration)
        {
            var preset = new MotionPreset
            {
                presetId = GeneratePresetId(),
                presetName = name,
                description = description,
                category = category,
                createdDate = DateTime.Now,
                modifiedDate = DateTime.Now,
                createdBy = "System",
                modifiedBy = "System",
                tags = new string[] { "sample", category.ToString().ToLower() },
                isValidated = true
            };

            preset.motionData = new MotionData
            {
                keyframes = GenerateSampleKeyframes(duration),
                totalDuration = duration,
                interpolation = InterpolationType.Cubic,
                statistics = new MotionStatistics
                {
                    maxVelocity = 180f,
                    maxAcceleration = 360f,
                    totalDistance = duration * 0.5f,
                    averageSpeed = 0.5f,
                    workspaceMin = new Vector3(-0.5f, -0.5f, 0),
                    workspaceMax = new Vector3(0.5f, 0.5f, 1f)
                }
            };

            preset.metadata = new PresetMetadata
            {
                version = CURRENT_VERSION,
                robotModel = "RB10-1300e",
                recordingFPS = 60f,
                totalFrames = (int)(duration * 60),
                keyframeCount = preset.motionData.keyframes.Count,
                compressionRatio = 0.1f
            };

            preset.validation = new ValidationResult
            {
                isValid = true,
                errors = new List<ValidationError>(),
                warnings = new List<ValidationWarning>(),
                validatedAt = DateTime.Now
            };

            return preset;
        }

        private List<MotionKeyframe> GenerateSampleKeyframes(float duration)
        {
            var keyframes = new List<MotionKeyframe>();
            int numKeyframes = Mathf.Max(5, (int)(duration / 10));
            
            for (int i = 0; i <= numKeyframes; i++)
            {
                float t = i / (float)numKeyframes;
                keyframes.Add(new MotionKeyframe
                {
                    time = t * duration,
                    jointValues = new float[] 
                    { 
                        Mathf.Sin(t * Mathf.PI * 2) * 45f,
                        Mathf.Cos(t * Mathf.PI * 2) * 30f,
                        Mathf.Sin(t * Mathf.PI) * 60f,
                        0f, 0f, 0f 
                    },
                    tcpPosition = new Vector3(
                        Mathf.Lerp(-0.3f, 0.3f, t),
                        Mathf.Lerp(0.2f, 0.5f, t),
                        Mathf.Lerp(0.1f, 0.4f, t)
                    ),
                    tcpRotation = Quaternion.Euler(0, t * 180f, 0),
                    speed = 1.0f,
                    type = KeyframeType.Smooth
                });
            }
            
            return keyframes;
        }

        private string GetPresetFilePath(string presetId)
        {
            return Path.Combine(presetDirectory, presetId + PRESET_EXTENSION);
        }
        #endregion

        #region Data Conversion
        
        private MotionData ConvertSessionToMotionData(MotionRecordingManager.RecordingSession session)
        {
            var motionData = new MotionData
            {
                keyframes = new List<MotionKeyframe>(),
                totalDuration = session.duration,
                interpolation = InterpolationType.Cubic,
                statistics = CalculateStatistics(session)
            };

            foreach (var frame in session.frames)
            {
                var keyframe = new MotionKeyframe
                {
                    time = frame.timestamp,
                    jointValues = frame.jointAngles,
                    tcpPosition = frame.tcpPosition,
                    tcpRotation = frame.tcpRotation,
                    speed = 1.0f,
                    type = KeyframeType.Smooth
                };
                
                motionData.keyframes.Add(keyframe);
            }
            
            motionData.jointLimits = GetRobotJointLimits();
            motionData.workspaceLimit = CalculateWorkspaceLimit(motionData.keyframes);
            
            return motionData;
        }

        private MotionStatistics CalculateStatistics(MotionRecordingManager.RecordingSession session)
        {
            var stats = new MotionStatistics();
            
            if (session.frames.Count < 2) return stats;
            
            float totalDistance = 0f;
            Vector3 minPos = session.frames[0].tcpPosition;
            Vector3 maxPos = session.frames[0].tcpPosition;
            
            for (int i = 1; i < session.frames.Count; i++)
            {
                var prev = session.frames[i - 1];
                var curr = session.frames[i];
                
                float dist = Vector3.Distance(prev.tcpPosition, curr.tcpPosition);
                totalDistance += dist;
                
                minPos = Vector3.Min(minPos, curr.tcpPosition);
                maxPos = Vector3.Max(maxPos, curr.tcpPosition);
                
                float dt = curr.timestamp - prev.timestamp;
                if (dt > 0)
                {
                    float velocity = dist / dt;
                    stats.maxVelocity = Mathf.Max(stats.maxVelocity, velocity);
                }
            }
            
            stats.totalDistance = totalDistance;
            stats.averageSpeed = session.duration > 0 ? totalDistance / session.duration : 0f;
            stats.workspaceMin = minPos;
            stats.workspaceMax = maxPos;
            
            return stats;
        }

        private PresetMetadata GenerateMetadata(MotionRecordingManager.RecordingSession session, MotionData motionData)
        {
            return new PresetMetadata
            {
                version = CURRENT_VERSION,
                robotModel = "RB10-1300e",
                recordingFPS = session.frameRate,
                totalFrames = session.frames.Count,
                keyframeCount = motionData.keyframes.Count,
                compressionRatio = session.frames.Count > 0 ? (float)motionData.keyframes.Count / session.frames.Count : 1f,
                customData = new Dictionary<string, object>()
            };
        }

        private string[] ExtractAutoTags(MotionRecordingManager.RecordingSession session)
        {
            var tags = new List<string>();
            
            if (session.duration < 5) tags.Add("short");
            else if (session.duration < 30) tags.Add("medium");
            else tags.Add("long");
            
            tags.Add(session.startTime.ToString("yyyy-MM"));
            
            return tags.ToArray();
        }

        private JointLimits[] GetRobotJointLimits()
        {
            return new JointLimits[]
            {
                new JointLimits { min = -180, max = 180, softMin = -170, softMax = 170 },
                new JointLimits { min = -130, max = 130, softMin = -120, softMax = 120 },
                new JointLimits { min = -162, max = 162, softMin = -150, softMax = 150 },
                new JointLimits { min = -180, max = 180, softMin = -170, softMax = 170 },
                new JointLimits { min = -180, max = 180, softMin = -170, softMax = 170 },
                new JointLimits { min = -180, max = 180, softMin = -170, softMax = 170 }
            };
        }

        private WorkspaceLimit CalculateWorkspaceLimit(List<MotionKeyframe> keyframes)
        {
            if (keyframes.Count == 0) return new WorkspaceLimit();
            
            Vector3 min = keyframes[0].tcpPosition;
            Vector3 max = keyframes[0].tcpPosition;
            
            foreach (var kf in keyframes)
            {
                min = Vector3.Min(min, kf.tcpPosition);
                max = Vector3.Max(max, kf.tcpPosition);
            }
            
            return new WorkspaceLimit
            {
                center = (min + max) / 2,
                size = max - min,
                enforceLimit = true
            };
        }

        private async Task<byte[]> GenerateThumbnail(MotionPreset preset)
        {
            await Task.Delay(100);
            return new byte[0];
        }

        private string GeneratePresetId()
        {
            return $"PRESET_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString().Substring(0, 8)}";
        }
        #endregion

        #region Import/Export
        
        public async Task<bool> ExportPreset(string presetId, string exportPath)
        {
            var preset = GetPreset(presetId);
            if (preset == null) return false;
            
            await Task.Run(() =>
            {
                string json = JsonUtility.ToJson(preset, true);
                File.WriteAllText(exportPath, json);
            });
            
            return true;
        }
        
        public async Task<MotionPreset> ImportPreset(string importPath)
        {
            if (!File.Exists(importPath)) return null;
            
            if (!HasAvailableSlot)
            {
                Debug.LogError("[PresetManager] No available preset slots");
                return null;
            }
            
            MotionPreset preset = null;
            
            await Task.Run(() =>
            {
                string json = File.ReadAllText(importPath);
                preset = JsonUtility.FromJson<MotionPreset>(json);
            });
            
            if (preset != null)
            {
                preset.presetId = GeneratePresetId();
                preset.modifiedDate = DateTime.Now;
                
                await SavePreset(preset);
                LoadedPresets.Add(preset);
                presetCache[preset.presetId] = preset;
                
                OnPresetCreated?.Invoke(preset);
            }
            
            return preset;
        }
        #endregion
    }

    #region Data Classes
    [Serializable]
    public class MotionPreset
    {
        public string presetId;
        public string presetName;
        public string description;
        public PresetCategory category;
        public string[] tags;
        public DateTime createdDate;
        public DateTime modifiedDate;
        public string createdBy;
        public string modifiedBy;
        public MotionData motionData;
        public PresetMetadata metadata;
        public byte[] thumbnailData;
        public bool isValidated;
        public ValidationResult validation;
        
        public MotionPreset Clone()
        {
            var clone = new MotionPreset
            {
                presetId = this.presetId,
                presetName = this.presetName,
                description = this.description,
                category = this.category,
                tags = this.tags != null ? (string[])this.tags.Clone() : null,
                createdDate = this.createdDate,
                modifiedDate = this.modifiedDate,
                createdBy = this.createdBy,
                modifiedBy = this.modifiedBy,
                motionData = this.motionData,  // Note: This is a shallow copy - may need deep copy if modified
                metadata = this.metadata,       // Note: This is a shallow copy - may need deep copy if modified
                thumbnailData = this.thumbnailData != null ? (byte[])this.thumbnailData.Clone() : null,
                isValidated = this.isValidated,
                validation = this.validation
            };
            return clone;
        }
    }

    [Serializable]
    public class MotionData
    {
        public List<MotionKeyframe> keyframes;
        public float totalDuration;
        public InterpolationType interpolation;
        public MotionStatistics statistics;
        public JointLimits[] jointLimits;
        public WorkspaceLimit workspaceLimit;
    }

    [Serializable]
    public class MotionKeyframe
    {
        public float time;
        public float[] jointValues;
        public Vector3 tcpPosition;
        public Quaternion tcpRotation;
        public float speed;
        public KeyframeType type;
        public BezierHandle inHandle;
        public BezierHandle outHandle;
        
        public MotionKeyframe Clone()
        {
            var clone = new MotionKeyframe
            {
                time = this.time,
                jointValues = this.jointValues != null ? (float[])this.jointValues.Clone() : null,
                tcpPosition = this.tcpPosition,
                tcpRotation = this.tcpRotation,
                speed = this.speed,
                type = this.type,
                inHandle = this.inHandle != null ? new BezierHandle { position = this.inHandle.position, weight = this.inHandle.weight } : null,
                outHandle = this.outHandle != null ? new BezierHandle { position = this.outHandle.position, weight = this.outHandle.weight } : null
            };
            return clone;
        }
    }

    [Serializable]
    public class PresetMetadata
    {
        public int version;
        public string robotModel;
        public float recordingFPS;
        public int totalFrames;
        public int keyframeCount;
        public float compressionRatio;
        public Dictionary<string, object> customData;
    }

    [Serializable]
    public class MotionStatistics
    {
        public float maxVelocity;
        public float maxAcceleration;
        public float totalDistance;
        public float averageSpeed;
        public Vector3 workspaceMin;
        public Vector3 workspaceMax;
        public float[] jointRangeUsed;
    }

    [Serializable]
    public class ValidationResult
    {
        public bool isValid;
        public List<ValidationError> errors;
        public List<ValidationWarning> warnings;
        public DateTime validatedAt;
    }

    [Serializable]
    public class ValidationError
    {
        public string code;
        public string message;
        public float timestamp;
        public int keyframeIndex;
    }

    [Serializable]
    public class ValidationWarning
    {
        public string code;
        public string message;
        public WarningSeverity severity;
    }

    [Serializable]
    public class JointLimits
    {
        public float min;
        public float max;
        public float softMin;
        public float softMax;
    }

    [Serializable]
    public class WorkspaceLimit
    {
        public Vector3 center;
        public Vector3 size;
        public bool enforceLimit;
    }

    [Serializable]
    public class BezierHandle
    {
        public Vector2 position;
        public float weight;
    }

    public enum PresetCategory
    {
        Basic,
        PickAndPlace,
        Assembly,
        Welding,
        Painting,
        Custom
    }

    public enum InterpolationType
    {
        Linear,
        Cubic,
        Bezier,
        Spline
    }

    public enum KeyframeType
    {
        Linear,
        Smooth,
        Sharp,
        Hold
    }

    public enum WarningSeverity
    {
        Low,
        Medium,
        High
    }

    public class PresetValidator
    {
        public ValidationResult ValidatePreset(MotionPreset preset)
        {
            var result = new ValidationResult
            {
                errors = new List<ValidationError>(),
                warnings = new List<ValidationWarning>(),
                validatedAt = DateTime.Now
            };
            
            ValidateJointLimits(preset, result);
            ValidateWorkspace(preset, result);
            ValidateKinematics(preset, result);
            ValidateContinuity(preset, result);
            
            result.isValid = result.errors.Count == 0;
            
            return result;
        }
        
        private void ValidateJointLimits(MotionPreset preset, ValidationResult result)
        {
            if (preset.motionData == null || preset.motionData.jointLimits == null) return;
            
            var limits = preset.motionData.jointLimits;
            
            foreach (var keyframe in preset.motionData.keyframes)
            {
                for (int i = 0; i < keyframe.jointValues.Length && i < limits.Length; i++)
                {
                    float value = keyframe.jointValues[i];
                    var limit = limits[i];
                    
                    if (value < limit.min || value > limit.max)
                    {
                        result.errors.Add(new ValidationError
                        {
                            code = "JOINT_LIMIT_EXCEEDED",
                            message = $"Joint {i + 1} exceeds limit: {value}°",
                            timestamp = keyframe.time,
                            keyframeIndex = preset.motionData.keyframes.IndexOf(keyframe)
                        });
                    }
                }
            }
        }
        
        private void ValidateWorkspace(MotionPreset preset, ValidationResult result)
        {
            // Simplified validation
        }
        
        private void ValidateKinematics(MotionPreset preset, ValidationResult result)
        {
            const float MAX_VELOCITY = 180f;
            
            var keyframes = preset.motionData.keyframes;
            
            for (int i = 1; i < keyframes.Count; i++)
            {
                var prev = keyframes[i - 1];
                var curr = keyframes[i];
                float dt = curr.time - prev.time;
                
                if (dt <= 0) continue;
                
                for (int j = 0; j < curr.jointValues.Length; j++)
                {
                    float velocity = Mathf.Abs(curr.jointValues[j] - prev.jointValues[j]) / dt;
                    
                    if (velocity > MAX_VELOCITY)
                    {
                        result.warnings.Add(new ValidationWarning
                        {
                            code = "HIGH_VELOCITY",
                            message = $"Joint {j + 1} velocity: {velocity:F1}°/s",
                            severity = WarningSeverity.Medium
                        });
                    }
                }
            }
        }
        
        private void ValidateContinuity(MotionPreset preset, ValidationResult result)
        {
            const float MAX_JUMP = 10f;
            
            var keyframes = preset.motionData.keyframes;
            
            for (int i = 1; i < keyframes.Count; i++)
            {
                var prev = keyframes[i - 1];
                var curr = keyframes[i];
                
                for (int j = 0; j < curr.jointValues.Length; j++)
                {
                    float jump = Mathf.Abs(curr.jointValues[j] - prev.jointValues[j]);
                    
                    if (jump > MAX_JUMP)
                    {
                        result.warnings.Add(new ValidationWarning
                        {
                            code = "MOTION_DISCONTINUITY",
                            message = $"Large jump in joint {j + 1}: {jump:F1}°",
                            severity = WarningSeverity.High
                        });
                    }
                }
            }
        }
    }
    #endregion
}