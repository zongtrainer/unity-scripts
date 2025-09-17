using UnityEngine;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.Robot;
using System.Linq;

namespace SmartTeaching.Tests
{
    public class ValidateFKRecording : MonoBehaviour
    {
        private MotionRecorder recorder;
        private OptimizedRB10IKController ikController;
        private int frameCount = 0;
        private bool isValidating = false;
        
        void Start()
        {
            recorder = FindObjectOfType<MotionRecorder>();
            ikController = FindObjectOfType<OptimizedRB10IKController>();
            
            if (recorder == null)
            {
                Debug.LogError("[ValidateFKRecording] MotionRecorder not found!");
                return;
            }
            
            if (ikController == null)
            {
                Debug.LogWarning("[ValidateFKRecording] IK Controller not found - will test ArticulationBody reading");
            }
        }
        
        [ContextMenu("Start FK Validation")]
        public void StartValidation()
        {
            if (recorder == null) return;
            
            isValidating = true;
            frameCount = 0;
            Debug.Log("[ValidateFKRecording] ===== Starting FK Recording Validation =====");
            
            // Start recording
            recorder.StartRecording();
        }
        
        [ContextMenu("Stop FK Validation")]
        public void StopValidation()
        {
            if (!isValidating || recorder == null) return;
            
            recorder.StopRecording();
            isValidating = false;
            
            Debug.Log("[ValidateFKRecording] ===== FK Recording Validation Complete =====");
            Debug.Log($"[ValidateFKRecording] Recorded {recorder.recordedWaypointCount} waypoints");
            
            // Analyze the recorded data
            AnalyzeRecordedData();
        }
        
        void Update()
        {
            if (!isValidating) return;
            
            frameCount++;
            
            // Every 30 frames, log the current joint angles
            if (frameCount % 30 == 0)
            {
                LogCurrentJointState();
            }
            
            // Auto-stop after 5 seconds
            if (frameCount > 300)
            {
                StopValidation();
            }
        }
        
        void LogCurrentJointState()
        {
            Debug.Log($"[ValidateFKRecording] Frame {frameCount}:");
            
            // Log IK Controller angles if available
            if (ikController != null && ikController.IsIKActive())
            {
                float[] ikAngles = ikController.GetCurrentJointAngles();
                Debug.Log($"  IK Controller Angles: [{string.Join(", ", ikAngles.Select(a => a.ToString("F2")))}]");
            }
            
            // Log ArticulationBody angles
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10-1300e");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot != null)
            {
                var jointBodies = new System.Collections.Generic.List<ArticulationBody>();
                for (int i = 1; i <= 6; i++)
                {
                    Transform link = FindDeepChild(robot.transform, $"link{i}");
                    if (link != null)
                    {
                        ArticulationBody ab = link.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            jointBodies.Add(ab);
                        }
                    }
                }
                
                if (jointBodies.Count > 0)
                {
                    float[] abAngles = jointBodies.Select(ab => 
                        ab.jointType == ArticulationJointType.RevoluteJoint ? 
                        ab.jointPosition[0] * Mathf.Rad2Deg : 0f
                    ).ToArray();
                    Debug.Log($"  ArticulationBody Angles: [{string.Join(", ", abAngles.Select(a => a.ToString("F2")))}]");
                }
            }
        }
        
        void AnalyzeRecordedData()
        {
            // This would normally analyze the saved YAML file
            // For now, we just log a summary
            Debug.Log("[ValidateFKRecording] Analysis Summary:");
            Debug.Log("  - Check if joint angles are varying across waypoints");
            Debug.Log("  - Verify that angles match expected IK movements");
            Debug.Log("  - Confirm YAML structure is correct for FK motion");
            Debug.Log("  Please check the saved YAML file for actual joint values");
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower().Contains(name.ToLower()))
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
    }
}