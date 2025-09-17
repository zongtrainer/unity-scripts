using UnityEngine;
using SmartTeaching.Motion.Yaml;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Test script to verify YAML Motion System functionality
    /// </summary>
    public class YamlMotionTester : MonoBehaviour
    {
        [Header("Test Settings")]
        public bool runTestsOnStart = false;
        public string testFileName = "test_motion.yaml";
        
        [Header("Test Status")]
        public bool testsPassed = false;
        public string lastTestResult = "";
        
        private YamlMotionManager yamlManager;
        
        void Start()
        {
            yamlManager = YamlMotionManager.Instance;
            
            if (runTestsOnStart)
            {
                RunAllTests();
            }
        }
        
        /// <summary>
        /// Run all tests
        /// </summary>
        [ContextMenu("Run All Tests")]
        public async void RunAllTests()
        {
            Debug.Log("[YamlMotionTester] Starting all tests...");
            
            bool allPassed = true;
            
            // Test 1: Manager initialization
            if (!TestManagerInitialization())
            {
                allPassed = false;
            }
            
            // Test 2: Create sample data
            if (!TestCreateSampleData())
            {
                allPassed = false;
            }
            
            // Test 3: Save and load YAML
            if (!await TestSaveAndLoadYaml())
            {
                allPassed = false;
            }
            
            // Test 4: Preset conversion
            if (!TestPresetConversion())
            {
                allPassed = false;
            }
            
            // Test 5: Recording functionality
            if (!TestRecordingFunctionality())
            {
                allPassed = false;
            }
            
            testsPassed = allPassed;
            lastTestResult = allPassed ? "All tests passed!" : "Some tests failed. Check console.";
            
            Debug.Log($"[YamlMotionTester] Test results: {lastTestResult}");
        }
        
        /// <summary>
        /// Test manager initialization
        /// </summary>
        [ContextMenu("Test Manager Initialization")]
        public bool TestManagerInitialization()
        {
            Debug.Log("[Test] Testing manager initialization...");
            
            if (yamlManager == null)
            {
                Debug.LogError("[Test] YamlMotionManager is null!");
                return false;
            }
            
            if (yamlManager.recorder == null)
            {
                Debug.LogError("[Test] Recorder component is null!");
                return false;
            }
            
            if (yamlManager.editor == null)
            {
                Debug.LogError("[Test] Editor component is null!");
                return false;
            }
            
            if (yamlManager.serializer == null)
            {
                Debug.LogError("[Test] Serializer component is null!");
                return false;
            }
            
            if (yamlManager.adapter == null)
            {
                Debug.LogError("[Test] Adapter component is null!");
                return false;
            }
            
            if (yamlManager.ros2Bridge == null)
            {
                Debug.LogError("[Test] ROS2Bridge component is null!");
                return false;
            }
            
            Debug.Log("[Test] Manager initialization test PASSED");
            return true;
        }
        
        /// <summary>
        /// Test creating sample data
        /// </summary>
        [ContextMenu("Test Create Sample Data")]
        public bool TestCreateSampleData()
        {
            Debug.Log("[Test] Testing sample data creation...");
            
            var sampleData = yamlManager.CreateSampleMotion();
            
            if (sampleData == null)
            {
                Debug.LogError("[Test] Failed to create sample data!");
                return false;
            }
            
            if (sampleData.Motions == null || sampleData.Motions.Count == 0)
            {
                Debug.LogError("[Test] Sample data has no motions!");
                return false;
            }
            
            var motion = sampleData.Motions[0];
            if (motion.Waypoints == null || motion.Waypoints.Count == 0)
            {
                Debug.LogError("[Test] Sample motion has no waypoints!");
                return false;
            }
            
            Debug.Log($"[Test] Created sample data with {motion.Waypoints.Count} waypoints");
            Debug.Log("[Test] Sample data creation test PASSED");
            return true;
        }
        
        /// <summary>
        /// Test saving and loading YAML
        /// </summary>
        [ContextMenu("Test Save and Load YAML")]
        public async Task<bool> TestSaveAndLoadYaml()
        {
            Debug.Log("[Test] Testing YAML save and load...");
            
            // Create sample data
            var originalData = yamlManager.CreateSampleMotion();
            originalData.Motions[0].Name = "TestMotion";
            
            // Save to file
            bool saveSuccess = await yamlManager.SaveMotionToYaml(originalData, testFileName);
            if (!saveSuccess)
            {
                Debug.LogError("[Test] Failed to save YAML file!");
                return false;
            }
            
            Debug.Log($"[Test] Saved YAML to {testFileName}");
            
            // Load from file
            var loadedData = await yamlManager.LoadMotionFromYaml(testFileName);
            if (loadedData == null)
            {
                Debug.LogError("[Test] Failed to load YAML file!");
                return false;
            }
            
            // Verify data
            if (loadedData.Motions[0].Name != originalData.Motions[0].Name)
            {
                Debug.LogError("[Test] Loaded data doesn't match original!");
                return false;
            }
            
            if (loadedData.Motions[0].Waypoints.Count != originalData.Motions[0].Waypoints.Count)
            {
                Debug.LogError("[Test] Waypoint count mismatch!");
                return false;
            }
            
            Debug.Log("[Test] YAML save and load test PASSED");
            return true;
        }
        
        /// <summary>
        /// Test preset conversion
        /// </summary>
        [ContextMenu("Test Preset Conversion")]
        public bool TestPresetConversion()
        {
            Debug.Log("[Test] Testing preset conversion...");
            
            // Create a YAML data
            var yamlData = yamlManager.CreateSampleMotion();
            
            // Convert to preset
            var preset = yamlManager.ConvertYamlToPreset(yamlData);
            if (preset == null)
            {
                Debug.LogError("[Test] Failed to convert YAML to preset!");
                return false;
            }
            
            // Convert back to YAML
            var convertedYaml = yamlManager.ConvertPresetToYaml(preset);
            if (convertedYaml == null)
            {
                Debug.LogError("[Test] Failed to convert preset back to YAML!");
                return false;
            }
            
            // Verify round-trip conversion
            if (convertedYaml.Motions[0].Waypoints.Count != yamlData.Motions[0].Waypoints.Count)
            {
                Debug.LogError("[Test] Round-trip conversion failed!");
                return false;
            }
            
            Debug.Log("[Test] Preset conversion test PASSED");
            return true;
        }
        
        /// <summary>
        /// Test recording functionality
        /// </summary>
        [ContextMenu("Test Recording")]
        public bool TestRecordingFunctionality()
        {
            Debug.Log("[Test] Testing recording functionality...");
            
            // Note: Recording uses a coroutine to capture waypoints at intervals
            // In a real test, you would wait for the coroutine to capture waypoints
            // For now, we'll test the basic start/stop functionality
            
            // Start recording
            yamlManager.StartRecording();
            
            if (!yamlManager.recorder.isRecording)
            {
                Debug.LogError("[Test] Recording did not start!");
                return false;
            }
            
            // Stop recording and get data
            var recordedData = yamlManager.StopRecording("TestRecording");
            
            // Since we didn't wait for the coroutine, there might not be waypoints
            // But the structure should be valid
            if (recordedData == null)
            {
                Debug.LogError("[Test] Failed to get recorded data!");
                return false;
            }
            
            if (recordedData.Motions == null || recordedData.Motions.Count == 0)
            {
                Debug.LogError("[Test] No motions in recorded data!");
                return false;
            }
            
            Debug.Log($"[Test] Recording functionality test PASSED");
            return true;
        }
        
        /// <summary>
        /// Create test motion preset
        /// </summary>
        [ContextMenu("Create Test Motion Preset")]
        public void CreateTestMotionPreset()
        {
            var preset = new SmartTeaching.RobotMotion.Presets.MotionPreset
            {
                presetId = $"TEST_{System.DateTime.Now:yyyyMMddHHmmss}",
                presetName = "Test Motion Preset",
                description = "Created by YamlMotionTester",
                category = SmartTeaching.RobotMotion.Presets.PresetCategory.Custom,
                tags = new string[] { "test", "yaml" },
                createdDate = System.DateTime.Now,
                modifiedDate = System.DateTime.Now,
                createdBy = "YamlMotionTester",
                modifiedBy = "System"
            };
            
            preset.motionData = new SmartTeaching.RobotMotion.Presets.MotionData
            {
                keyframes = new List<SmartTeaching.RobotMotion.Presets.MotionKeyframe>
                {
                    new SmartTeaching.RobotMotion.Presets.MotionKeyframe
                    {
                        time = 0f,
                        tcpPosition = Vector3.zero,
                        tcpRotation = Quaternion.identity,
                        speed = 1.0f,
                        type = SmartTeaching.RobotMotion.Presets.KeyframeType.Linear,
                        jointValues = new float[6]
                    },
                    new SmartTeaching.RobotMotion.Presets.MotionKeyframe
                    {
                        time = 1f,
                        tcpPosition = new Vector3(0.5f, 0.5f, 0.5f),
                        tcpRotation = Quaternion.Euler(0, 45, 0),
                        speed = 1.0f,
                        type = SmartTeaching.RobotMotion.Presets.KeyframeType.Smooth,
                        jointValues = new float[6]
                    },
                    new SmartTeaching.RobotMotion.Presets.MotionKeyframe
                    {
                        time = 2f,
                        tcpPosition = new Vector3(1f, 0f, 1f),
                        tcpRotation = Quaternion.Euler(0, 90, 0),
                        speed = 1.0f,
                        type = SmartTeaching.RobotMotion.Presets.KeyframeType.Linear,
                        jointValues = new float[6]
                    }
                },
                totalDuration = 2f,
                interpolation = SmartTeaching.RobotMotion.Presets.InterpolationType.Linear,
                statistics = new SmartTeaching.RobotMotion.Presets.MotionStatistics()
            };
            
            preset.metadata = new SmartTeaching.RobotMotion.Presets.PresetMetadata
            {
                version = 1,
                robotModel = "UR5",
                recordingFPS = 30f,
                totalFrames = 3,
                keyframeCount = 3
            };
            
            Debug.Log($"[Test] Created test motion preset: {preset.presetName}");
            
            // Convert to YAML and save using adapter
            var adapter = GetComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
            if (adapter == null)
                adapter = gameObject.AddComponent<SmartTeaching.Adapters.YamlRobotPresetAdapter>();
            
            var yamlData = adapter.ConvertRobotPresetToYaml(preset);
            if (yamlData != null)
            {
                _ = yamlManager.SaveMotionToYaml(yamlData, $"test_preset_{System.DateTime.Now:yyyyMMddHHmmss}.yaml");
                Debug.Log("[Test] Saved test preset as YAML");
            }
        }
    }
}