using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using SmartTeaching.Motion.Yaml;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Testing
{
    /// <summary>
    /// Link3 offset validation tool to verify +20 degrees is being applied
    /// </summary>
    public class Link3OffsetValidator : MonoBehaviour
    {
        [Header("Motion Recorders")]
        public UltimateMotionRecorder ultimateRecorder;
        public MotionRecorder motionRecorder;
        public RobustMotionRecorder robustRecorder;
        
        [Header("Test Configuration")]
        public bool autoTest = false;
        public float testInterval = 2f;
        
        [Header("Current Values")]
        public float link3RawAngle = 0f;
        public float link3RecordedAngle = 0f;
        public float appliedOffset = 0f;
        public bool offsetCorrect = false;
        
        [Header("Test Results")]
        public List<string> testLog = new List<string>();
        
        private ArticulationBody link3Body;
        private AdvancedJointReader link3Reader;
        
        void Start()
        {
            // Find Link3
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                Transform link3 = FindDeepChild(robot.transform, "link3");
                if (link3 != null)
                {
                    link3Body = link3.GetComponent<ArticulationBody>();
                    link3Reader = link3.GetComponent<AdvancedJointReader>();
                    
                    if (link3Reader == null)
                    {
                        link3Reader = link3.gameObject.AddComponent<AdvancedJointReader>();
                    }
                }
            }
            
            // Find recorders if not assigned
            if (ultimateRecorder == null)
                ultimateRecorder = FindObjectOfType<UltimateMotionRecorder>();
            if (motionRecorder == null)
                motionRecorder = FindObjectOfType<MotionRecorder>();
            if (robustRecorder == null)
                robustRecorder = FindObjectOfType<RobustMotionRecorder>();
                
            if (autoTest)
            {
                StartCoroutine(AutoTestCoroutine());
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            
            foreach (Transform child in parent)
            {
                if (child.name.ToLower() == name.ToLower())
                    return child;
                
                Transform result = FindDeepChild(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        IEnumerator AutoTestCoroutine()
        {
            while (autoTest)
            {
                TestLink3Offset();
                yield return new WaitForSeconds(testInterval);
            }
        }
        
        [ContextMenu("Test Link3 Offset")]
        public void TestLink3Offset()
        {
            if (link3Reader == null || link3Body == null)
            {
                Debug.LogError("[Link3OffsetValidator] Link3 not found!");
                testLog.Add($"ERROR: Link3 not found at {System.DateTime.Now:HH:mm:ss}");
                return;
            }
            
            // Get raw angle from Link3
            link3RawAngle = link3Reader.GetJointAngle();
            
            string testResult = $"[{System.DateTime.Now:HH:mm:ss}] ";
            testResult += $"Raw: {link3RawAngle:F2}°";
            
            // Test UltimateMotionRecorder
            if (ultimateRecorder != null && ultimateRecorder.forceLink3Offset)
            {
                float[] angles = ultimateRecorder.GetCurrentJointAngles();
                if (angles.Length > 2)
                {
                    link3RecordedAngle = angles[2];
                    appliedOffset = link3RecordedAngle - link3RawAngle;
                    offsetCorrect = Mathf.Abs(appliedOffset - ultimateRecorder.link3OffsetDegrees) < 0.1f;
                    
                    testResult += $" | Ultimate: {link3RecordedAngle:F2}° (offset: {appliedOffset:F2}°)";
                    
                    if (offsetCorrect)
                    {
                        Debug.Log($"<color=green>[Link3OffsetValidator] UltimateMotionRecorder: Offset correctly applied! Raw: {link3RawAngle:F2}° → Recorded: {link3RecordedAngle:F2}°</color>");
                    }
                    else
                    {
                        Debug.LogWarning($"[Link3OffsetValidator] UltimateMotionRecorder: Offset mismatch! Expected: {ultimateRecorder.link3OffsetDegrees}°, Got: {appliedOffset:F2}°");
                    }
                }
            }
            
            // Test MotionRecorder
            if (motionRecorder != null && motionRecorder.forceLink3Offset)
            {
                // Trigger a test capture
                if (motionRecorder.isRecording)
                {
                    // Check the recorded waypoints
                    testResult += " | Motion: Recording active";
                }
            }
            
            // Test RobustMotionRecorder
            if (robustRecorder != null && robustRecorder.forceLink3Offset)
            {
                // Trigger a test capture
                if (robustRecorder.isRecording)
                {
                    testResult += " | Robust: Recording active";
                }
            }
            
            testResult += offsetCorrect ? " ✓" : " ✗";
            testLog.Add(testResult);
            
            // Keep only last 10 entries
            if (testLog.Count > 10)
            {
                testLog.RemoveAt(0);
            }
            
            Debug.Log($"[Link3OffsetValidator] Test complete: {testResult}");
        }
        
        [ContextMenu("Clear Test Log")]
        public void ClearTestLog()
        {
            testLog.Clear();
            Debug.Log("[Link3OffsetValidator] Test log cleared");
        }
        
        void OnGUI()
        {
            if (testLog.Count > 0)
            {
                GUIStyle style = new GUIStyle(GUI.skin.box);
                style.alignment = TextAnchor.UpperLeft;
                style.fontSize = 12;
                
                string logText = "Link3 Offset Validation Log:\n";
                foreach (string entry in testLog)
                {
                    logText += entry + "\n";
                }
                
                GUI.Box(new Rect(10, 10, 500, 200), logText, style);
            }
            
            // Current status
            if (link3Reader != null)
            {
                GUIStyle statusStyle = new GUIStyle(GUI.skin.label);
                statusStyle.fontSize = 14;
                statusStyle.fontStyle = FontStyle.Bold;
                
                GUI.Label(new Rect(10, 220, 300, 30), $"Link3 Raw: {link3RawAngle:F2}°", statusStyle);
                GUI.Label(new Rect(10, 250, 300, 30), $"Link3 Recorded: {link3RecordedAngle:F2}°", statusStyle);
                GUI.Label(new Rect(10, 280, 300, 30), $"Applied Offset: {appliedOffset:F2}°", statusStyle);
                
                if (offsetCorrect)
                {
                    GUI.Label(new Rect(10, 310, 300, 30), "Status: ✓ Offset Correct", statusStyle);
                }
                else
                {
                    GUI.Label(new Rect(10, 310, 300, 30), "Status: ✗ Offset Incorrect", statusStyle);
                }
            }
        }
    }
}