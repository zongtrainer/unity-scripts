using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SmartTeaching.Motion.Yaml;

/// <summary>
/// Real-time monitor for zero waypoint prevention in RobustMotionRecorder
/// Shows cache status and recording quality in Inspector
/// </summary>
[RequireComponent(typeof(RobustMotionRecorder))]
public class ZeroWaypointMonitor : MonoBehaviour
{
    private RobustMotionRecorder recorder;
    
    [Header("Cache Status")]
    [SerializeField] private bool cacheInitialized = false;
    [SerializeField] private int validCacheCount = 0;
    [SerializeField] private float[] currentCacheValues = new float[6];
    [SerializeField] private float[] cacheConfidence = new float[6];
    
    [Header("Recording Quality")]
    [SerializeField] private int totalWaypoints = 0;
    [SerializeField] private int zeroWaypoints = 0;
    [SerializeField] private int validWaypoints = 0;
    [SerializeField] private int skippedWaypoints = 0;
    
    [Header("Real-time Status")]
    [SerializeField] private float[] lastReadAngles = new float[6];
    [SerializeField] private int lastZeroCount = 0;
    [SerializeField] private string recordingStatus = "Idle";
    
    [Header("Monitor Settings")]
    [SerializeField] private float updateInterval = 0.1f;
    [SerializeField] private bool autoStart = true;
    [SerializeField] private bool verboseLogging = false;
    
    private float nextUpdateTime = 0f;
    private List<int> zeroWaypointIds = new List<int>();
    
    void Start()
    {
        recorder = GetComponent<RobustMotionRecorder>();
        if (recorder == null)
        {
            Debug.LogError("[ZeroMonitor] RobustMotionRecorder not found!");
            enabled = false;
            return;
        }
        
        if (autoStart)
        {
            StartCoroutine(MonitoringLoop());
        }
    }
    
    void Update()
    {
        if (Time.time >= nextUpdateTime)
        {
            UpdateMonitorStatus();
            nextUpdateTime = Time.time + updateInterval;
        }
    }
    
    private void UpdateMonitorStatus()
    {
        if (recorder == null) return;
        
        // Update recording status
        recordingStatus = recorder.isRecording ? "RECORDING" : "IDLE";
        
        // Update cache status via reflection
        UpdateCacheStatus();
        
        // Update waypoint statistics
        UpdateWaypointStats();
    }
    
