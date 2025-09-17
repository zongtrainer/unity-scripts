using UnityEngine;
using System.Collections;
using System.Threading.Tasks;
using SmartTeaching.Motion.Yaml;

/// <summary>
/// Comprehensive test manager for RobustMotionRecorder
/// Tests cache initialization, recording, and save functionality
/// </summary>
[RequireComponent(typeof(RobustMotionRecorder))]
public class RecordingTestManager : MonoBehaviour
{
    private RobustMotionRecorder recorder;
    
    [Header("Test Settings")]
    [SerializeField] private bool autoStartTest = false;
    [SerializeField] private float recordDuration = 5f;
    [SerializeField] private bool autoSaveAfterRecord = true;
    
    [Header("Test Status")]
    [SerializeField] private string testPhase = "Idle";
    [SerializeField] private bool cacheInitialized = false;
    [SerializeField] private bool recordingStarted = false;
    [SerializeField] private bool recordingStopped = false;
    [SerializeField] private bool savingInProgress = false;
    [SerializeField] private bool saveSuccessful = false;
    
    [Header("Test Results")]
    [SerializeField] private int totalWaypoints = 0;
    [SerializeField] private int zeroWaypoints = 0;
    [SerializeField] private string savedFileName = "";
    
    void Start()
    {
        recorder = GetComponent<RobustMotionRecorder>();
        
        if (recorder == null)
        {
            Debug.LogError("[TestManager] RobustMotionRecorder not found!");
            enabled = false;
            return;
        }
        
        if (autoStartTest)
        {
            StartCoroutine(RunCompleteTest());
        }
    }
    
    [ContextMenu("Run Complete Test")]
    public void StartCompleteTest()
    {
        StartCoroutine(RunCompleteTest());
    }
    
    private IEnumerator RunCompleteTest()
    {
        Debug.Log("=== RECORDING TEST STARTED ===");
        testPhase = "Initializing";
        
        // Phase 1: Initialize cache
        Debug.Log("[TestManager] Phase 1: Initializing cache...");
        recorder.ForceInitializeCache();
        yield return new WaitForSeconds(0.5f);
        
        // Verify cache status (using reflection)
        CheckCacheStatus();
        
        if (!cacheInitialized)
        {
            Debug.LogError("[TestManager] Cache initialization failed!");
            testPhase = "Failed - Cache Init";
            yield break;
        }
        
        // Phase 2: Start recording
        Debug.Log("[TestManager] Phase 2: Starting recording...");
        testPhase = "Recording";
        recorder.StartRecording();
        yield return new WaitForSeconds(0.5f);
        
        recordingStarted = recorder.isRecording;
        if (!recordingStarted)
        {
            Debug.LogError("[TestManager] Recording failed to start!");
            testPhase = "Failed - Recording Start";
            yield break;
        }
        
        // Phase 3: Record for duration
        Debug.Log($"[TestManager] Phase 3: Recording for {recordDuration} seconds...");
        yield return new WaitForSeconds(recordDuration);
        
        // Phase 4: Stop recording
        Debug.Log("[TestManager] Phase 4: Stopping recording...");
        recorder.StopRecording();
        yield return new WaitForSeconds(0.5f);
        
        recordingStopped = !recorder.isRecording;
        totalWaypoints = recorder.recordedWaypointCount;
        
        if (!recordingStopped)
        {
            Debug.LogError("[TestManager] Recording failed to stop!");
            testPhase = "Failed - Recording Stop";
            yield break;
        }
        
        Debug.Log($"[TestManager] Recorded {totalWaypoints} waypoints");
        
        // Phase 5: Check for zero waypoints
        CheckForZeroWaypoints();
        
        if (zeroWaypoints > 0)
        {
            Debug.LogWarning($"[TestManager] WARNING: Found {zeroWaypoints} zero waypoints!");
        }
        
        // Phase 6: Save recording
        if (autoSaveAfterRecord)
        {
            Debug.Log("[TestManager] Phase 5: Saving recording...");
            testPhase = "Saving";
            savingInProgress = true;
            
            string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
            savedFileName = $"test_motion_{timestamp}.yaml";
            
            // Start async save operation
            var saveTask = SaveRecordingAsync(savedFileName);
            
            // Wait for save to complete
            while (!saveTask.IsCompleted)
            {
                yield return null;
            }
            
            savingInProgress = false;
            saveSuccessful = saveTask.Result;
            
            if (saveSuccessful)
            {
                Debug.Log($"[TestManager] Successfully saved to {savedFileName}");
                testPhase = "Complete - Success";
            }
            else
            {
                Debug.LogError("[TestManager] Failed to save recording!");
                testPhase = "Failed - Save";
            }
        }
        else
        {
            testPhase = "Complete - Not Saved";
        }
        
        // Final report
        PrintTestReport();
        
        Debug.Log("=== RECORDING TEST COMPLETE ===");
    }
    
