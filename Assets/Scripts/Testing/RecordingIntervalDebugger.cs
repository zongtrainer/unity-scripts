using UnityEngine;
using SmartTeaching.UI;
using SmartTeaching.Motion.Yaml.Recording;
using SmartTeaching.Motion.Yaml;
using System.Collections;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Debug tool to verify recording interval is properly synchronized between UI and recorders
    /// </summary>
    public class RecordingIntervalDebugger : MonoBehaviour
    {
        [Header("References")]
        public RecordingUI recordingUI;
        public GameObject robot;
        
        [Header("Debug Settings")]
        public bool verboseLogging = true;
        public float checkInterval = 1f;
        
        [Header("Current Status")]
        [SerializeField] private string currentRecorderType = "None";
        [SerializeField] private float currentInterval = 0f;
        [SerializeField] private float currentFPS = 0f;
        [SerializeField] private bool isRecording = false;
        [SerializeField] private int capturedFrames = 0;
        [SerializeField] private float recordingDuration = 0f;
        [SerializeField] private float actualCaptureRate = 0f;
        
        // Using MonoBehaviour because newer recorders don't inherit from MotionRecorder
        private MonoBehaviour activeRecorder;
        private Coroutine monitoringCoroutine;
        private float recordingStartTime;
        private int lastFrameCount;
        
        void Start()
        {
            // Find RecordingUI if not assigned
            if (recordingUI == null)
            {
                recordingUI = FindObjectOfType<RecordingUI>();
            }
            
            // Find robot if not assigned
            if (robot == null)
            {
                robot = GameObject.Find("rb10_1300e");
            }
            
            // Find active recorder
            FindActiveRecorder();
            
            // Start monitoring
            monitoringCoroutine = StartCoroutine(MonitorRecordingInterval());
        }
        
        void FindActiveRecorder()
        {
            if (robot == null) return;
            
            // Check for UltimateMotionRecorder first
            var ultimateRecorder = robot.GetComponent<UltimateMotionRecorder>();
            if (ultimateRecorder != null)
            {
                activeRecorder = ultimateRecorder;
                currentRecorderType = "UltimateMotionRecorder";
                Debug.Log($"[RecordingIntervalDebugger] Found {currentRecorderType}");
                return;
            }
            
            // Check for PrecisionMotionRecorder
            var precisionRecorder = robot.GetComponent<PrecisionMotionRecorder>();
            if (precisionRecorder != null)
            {
                activeRecorder = precisionRecorder;
                currentRecorderType = "PrecisionMotionRecorder";
                Debug.Log($"[RecordingIntervalDebugger] Found {currentRecorderType}");
                return;
            }
            
            // Check for ImprovedMotionRecorder
            var improvedRecorder = robot.GetComponent<ImprovedMotionRecorder>();
            if (improvedRecorder != null)
            {
                activeRecorder = improvedRecorder;
                currentRecorderType = "ImprovedMotionRecorder";
                Debug.Log($"[RecordingIntervalDebugger] Found {currentRecorderType}");
                return;
            }
            
            // Check for base MotionRecorder
            var baseRecorder = robot.GetComponent<SmartTeaching.Motion.Yaml.MotionRecorder>();
            if (baseRecorder != null)
            {
                activeRecorder = baseRecorder;
                currentRecorderType = "MotionRecorder";
                Debug.Log($"[RecordingIntervalDebugger] Found {currentRecorderType}");
                return;
            }
            
            Debug.LogWarning("[RecordingIntervalDebugger] No motion recorder found!");
        }
        
        IEnumerator MonitorRecordingInterval()
        {
            while (true)
            {
                UpdateStatus();
                
                if (verboseLogging && isRecording)
                {
                    LogCurrentStatus();
                }
                
                yield return new WaitForSeconds(checkInterval);
            }
        }
        
        void UpdateStatus()
        {
            if (activeRecorder == null)
            {
                FindActiveRecorder();
                if (activeRecorder == null) return;
            }
            
            // Get current interval based on recorder type
            if (activeRecorder is UltimateMotionRecorder ultimate)
            {
                currentInterval = ultimate.recordingInterval;
                isRecording = ultimate.isRecording;
                capturedFrames = ultimate.recordedWaypointCount;
            }
            else if (activeRecorder is PrecisionMotionRecorder precision)
            {
                currentInterval = precision.recordingInterval;
                isRecording = precision.isRecording;
                capturedFrames = precision.recordedWaypointCount;
            }
            else if (activeRecorder is ImprovedMotionRecorder improved)
            {
                currentInterval = improved.recordingInterval;
                isRecording = improved.isRecording;
                capturedFrames = improved.recordedWaypointCount;
            }
            else if (activeRecorder is SmartTeaching.Motion.Yaml.MotionRecorder baseMotion)
            {
                currentInterval = baseMotion.recordingInterval;
                isRecording = baseMotion.isRecording;
                capturedFrames = baseMotion.recordedWaypointCount;
            }
            
            // Calculate FPS from interval
            currentFPS = currentInterval > 0 ? 1f / currentInterval : 0f;
            
            // Track recording statistics
            if (isRecording)
            {
                if (recordingStartTime == 0)
                {
                    recordingStartTime = Time.time;
                    lastFrameCount = capturedFrames;
                }
                
                recordingDuration = Time.time - recordingStartTime;
                
                if (recordingDuration > 0)
                {
                    actualCaptureRate = capturedFrames / recordingDuration;
                }
            }
            else
            {
                if (recordingStartTime > 0)
                {
                    // Recording just stopped, log final statistics
                    LogRecordingStatistics();
                }
                
                recordingStartTime = 0;
                recordingDuration = 0;
                actualCaptureRate = 0;
            }
        }
        
        void LogCurrentStatus()
        {
            Debug.Log($"[RecordingIntervalDebugger] Status Update:\n" +
                     $"  Recorder: {currentRecorderType}\n" +
                     $"  Set Interval: {currentInterval:F3}s (Expected: {currentFPS:F2} FPS)\n" +
                     $"  Recording: {isRecording}\n" +
                     $"  Captured Frames: {capturedFrames}\n" +
                     $"  Duration: {recordingDuration:F2}s\n" +
                     $"  Actual Rate: {actualCaptureRate:F2} captures/sec");
        }
        
        void LogRecordingStatistics()
        {
            float expectedFrames = recordingDuration / currentInterval;
            float captureAccuracy = (capturedFrames / expectedFrames) * 100f;
            
            Debug.Log($"[RecordingIntervalDebugger] Recording Complete!\n" +
                     $"  Total Duration: {recordingDuration:F2}s\n" +
                     $"  Set Interval: {currentInterval:F3}s\n" +
                     $"  Expected Frames: {expectedFrames:F0}\n" +
                     $"  Actual Frames: {capturedFrames}\n" +
                     $"  Capture Accuracy: {captureAccuracy:F1}%\n" +
                     $"  Average Rate: {actualCaptureRate:F2} captures/sec");
            
            if (Mathf.Abs(captureAccuracy - 100f) > 10f)
            {
                Debug.LogWarning($"[RecordingIntervalDebugger] WARNING: Capture rate is {captureAccuracy:F1}% of expected!");
            }
        }
        
        [ContextMenu("Test Recording Interval")]
        public void TestRecordingInterval()
        {
            StartCoroutine(TestRecordingIntervalCoroutine());
        }
        
        IEnumerator TestRecordingIntervalCoroutine()
        {
            if (activeRecorder == null)
            {
                Debug.LogError("[RecordingIntervalDebugger] No active recorder found!");
                yield break;
            }
            
            Debug.Log("[RecordingIntervalDebugger] Starting 3-second recording test...");
            
            // Set interval to 0.3s (should give us 10 frames in 3 seconds)
            float testInterval = 0.3f;
            
            if (activeRecorder is UltimateMotionRecorder ultimate)
            {
                ultimate.recordingInterval = testInterval;
            }
            else if (activeRecorder is PrecisionMotionRecorder precision)
            {
                precision.recordingInterval = testInterval;
            }
            else if (activeRecorder is ImprovedMotionRecorder improved)
            {
                improved.recordingInterval = testInterval;
            }
            else if (activeRecorder is SmartTeaching.Motion.Yaml.MotionRecorder baseMotion)
            {
                baseMotion.recordingInterval = testInterval;
            }
            
            Debug.Log($"[RecordingIntervalDebugger] Interval set to {testInterval}s");
            
            // Clear and start recording based on type
            int frames = 0;
            
            if (activeRecorder is UltimateMotionRecorder ultimateTest)
            {
                // UltimateMotionRecorder clears waypoints automatically when starting
                ultimateTest.StartRecording();
                yield return new WaitForSeconds(3f);
                ultimateTest.StopRecording();
                frames = ultimateTest.recordedWaypointCount;
            }
            else if (activeRecorder is PrecisionMotionRecorder precisionTest)
            {
                // PrecisionMotionRecorder clears waypoints automatically when starting
                precisionTest.StartRecording();
                yield return new WaitForSeconds(3f);
                precisionTest.StopRecording();
                frames = precisionTest.recordedWaypointCount;
            }
            else if (activeRecorder is ImprovedMotionRecorder improvedTest)
            {
                // ImprovedMotionRecorder clears waypoints automatically when starting
                improvedTest.StartRecording();
                yield return new WaitForSeconds(3f);
                improvedTest.StopRecording();
                frames = improvedTest.recordedWaypointCount;
            }
            else if (activeRecorder is SmartTeaching.Motion.Yaml.MotionRecorder motionTest)
            {
                // MotionRecorder doesn't have ClearRecording, so just start fresh
                motionTest.StartRecording();
                yield return new WaitForSeconds(3f);
                motionTest.StopRecording();
                frames = motionTest.recordedWaypointCount;
            }
            
            // Log results
            int expectedFrames = (int)(3f / testInterval);
            
            Debug.Log($"[RecordingIntervalDebugger] Test Complete!\n" +
                     $"  Expected: {expectedFrames} frames\n" +
                     $"  Actual: {frames} frames\n" +
                     $"  Result: {(frames == expectedFrames ? "PASS ✓" : "FAIL ✗")}");
            
            if (frames != expectedFrames)
            {
                Debug.LogError($"[RecordingIntervalDebugger] Recording interval not working correctly! " +
                              $"Got {frames} frames instead of {expectedFrames}");
            }
        }
        
        [ContextMenu("Force Sync Interval from UI")]
        public void ForceSyncIntervalFromUI()
        {
            if (recordingUI == null)
            {
                Debug.LogError("[RecordingIntervalDebugger] RecordingUI not found!");
                return;
            }
            
            // Use reflection to get the slider value and trigger sync
            var sliderField = recordingUI.GetType().GetField("recordingRateSlider", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (sliderField != null)
            {
                var slider = sliderField.GetValue(recordingUI) as UnityEngine.UI.Slider;
                if (slider != null)
                {
                    float fps = slider.value;
                    float interval = 1f / fps;
                    
                    // Manually set the interval on the active recorder
                    if (activeRecorder != null)
                    {
                        if (activeRecorder is UltimateMotionRecorder ultimate)
                        {
                            ultimate.recordingInterval = interval;
                        }
                        else if (activeRecorder is PrecisionMotionRecorder precision)
                        {
                            precision.recordingInterval = interval;
                        }
                        else if (activeRecorder is ImprovedMotionRecorder improved)
                        {
                            improved.recordingInterval = interval;
                        }
                        else if (activeRecorder is SmartTeaching.Motion.Yaml.MotionRecorder baseMotion)
                        {
                            baseMotion.recordingInterval = interval;
                        }
                        
                        Debug.Log($"[RecordingIntervalDebugger] Forced sync: {fps:F2} FPS = {interval:F3}s interval");
                    }
                }
            }
        }
    }
}