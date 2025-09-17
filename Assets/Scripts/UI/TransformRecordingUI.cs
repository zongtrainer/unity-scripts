using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SmartTeaching.Motion.Yaml.Recording;
using System.IO;

namespace SmartTeaching.UI
{
    /// <summary>
    /// Transform 기반 레코딩을 위한 간단한 UI
    /// ArticulationBody가 작동하지 않을 때 사용
    /// </summary>
    public class TransformRecordingUI : MonoBehaviour
    {
        [Header("UI Elements")]
        public Button startButton;
        public Button stopButton;
        public Button testButton;
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI angleDisplayText;
        
        [Header("Recorder")]
        public TransformMotionRecorder recorder;
        
        [Header("Settings")]
        public bool autoCreateRecorder = true;
        public float displayUpdateInterval = 0.1f;
        [Tooltip("Override the recorder's interval (0 = use recorder's default)")]
        public float recordingIntervalOverride = 0.2f;
        
        [Header("Target Transform Settings")]
        [Tooltip("Target transform to control link4,5,6")]
        public Transform targetTransform;
        [Tooltip("Enable target transform control for end effector")]
        public bool enableTargetControl = false;
        
        private float lastDisplayUpdate;
        
        void Start()
        {
            // Find or create recorder
            if (recorder == null)
            {
                recorder = FindObjectOfType<TransformMotionRecorder>();
                
                if (recorder == null && autoCreateRecorder)
                {
                    GameObject robot = GameObject.Find("rb10_1300e");
                    if (robot != null)
                    {
                        recorder = robot.AddComponent<TransformMotionRecorder>();
                        Debug.Log("[TransformRecordingUI] Created TransformMotionRecorder on robot");
                    }
                }
            }
            
            // Apply recording interval override if set
            if (recorder != null && recordingIntervalOverride > 0)
            {
                recorder.recordingInterval = recordingIntervalOverride;
                Debug.Log($"[TransformRecordingUI] Set recording interval to {recordingIntervalOverride}s");
            }
            
            // Configure target transform if available
            ConfigureTargetTransform();
            
            // Setup UI
            if (startButton != null)
            {
                startButton.onClick.AddListener(StartRecording);
            }
            
            if (stopButton != null)
            {
                stopButton.onClick.AddListener(StopRecording);
                stopButton.interactable = false;
            }
            
            if (testButton != null)
            {
                testButton.onClick.AddListener(TestCurrentAngles);
            }
            
            UpdateStatus("Ready");
        }
        
        void Update()
        {
            // Update angle display
            if (Time.time - lastDisplayUpdate > displayUpdateInterval)
            {
                UpdateAngleDisplay();
                lastDisplayUpdate = Time.time;
            }
        }
        
        void StartRecording()
        {
            if (recorder == null)
            {
                UpdateStatus("ERROR: No recorder found!");
                return;
            }
            
            // Apply recording interval override before starting
            if (recordingIntervalOverride > 0)
            {
                recorder.recordingInterval = recordingIntervalOverride;
                Debug.Log($"[TransformRecordingUI] Recording interval set to {recordingIntervalOverride}s");
            }
            
            recorder.StartRecording();
            
            if (startButton != null) startButton.interactable = false;
            if (stopButton != null) stopButton.interactable = true;
            
            UpdateStatus($"Recording... (interval: {recorder.recordingInterval}s)");
        }
        
        void StopRecording()
        {
            if (recorder == null) return;
            
            recorder.StopRecording();
            
            if (startButton != null) startButton.interactable = true;
            if (stopButton != null) stopButton.interactable = false;
            
            UpdateStatus($"Stopped - {recorder.recordedWaypointCount} waypoints");
            
            // Auto-save
            SaveRecording();
        }
        
        void TestCurrentAngles()
        {
            if (recorder == null)
            {
                UpdateStatus("ERROR: No recorder found!");
                return;
            }
            
            recorder.TestCaptureCurrentAngles();
            UpdateStatus("Test complete - check console");
        }
        
        void UpdateAngleDisplay()
        {
            if (recorder == null || angleDisplayText == null) return;
            
            float[] angles = recorder.GetCurrentJointAngles();
            
            string display = "Joint Angles (Transform):\n";
            for (int i = 0; i < 6; i++)
            {
                display += $"J{i+1}: {angles[i]:F1}°  ";
                if (i == 2) display += "\n"; // Line break after J3
            }
            
            angleDisplayText.text = display;
        }
        
        void UpdateStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = $"Status: {message}";
            }
            
            Debug.Log($"[TransformRecordingUI] {message}");
        }
        
        async void SaveRecording()
        {
            if (recorder == null || recorder.recordedWaypointCount == 0) return;
            
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"motion_{timestamp}";
            
            bool success = await recorder.SaveRecordingAsYaml(fileName);
            
            if (success)
            {
                UpdateStatus($"Saved: {fileName}.yaml");
            }
            else
            {
                UpdateStatus("Save failed!");
            }
        }
        
        /// <summary>
        /// Configure target transform settings
        /// </summary>
        void ConfigureTargetTransform()
        {
            if (recorder == null) return;
            
            // Auto-find target transform if not set
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log("[TransformRecordingUI] Found TargetTransform object");
                }
            }
            
            // Apply settings to recorder
            if (targetTransform != null)
            {
                recorder.targetTransform = targetTransform;
                recorder.useTargetTransformForEndEffector = enableTargetControl;
                Debug.Log($"[TransformRecordingUI] Target control configured: {(enableTargetControl ? "Enabled" : "Disabled")}");
            }
        }
        
        /// <summary>
        /// Runtime method to toggle target transform control
        /// </summary>
        [ContextMenu("Toggle Target Transform Control")]
        public void ToggleTargetControl()
        {
            if (recorder != null)
            {
                enableTargetControl = !enableTargetControl;
                recorder.useTargetTransformForEndEffector = enableTargetControl;
                Debug.Log($"[TransformRecordingUI] Target control: {(enableTargetControl ? "Enabled" : "Disabled")}");
                UpdateStatus($"Target Control: {(enableTargetControl ? "ON" : "OFF")}");
            }
        }
        
        /// <summary>
        /// Runtime method to change recording interval
        /// </summary>
        [ContextMenu("Set Recording Interval to 0.2")]
        public void SetRecordingIntervalTo02()
        {
            if (recorder != null)
            {
                recorder.recordingInterval = 0.2f;
                recordingIntervalOverride = 0.2f;
                Debug.Log($"[TransformRecordingUI] Recording interval changed to 0.2s");
                UpdateStatus("Recording interval: 0.2s");
            }
        }
    }
}