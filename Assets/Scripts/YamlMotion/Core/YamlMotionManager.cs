using UnityEngine;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SmartTeaching.Motion.Yaml
{
    /// <summary>
    /// Central manager for the YAML Motion System
    /// Coordinates all components and provides a unified interface
    /// </summary>
    public class YamlMotionManager : MonoBehaviour
    {
        private static YamlMotionManager instance;
        public static YamlMotionManager Instance
        {
            get
            {
                if (instance == null)
                {
                    #if UNITY_2023_1_OR_NEWER
                    instance = FindFirstObjectByType<YamlMotionManager>();
                    #else
                    instance = FindObjectOfType<YamlMotionManager>();
                    #endif
                    if (instance == null)
                    {
                        GameObject go = new GameObject("YamlMotionManager");
                        instance = go.AddComponent<YamlMotionManager>();
                    }
                }
                return instance;
            }
        }
        
        [Header("Components")]
        public MotionRecorder recorder;
        public MotionEditor editor;
        public YamlMotionSerializer serializer;
        public YamlPresetAdapter adapter;
        public ROS2YamlBridge ros2Bridge;
        
        [Header("Settings")]
        public bool autoInitialize = true;
        public string defaultYamlPath = "yamlmotion";
        
        void Awake()
        {
            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            if (autoInitialize)
            {
                InitializeComponents();
            }
        }
        
        void Start()
        {
            // Double-check initialization in Start if components are still null
            if (recorder == null || editor == null || serializer == null || adapter == null || ros2Bridge == null)
            {
                Debug.LogWarning("[YamlMotionManager] Some components were null in Start, reinitializing...");
                InitializeComponents();
            }
        }
        
        /// <summary>
        /// Initializes all required components
        /// </summary>
        public void InitializeComponents()
        {
            // Initialize recorder
            if (recorder == null)
                recorder = GetComponent<MotionRecorder>();
            if (recorder == null)
                recorder = gameObject.AddComponent<MotionRecorder>();
                
            // Initialize editor
            if (editor == null)
                editor = GetComponent<MotionEditor>();
            if (editor == null)
                editor = gameObject.AddComponent<MotionEditor>();
                
            // Initialize serializer
            if (serializer == null)
                serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
                
            // Initialize adapter
            if (adapter == null)
                adapter = GetComponent<YamlPresetAdapter>();
            if (adapter == null)
                adapter = gameObject.AddComponent<YamlPresetAdapter>();
                
            // Initialize ROS2 bridge
            if (ros2Bridge == null)
                ros2Bridge = GetComponent<ROS2YamlBridge>();
            if (ros2Bridge == null)
                ros2Bridge = gameObject.AddComponent<ROS2YamlBridge>();
                
            Debug.Log("[YamlMotionManager] All components initialized");
        }
        
        /// <summary>
        /// Starts recording motion
        /// </summary>
        public void StartRecording()
        {
            if (recorder != null)
            {
                recorder.StartRecording();
                Debug.Log("[YamlMotionManager] Recording started");
            }
        }
        
        /// <summary>
        /// Stops recording and returns the recorded data
        /// </summary>
        public YamlMotionData StopRecording(string motionName)
        {
            if (recorder != null)
            {
                recorder.StopRecording();
                var data = recorder.ConvertToYaml(motionName);
                Debug.Log($"[YamlMotionManager] Recording stopped with {recorder.recordedWaypointCount} waypoints");
                return data;
            }
            return null;
        }
        
        /// <summary>
        /// Saves motion data to YAML file with context
        /// </summary>
        public async Task<bool> SaveMotionToYaml(YamlMotionData data, string fileName, SaveContext context = SaveContext.Recorded)
        {
            if (serializer != null)
            {
                bool success = await serializer.SaveYamlFileAsync(data, fileName, context);
                if (success)
                {
                    Debug.Log($"[YamlMotionManager] Motion saved to {context}/{fileName}");
                }
                return success;
            }
            return false;
        }

        /// <summary>
        /// Saves motion data to YAML file (backward compatibility)
        /// </summary>
        public async Task<bool> SaveMotionToYaml(YamlMotionData data, string fileName)
        {
            return await SaveMotionToYaml(data, fileName, SaveContext.Recorded);
        }
        
        /// <summary>
        /// Loads motion data from YAML file
        /// </summary>
        public async Task<YamlMotionData> LoadMotionFromYaml(string fileName)
        {
            if (serializer != null)
            {
                var data = await serializer.LoadYamlFileAsync(fileName);
                if (data != null)
                {
                    Debug.Log($"[YamlMotionManager] Motion loaded from {fileName}");
                }
                return data;
            }
            return null;
        }
        
        /// <summary>
        /// Converts YAML data to preset
        /// </summary>
        public MotionPreset ConvertYamlToPreset(YamlMotionData yamlData)
        {
            if (adapter != null)
            {
                return adapter.ConvertYamlToPreset(yamlData);
            }
            return null;
        }
        
        /// <summary>
        /// Converts preset to YAML data
        /// </summary>
        public YamlMotionData ConvertPresetToYaml(MotionPreset preset)
        {
            if (adapter != null)
            {
                return adapter.ConvertPresetToYaml(preset);
            }
            return null;
        }
        
        /// <summary>
        /// Publishes motion to ROS2
        /// </summary>
        public void PublishMotionToROS2(YamlMotionData data)
        {
            if (ros2Bridge != null && ros2Bridge.isConnected)
            {
                ros2Bridge.PublishYamlMotionData(data);
                Debug.Log("[YamlMotionManager] Motion published to ROS2");
            }
            else
            {
                Debug.LogWarning("[YamlMotionManager] ROS2 bridge not connected");
            }
        }
        
        /// <summary>
        /// Connects to ROS2
        /// </summary>
        public void ConnectToROS2()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.ConnectToROS2();
            }
        }
        
        /// <summary>
        /// Disconnects from ROS2
        /// </summary>
        public void DisconnectFromROS2()
        {
            if (ros2Bridge != null)
            {
                ros2Bridge.Disconnect();
            }
        }
        
        /// <summary>
        /// Gets list of available YAML files
        /// </summary>
        public string[] GetAvailableYamlFiles()
        {
            if (serializer != null)
            {
                return serializer.GetAvailableYamlFiles();
            }
            return new string[0];
        }
        
        /// <summary>
        /// Creates sample motion data for testing
        /// </summary>
        public YamlMotionData CreateSampleMotion()
        {
            return YamlMotionSerializer.CreateSampleData();
        }
        
        void OnDestroy()
        {
            if (ros2Bridge != null && ros2Bridge.isConnected)
            {
                ros2Bridge.Disconnect();
            }
        }
    }
}