    private void CheckCacheStatus()
    {
        try
        {
            var validField = typeof(RobustMotionRecorder).GetField("hasValidCache", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (validField != null)
            {
                var valid = validField.GetValue(recorder) as bool[];
                if (valid != null)
                {
                    int validCount = 0;
                    for (int i = 0; i < valid.Length && i < 6; i++)
                    {
                        if (valid[i]) validCount++;
                    }
                    
                    cacheInitialized = validCount >= 4;
                    Debug.Log($"[TestManager] Cache status: {validCount}/6 joints valid");
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[TestManager] Failed to check cache status: {e.Message}");
        }
    }
    
    private void CheckForZeroWaypoints()
    {
        try
        {
            var waypointsField = typeof(MotionRecorder).GetField("recordedWaypoints", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (waypointsField != null)
            {
                var waypoints = waypointsField.GetValue(recorder) as System.Collections.Generic.List<Waypoint>;
                if (waypoints != null)
                {
                    zeroWaypoints = 0;
                    foreach (var wp in waypoints)
                    {
                        if (wp.Type == "joint" && wp.JointAngles != null)
                        {
                            int zeroCount = 0;
                            foreach (var angle in wp.JointAngles)
                            {
                                if (System.Math.Abs(angle) < 0.001f)
                                    zeroCount++;
                            }
                            
                            if (zeroCount == 6)
                            {
                                zeroWaypoints++;
                                Debug.LogError($"[TestManager] Zero waypoint found at ID {wp.Id}!");
                            }
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[TestManager] Failed to check waypoints: {e.Message}");
        }
    }
    
    /// <summary>
    /// Async wrapper for saving recording
    /// </summary>
    private async Task<bool> SaveRecordingAsync(string fileName)
    {
        try
        {
            return await recorder.SaveRecordingAsYaml(fileName);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[TestManager] Save failed with exception: {e.Message}");
            return false;
        }
    }
    
    private void PrintTestReport()
    {
        Debug.Log("========== TEST REPORT ==========");
        Debug.Log($"Phase: {testPhase}");
        Debug.Log($"Cache Initialized: {cacheInitialized}");
        Debug.Log($"Recording Started: {recordingStarted}");
        Debug.Log($"Recording Stopped: {recordingStopped}");
        Debug.Log($"Total Waypoints: {totalWaypoints}");
        Debug.Log($"Zero Waypoints: {zeroWaypoints}");
        Debug.Log($"Save Successful: {saveSuccessful}");
        if (saveSuccessful)
            Debug.Log($"Saved File: {savedFileName}");
        Debug.Log("=================================");
    }
    
    [ContextMenu("Force Cache Init")]
    public void ForceInitCache()
    {
        if (recorder != null)
        {
            recorder.ForceInitializeCache();
            CheckCacheStatus();
        }
    }
    
    [ContextMenu("Print Current Status")]
    public void PrintStatus()
    {
        PrintTestReport();
    }
}