    private void UpdateCacheStatus()
    {
        try
        {
            var cacheField = typeof(RobustMotionRecorder).GetField("cachedAngles", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var validField = typeof(RobustMotionRecorder).GetField("hasValidCache", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var confidenceField = typeof(RobustMotionRecorder).GetField("cacheConfidence", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (cacheField != null && validField != null)
            {
                var cache = cacheField.GetValue(recorder) as float[];
                var valid = validField.GetValue(recorder) as bool[];
                var confidence = confidenceField?.GetValue(recorder) as float[];
                
                if (cache != null && valid != null)
                {
                    validCacheCount = 0;
                    for (int i = 0; i < 6; i++)
                    {
                        currentCacheValues[i] = cache[i];
                        if (valid[i] && Mathf.Abs(cache[i]) > 0.001f)
                        {
                            validCacheCount++;
                        }
                        
                        if (confidence != null && i < confidence.Length)
                        {
                            cacheConfidence[i] = confidence[i];
                        }
                    }
                    
                    cacheInitialized = validCacheCount >= 4;
                }
            }
        }
        catch (System.Exception e)
        {
            if (verboseLogging)
                Debug.LogError($"[ZeroMonitor] Cache status update failed: {e.Message}");
        }
    }
    
    private void UpdateWaypointStats()
    {
        try
        {
            var waypointsField = typeof(MotionRecorder).GetField("recordedWaypoints", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (waypointsField != null)
            {
                var waypoints = waypointsField.GetValue(recorder) as List<Waypoint>;
                if (waypoints != null)
                {
                    totalWaypoints = waypoints.Count;
                    zeroWaypoints = 0;
                    validWaypoints = 0;
                    zeroWaypointIds.Clear();
                    
                    foreach (var wp in waypoints)
                    {
                        if (wp.Type == "joint" && wp.JointAngles != null)
                        {
                            int zeroCount = wp.JointAngles.Count(a => Mathf.Abs(a) < 0.001f);
                            
                            if (zeroCount == 6)
                            {
                                zeroWaypoints++;
                                zeroWaypointIds.Add(wp.Id);
                            }
                            else if (zeroCount == 0)
                            {
                                validWaypoints++;
                            }
                            
                            // Update last read angles
                            if (wp.Id == waypoints.Count - 1)
                            {
                                for (int i = 0; i < 6 && i < wp.JointAngles.Length; i++)
                                {
                                    lastReadAngles[i] = wp.JointAngles[i];
                                }
                                lastZeroCount = zeroCount;
                            }
                        }
                    }
                    
                    // Estimate skipped waypoints
                    if (recorder.recordedWaypointCount > 0)
                    {
                        skippedWaypoints = recorder.recordedWaypointCount - totalWaypoints;
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            if (verboseLogging)
                Debug.LogError($"[ZeroMonitor] Waypoint stats update failed: {e.Message}");
        }
    }
    
    private IEnumerator MonitoringLoop()
    {
        while (true)
        {
            if (recorder.isRecording)
            {
                // Check for issues
                if (zeroWaypoints > 0)
                {
                    Debug.LogError($"[ZeroMonitor] WARNING: {zeroWaypoints} zero waypoints detected! IDs: {string.Join(", ", zeroWaypointIds)}");
                }
                
                if (!cacheInitialized)
                {
                    Debug.LogWarning("[ZeroMonitor] Cache not properly initialized!");
                }
                
                if (verboseLogging)
                {
                    Debug.Log($"[ZeroMonitor] Status: {validWaypoints} valid, {zeroWaypoints} zeros, {skippedWaypoints} skipped");
                    Debug.Log($"[ZeroMonitor] Cache: {validCacheCount}/6 valid, Confidence: [{string.Join(", ", cacheConfidence.Select(c => c.ToString("F2")))}]");
                }
            }
            
            yield return new WaitForSeconds(1f);
        }
    }
    
    [ContextMenu("Force Cache Refresh")]
    public void ForceRefreshCache()
    {
        if (recorder != null)
        {
            recorder.RefreshCache();
            Debug.Log("[ZeroMonitor] Cache refresh requested");
        }
    }
    
    [ContextMenu("Print Detailed Status")]
    public void PrintDetailedStatus()
    {
        Debug.Log("=== ZERO WAYPOINT MONITOR STATUS ===");
        Debug.Log($"Recording: {recordingStatus}");
        Debug.Log($"Cache Initialized: {cacheInitialized} ({validCacheCount}/6 valid)");
        Debug.Log($"Cache Values: [{string.Join(", ", currentCacheValues.Select(v => v.ToString("F2")))}]");
        Debug.Log($"Cache Confidence: [{string.Join(", ", cacheConfidence.Select(c => c.ToString("F2")))}]");
        Debug.Log($"Total Waypoints: {totalWaypoints}");
        Debug.Log($"Valid Waypoints: {validWaypoints}");
        Debug.Log($"Zero Waypoints: {zeroWaypoints}");
        if (zeroWaypointIds.Count > 0)
        {
            Debug.LogError($"Zero Waypoint IDs: {string.Join(", ", zeroWaypointIds)}");
        }
        Debug.Log($"Last Read Angles: [{string.Join(", ", lastReadAngles.Select(a => a.ToString("F2")))}]");
        Debug.Log($"Last Zero Count: {lastZeroCount}");
        Debug.Log("=====================================");
    }
    
    [ContextMenu("Clear Statistics")]
    public void ClearStats()
    {
        totalWaypoints = 0;
        zeroWaypoints = 0;
        validWaypoints = 0;
        skippedWaypoints = 0;
        zeroWaypointIds.Clear();
        Debug.Log("[ZeroMonitor] Statistics cleared");
    }
    
    void OnGUI()
    {
        if (recorder != null && recorder.isRecording)
        {
            // Display warning if zeros detected
            if (zeroWaypoints > 0)
            {
                GUI.color = Color.red;
                GUI.Label(new Rect(10, 10, 400, 30), 
                    $"WARNING: {zeroWaypoints} ZERO WAYPOINTS DETECTED!", 
                    new GUIStyle { fontSize = 20, fontStyle = FontStyle.Bold });
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = Color.green;
                GUI.Label(new Rect(10, 10, 300, 30), 
                    $"Recording OK: {validWaypoints} valid waypoints", 
                    new GUIStyle { fontSize = 16 });
                GUI.color = Color.white;
            }
        }
    }
}