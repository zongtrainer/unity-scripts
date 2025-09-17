using UnityEngine;
using SmartTeaching.Motion.Yaml;
using System.Linq;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Test script to verify FK coordinate recording functionality
    /// </summary>
    public class FKRecordingTest : MonoBehaviour
    {
        [Header("Test Settings")]
        public bool enableDebugLog = true;
        public KeyCode testRecordKey = KeyCode.F1;
        public KeyCode testStopKey = KeyCode.F2;
        public KeyCode testSaveKey = KeyCode.F3;
        
        private MotionRecorder motionRecorder;
        private YamlMotionSerializer serializer;
        
        void Start()
        {
            // Get or add MotionRecorder component
            motionRecorder = GetComponent<MotionRecorder>();
            if (motionRecorder == null)
            {
                motionRecorder = gameObject.AddComponent<MotionRecorder>();
            }
            
            // Ensure FK recording is enabled
            motionRecorder.recordFKCoordinates = true;
            
            // Get or add serializer
            serializer = GetComponent<YamlMotionSerializer>();
            if (serializer == null)
            {
                serializer = gameObject.AddComponent<YamlMotionSerializer>();
            }
            
            Debug.Log("[FKRecordingTest] Test script initialized. FK recording enabled.");
            Debug.Log($"[FKRecordingTest] Keys: {testRecordKey} to start, {testStopKey} to stop, {testSaveKey} to save");
        }
        
        void Update()
        {
            if (Input.GetKeyDown(testRecordKey))
            {
                StartFKRecording();
            }
            
            if (Input.GetKeyDown(testStopKey))
            {
                StopFKRecording();
            }
            
            if (Input.GetKeyDown(testSaveKey))
            {
                SaveFKRecording();
            }
        }
        
        void StartFKRecording()
        {
            if (motionRecorder.isRecording)
            {
                Debug.LogWarning("[FKRecordingTest] Already recording!");
                return;
            }
            
            motionRecorder.StartRecording();
            Debug.Log("[FKRecordingTest] Started FK recording...");
        }
        
        void StopFKRecording()
        {
            if (!motionRecorder.isRecording)
            {
                Debug.LogWarning("[FKRecordingTest] Not recording!");
                return;
            }
            
            motionRecorder.StopRecording();
            Debug.Log($"[FKRecordingTest] Stopped recording. Captured {motionRecorder.recordedWaypointCount} waypoints");
        }
        
        async void SaveFKRecording()
        {
            string fileName = $"FK_Test_{System.DateTime.Now:yyyyMMdd_HHmmss}.yaml";
            bool success = await motionRecorder.SaveRecordingAsYaml(fileName);
            
            if (success)
            {
                Debug.Log($"[FKRecordingTest] Successfully saved FK recording to: {fileName}");
                
                // Verify the saved data
                var yamlData = motionRecorder.ConvertToYaml("FK_Test");
                if (yamlData != null && yamlData.Motions.Count > 0)
                {
                    var motion = yamlData.Motions[0];
                    Debug.Log($"[FKRecordingTest] Motion contains {motion.Waypoints.Count} waypoints");
                    
                    // Check if waypoints are using FK coordinates
                    int fkCount = 0;
                    int ikCount = 0;
                    
                    foreach (var wp in motion.Waypoints)
                    {
                        if (wp.Type == "joint")
                        {
                            fkCount++;
                            if (enableDebugLog && wp.JointAngles != null)
                            {
                                string angles = string.Join(", ", wp.JointAngles.Select(a => $"{a:F2}°"));
                                Debug.Log($"[FKRecordingTest] Waypoint {wp.Id} (FK): [{angles}]");
                            }
                        }
                        else if (wp.Type == "cartesian")
                        {
                            ikCount++;
                            if (enableDebugLog && wp.Pose != null)
                            {
                                Debug.Log($"[FKRecordingTest] Waypoint {wp.Id} (IK): {wp.Pose}");
                            }
                        }
                    }
                    
                    Debug.Log($"[FKRecordingTest] Summary: {fkCount} FK waypoints, {ikCount} IK waypoints");
                    
                    if (fkCount > 0)
                    {
                        Debug.Log("[FKRecordingTest] ✓ FK coordinates are being saved correctly!");
                    }
                    else
                    {
                        Debug.LogWarning("[FKRecordingTest] ✗ No FK coordinates found in saved data!");
                    }
                }
            }
            else
            {
                Debug.LogError($"[FKRecordingTest] Failed to save FK recording!");
            }
        }
        
        void OnGUI()
        {
            // Display status on screen
            int y = 10;
            int lineHeight = 25;
            
            GUI.Label(new Rect(10, y, 300, 20), "FK Recording Test");
            y += lineHeight;
            
            string status = motionRecorder != null && motionRecorder.isRecording ? 
                "RECORDING" : "IDLE";
            GUI.Label(new Rect(10, y, 300, 20), $"Status: {status}");
            y += lineHeight;
            
            if (motionRecorder != null)
            {
                GUI.Label(new Rect(10, y, 300, 20), 
                    $"FK Mode: {(motionRecorder.recordFKCoordinates ? "ON" : "OFF")}");
                y += lineHeight;
                
                GUI.Label(new Rect(10, y, 300, 20), 
                    $"Waypoints: {motionRecorder.recordedWaypointCount}");
                y += lineHeight;
            }
            
            y += 10;
            GUI.Label(new Rect(10, y, 300, 20), $"Press {testRecordKey} to Start Recording");
            y += lineHeight;
            GUI.Label(new Rect(10, y, 300, 20), $"Press {testStopKey} to Stop Recording");
            y += lineHeight;
            GUI.Label(new Rect(10, y, 300, 20), $"Press {testSaveKey} to Save YAML");
        }
    }
}