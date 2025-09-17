using UnityEngine;
using SmartTeaching.Robot;
using SmartTeaching.Motion.Yaml.Recording;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Test script to verify Link3 angle correction functionality
    /// </summary>
    public class Link3CorrectionTest : MonoBehaviour
    {
        [Header("Test Settings")]
        public bool runTest = false;
        public float testInterval = 1.0f;
        
        [Header("Components")]
        private Link3AngleCorrector link3Corrector;
        private CorrectedAngleRecorder correctedRecorder;
        private Transform link3Transform;
        private AdvancedJointReader link3Reader;
        
        [Header("Test Results")]
        public float rawAngle;
        public float correctedAngle;
        public float transformAngle;
        public bool isInverted;
        
        void Start()
        {
            // Find Link3
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot != null)
            {
                link3Transform = FindDeepChild(robot.transform, "link3");
                if (link3Transform != null)
                {
                    link3Corrector = link3Transform.GetComponent<Link3AngleCorrector>();
                    link3Reader = link3Transform.GetComponent<AdvancedJointReader>();
                    
                    if (link3Corrector == null)
                    {
                        Debug.Log("[Link3CorrectionTest] Adding Link3AngleCorrector");
                        link3Corrector = link3Transform.gameObject.AddComponent<Link3AngleCorrector>();
                        link3Corrector.enableCorrection = true;
                        link3Corrector.correctionMethod = Link3AngleCorrector.CorrectionMethod.AutoDetect;
                    }
                    
                    if (link3Reader == null)
                    {
                        Debug.Log("[Link3CorrectionTest] Adding AdvancedJointReader");
                        link3Reader = link3Transform.gameObject.AddComponent<AdvancedJointReader>();
                    }
                }
                
                // Find corrected recorder
                correctedRecorder = robot.GetComponent<CorrectedAngleRecorder>();
            }
        }
        
        void Update()
        {
            if (runTest && link3Corrector != null && link3Reader != null)
            {
                TestLink3Correction();
            }
        }
        
        void TestLink3Correction()
        {
            // Get raw angle
            rawAngle = link3Reader.GetJointAngle();
            
            // Get corrected angle
            correctedAngle = link3Corrector.GetCorrectedAngle();
            
            // Get transform angle for validation
            Vector3 localEuler = link3Transform.localRotation.eulerAngles;
            transformAngle = localEuler.y;
            if (transformAngle > 180f) transformAngle -= 360f;
            
            // Check if inverted
            isInverted = Mathf.Abs(correctedAngle - rawAngle) > 5f;
            
            // Log significant corrections
            if (isInverted)
            {
                Debug.Log($"[Link3CorrectionTest] Angle corrected: Raw={rawAngle:F2}° → Corrected={correctedAngle:F2}° (Transform={transformAngle:F2}°)");
            }
        }
        
        [ContextMenu("Test Recording with Correction")]
        public void TestRecordingWithCorrection()
        {
            if (correctedRecorder == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot != null)
                {
                    correctedRecorder = robot.GetComponent<CorrectedAngleRecorder>();
                    if (correctedRecorder == null)
                    {
                        correctedRecorder = robot.AddComponent<CorrectedAngleRecorder>();
                        Debug.Log("[Link3CorrectionTest] Added CorrectedAngleRecorder");
                    }
                }
            }
            
            if (correctedRecorder != null)
            {
                StartCoroutine(TestRecordingCoroutine());
            }
        }
        
        System.Collections.IEnumerator TestRecordingCoroutine()
        {
            Debug.Log("[Link3CorrectionTest] Starting 5-second recording test...");
            
            // Enable correction
            correctedRecorder.enableLink3Correction = true;
            correctedRecorder.recordingInterval = 0.3f;
            
            // Start recording
            correctedRecorder.StartRecording();
            
            // Record for 5 seconds
            yield return new WaitForSeconds(5f);
            
            // Stop recording
            correctedRecorder.StopRecording();
            
            Debug.Log($"[Link3CorrectionTest] Test complete. Check debug logs for correction details.");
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
        
        [ContextMenu("Generate Test Report")]
        public void GenerateTestReport()
        {
            Debug.Log("=== Link3 Angle Correction Test Report ===");
            Debug.Log($"Raw Angle: {rawAngle:F2}°");
            Debug.Log($"Corrected Angle: {correctedAngle:F2}°");
            Debug.Log($"Transform Angle: {transformAngle:F2}°");
            Debug.Log($"Is Inverted: {isInverted}");
            
            if (link3Corrector != null)
            {
                Debug.Log($"Correction Enabled: {link3Corrector.enableCorrection}");
                Debug.Log($"Correction Method: {link3Corrector.correctionMethod}");
            }
            
            if (correctedRecorder != null)
            {
                Debug.Log($"Recorder Link3 Correction: {correctedRecorder.enableLink3Correction}");
                Debug.Log($"Recording Interval: {correctedRecorder.recordingInterval}s");
                Debug.Log($"Recorded Waypoints: {correctedRecorder.recordedWaypointCount}");
            }
            
            Debug.Log("==========================================");
        }
    }
}