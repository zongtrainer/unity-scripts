using System;
using System.Threading.Tasks;
using UnityEngine;
using SmartTeaching.UI;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.RobotMotion;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Comprehensive debugger for tracking YAML recording and saving issues
    /// </summary>
    public class RecordingDebugger : MonoBehaviour
    {
        private RecordingUI recordingUI;
        private YamlMotionManager yamlManager;
        private MotionRecordingManager motionManager;
        private SmartTeaching.Motion.Yaml.MotionRecorder yamlRecorder;
        
        void Start()
        {
            Debug.Log("===== Recording Debugger Started =====");
            
            // Find all components
            FindComponents();
            
            // Hook into events
            SubscribeToEvents();
            
            // Check component states
            CheckComponentStates();
        }
        
        void FindComponents()
        {
            Debug.Log("[DEBUGGER] Finding components...");
            
            // Find RecordingUI
            var recordingUIGO = GameObject.Find("RecordingUI");
            if (recordingUIGO != null)
            {
                recordingUI = recordingUIGO.GetComponent<RecordingUI>();
                Debug.Log($"[DEBUGGER] RecordingUI found: {recordingUI != null}");
            }
            else
            {
                Debug.LogError("[DEBUGGER] RecordingUI GameObject not found!");
            }
            
            // Find YamlMotionManager
            yamlManager = YamlMotionManager.Instance;
            Debug.Log($"[DEBUGGER] YamlMotionManager found: {yamlManager != null}");
            
            // Find MotionRecordingManager
            motionManager = MotionRecordingManager.Instance;
            Debug.Log($"[DEBUGGER] MotionRecordingManager found: {motionManager != null}");
            
            // Find YamlMotionRecorder
            var yamlRecorderGO = GameObject.Find("YamlMotionRecorder");
            if (yamlRecorderGO != null)
            {
                yamlRecorder = yamlRecorderGO.GetComponent<SmartTeaching.Motion.Yaml.MotionRecorder>();
                Debug.Log($"[DEBUGGER] YamlMotionRecorder found: {yamlRecorder != null}");
            }
            else
            {
                Debug.LogWarning("[DEBUGGER] YamlMotionRecorder GameObject not found - checking YamlMotionManager");
                if (yamlManager != null && yamlManager.recorder != null)
                {
                    yamlRecorder = yamlManager.recorder;
                    Debug.Log($"[DEBUGGER] YamlMotionRecorder found via YamlMotionManager: {yamlRecorder != null}");
                }
            }
        }
        
        void SubscribeToEvents()
        {
            Debug.Log("[DEBUGGER] Subscribing to events...");
            
            if (motionManager != null)
            {
                motionManager.OnRecordingStarted += OnRecordingStartedDebug;
                motionManager.OnRecordingStopped += OnRecordingStoppedDebug;
                motionManager.OnFrameRecorded += OnFrameRecordedDebug;
                Debug.Log("[DEBUGGER] Subscribed to MotionRecordingManager events");
            }
            
            // Subscribe to YamlMotionSerializer events
            YamlMotionSerializer.OnSerializationSuccess += OnYamlSerializationSuccess;
            YamlMotionSerializer.OnSerializationError += OnYamlSerializationError;
            Debug.Log("[DEBUGGER] Subscribed to YamlMotionSerializer events");
        }
        
        void CheckComponentStates()
        {
            Debug.Log("===== Component State Check =====");
            
            // Check RecordingUI state
            if (recordingUI != null)
            {
                var autoSaveToggle = recordingUI.autoSaveYamlToggle;
                if (autoSaveToggle != null)
                {
                    Debug.Log($"[DEBUGGER] Auto-save YAML toggle: {autoSaveToggle.isOn}");
                }
                else
                {
                    Debug.LogError("[DEBUGGER] autoSaveYamlToggle is null!");
                }
                
                var fileNameInput = recordingUI.yamlFileNameInput;
                if (fileNameInput != null)
                {
                    Debug.Log($"[DEBUGGER] YAML filename input text: '{fileNameInput.text}'");
                }
                else
                {
                    Debug.LogError("[DEBUGGER] yamlFileNameInput is null!");
                }
            }
            
            // Check YamlMotionManager components
            if (yamlManager != null)
            {
                Debug.Log($"[DEBUGGER] YamlManager.recorder: {yamlManager.recorder != null}");
                Debug.Log($"[DEBUGGER] YamlManager.serializer: {yamlManager.serializer != null}");
                Debug.Log($"[DEBUGGER] YamlManager.adapter: {yamlManager.adapter != null}");
                Debug.Log($"[DEBUGGER] YamlManager.ros2Bridge: {yamlManager.ros2Bridge != null}");
            }
            
            // Check YamlMotionRecorder state
            if (yamlRecorder != null)
            {
                Debug.Log($"[DEBUGGER] YamlRecorder.tcpTransform: {yamlRecorder.tcpTransform != null}");
                Debug.Log($"[DEBUGGER] YamlRecorder.isRecording: {yamlRecorder.isRecording}");
                Debug.Log($"[DEBUGGER] YamlRecorder.recordedWaypointCount: {yamlRecorder.recordedWaypointCount}");
            }
            
            Debug.Log("===== End Component State Check =====");
        }
        
        void OnRecordingStartedDebug(MotionRecordingManager.RecordingSession session)
        {
            Debug.Log($"[DEBUGGER] Recording Started - Session ID: {session.sessionId}");
            
            // Reset frame counter
            frameCounter = 0;
            
            // Check if YAML recorder also started
            if (yamlRecorder != null)
            {
                Debug.Log($"[DEBUGGER] YamlRecorder.isRecording after start: {yamlRecorder.isRecording}");
            }
        }
        
        async void OnRecordingStoppedDebug(MotionRecordingManager.RecordingSession session)
        {
            Debug.Log($"[DEBUGGER] Recording Stopped - Duration: {session.duration:F2}s, Frames: {session.frames.Count}");
            
            // Check auto-save state
            if (recordingUI != null && recordingUI.autoSaveYamlToggle != null)
            {
                Debug.Log($"[DEBUGGER] Auto-save YAML enabled: {recordingUI.autoSaveYamlToggle.isOn}");
                
                if (recordingUI.autoSaveYamlToggle.isOn)
                {
                    Debug.Log("[DEBUGGER] Auto-save is ON - YAML should be saved now");
                    
                    // Wait a bit to see if save happens
                    await Task.Delay(1000);
                    
                    // Check if files were created
                    CheckSavedFiles();
                }
                else
                {
                    Debug.Log("[DEBUGGER] Auto-save is OFF - YAML will not be saved automatically");
                }
            }
            
            // Check YAML recorder state
            if (yamlRecorder != null)
            {
                Debug.Log($"[DEBUGGER] YamlRecorder waypoints recorded: {yamlRecorder.recordedWaypointCount}");
            }
        }
        
        private int frameCounter = 0;
        
        void OnFrameRecordedDebug(MotionRecordingManager.RecordingFrame frame)
        {
            frameCounter++;
            // Log only every 10th frame to avoid spam
            if (frameCounter % 10 == 0)
            {
                Debug.Log($"[DEBUGGER] Frame {frameCounter} recorded at time {frame.timestamp:F2}");
            }
        }
        
        void OnYamlSerializationSuccess(string message)
        {
            Debug.Log($"[DEBUGGER] ✅ YAML Serialization SUCCESS: {message}");
        }
        
        void OnYamlSerializationError(string error)
        {
            Debug.LogError($"[DEBUGGER] ❌ YAML Serialization ERROR: {error}");
        }
        
        void CheckSavedFiles()
        {
            Debug.Log("[DEBUGGER] Checking for saved YAML files...");
            
            if (yamlManager != null)
            {
                var files = yamlManager.GetAvailableYamlFiles();
                Debug.Log($"[DEBUGGER] Found {files.Length} YAML files:");
                foreach (var file in files)
                {
                    Debug.Log($"  - {file}");
                }
            }
            
            // Check specific folders
            string assetsPath = Application.dataPath;
            string yamlPath = System.IO.Path.Combine(assetsPath, "yamlmotion");
            
            if (System.IO.Directory.Exists(yamlPath))
            {
                Debug.Log($"[DEBUGGER] Checking {yamlPath}:");
                
                string[] folders = { "recorded", "edited", "exported" };
                foreach (var folder in folders)
                {
                    string folderPath = System.IO.Path.Combine(yamlPath, folder);
                    if (System.IO.Directory.Exists(folderPath))
                    {
                        var files = System.IO.Directory.GetFiles(folderPath, "*.yaml");
                        Debug.Log($"  {folder}/: {files.Length} files");
                        if (files.Length > 0)
                        {
                            foreach (var file in files)
                            {
                                var info = new System.IO.FileInfo(file);
                                Debug.Log($"    - {info.Name} ({info.Length} bytes, {info.LastWriteTime})");
                            }
                        }
                    }
                }
            }
        }
        
        void OnDestroy()
        {
            // Unsubscribe from events
            if (motionManager != null)
            {
                motionManager.OnRecordingStarted -= OnRecordingStartedDebug;
                motionManager.OnRecordingStopped -= OnRecordingStoppedDebug;
                motionManager.OnFrameRecorded -= OnFrameRecordedDebug;
            }
            
            YamlMotionSerializer.OnSerializationSuccess -= OnYamlSerializationSuccess;
            YamlMotionSerializer.OnSerializationError -= OnYamlSerializationError;
        }
        
        // Manual test method
        [ContextMenu("Manual Save Test")]
        public async void ManualSaveTest()
        {
            Debug.Log("[DEBUGGER] Starting manual save test...");
            
            if (yamlManager != null)
            {
                var testData = YamlMotionSerializer.CreateSampleData();
                string testFileName = $"manual_test_{DateTime.Now:HHmmss}";
                
                bool success = await yamlManager.SaveMotionToYaml(testData, testFileName, SaveContext.Recorded);
                
                if (success)
                {
                    Debug.Log($"[DEBUGGER] ✅ Manual save test SUCCESSFUL: {testFileName}.yaml");
                }
                else
                {
                    Debug.LogError($"[DEBUGGER] ❌ Manual save test FAILED");
                }
            }
        }
    }
}