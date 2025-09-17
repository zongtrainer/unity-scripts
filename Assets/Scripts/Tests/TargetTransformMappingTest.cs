using UnityEngine;
using System.Collections;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Test and validation system for TargetTransform to Joint mapping
    /// Verifies that rotation mapping and physics update work correctly
    /// </summary>
    public class TargetTransformMappingTest : MonoBehaviour
    {
        [Header("=== Test Configuration ===")]
        [SerializeField] private bool autoTest = false;
        [SerializeField] private float testInterval = 2f;
        
        [Header("=== References ===")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private ArticulationBody link4Joint;
        [SerializeField] private ArticulationBody link6Joint;
        
        [Header("=== Expected Behavior ===")]
        [SerializeField] private float baseYRotation = 45f;
        [SerializeField] private bool invertXAxis = true;
        
        [Header("=== Test Results ===")]
        [SerializeField] private TestResult currentTest = new TestResult();
        
        [System.Serializable]
        public class TestResult
        {
            public bool isRunning;
            public string currentPhase;
            
            [Header("Target Values")]
            public float targetX;
            public float targetY;
            public float targetZ;
            
            [Header("Expected Joint Values")]
            public float expectedLink4;
            public float expectedLink6;
            
            [Header("Actual Joint Values")]
            public float actualLink4;
            public float actualLink6;
            
            [Header("Errors")]
            public float link4Error;
            public float link6Error;
            
            [Header("Status")]
            public bool link4Pass;
            public bool link6Pass;
            public bool overallPass;
        }
        
        void Start()
        {
            if (autoTest)
            {
                StartCoroutine(RunAutomaticTest());
            }
        }
        
        IEnumerator RunAutomaticTest()
        {
            yield return new WaitForSeconds(2f); // Wait for initialization
            RunFullTest();
        }
        
        [ContextMenu("Run Full Test")]
        public void RunFullTest()
        {
            if (currentTest.isRunning)
            {
                Debug.LogWarning("[TargetTransformMappingTest] Test already running!");
                return;
            }
            
            StartCoroutine(FullTestSequence());
        }
        
        IEnumerator FullTestSequence()
        {
            currentTest.isRunning = true;
            Debug.Log("\n=== STARTING TARGET TRANSFORM MAPPING TEST ===\n");
            
            // Find components if not assigned
            if (!FindComponents())
            {
                Debug.LogError("[TargetTransformMappingTest] Required components not found!");
                currentTest.isRunning = false;
                yield break;
            }
            
            // Test 1: Reset position
            Debug.Log("TEST 1: Reset to default position");
            currentTest.currentPhase = "Reset";
            yield return TestRotation(0, baseYRotation, 0, "Reset");
            
            // Test 2: X-axis positive (link4 should respond)
            Debug.Log("\nTEST 2: X-axis positive rotation");
            currentTest.currentPhase = "X+ (Link4)";
            yield return TestRotation(30, baseYRotation, 0, "X+30");
            
            // Test 3: X-axis negative (link4 should respond)
            Debug.Log("\nTEST 3: X-axis negative rotation");
            currentTest.currentPhase = "X- (Link4)";
            yield return TestRotation(-30, baseYRotation, 0, "X-30");
            
            // Test 4: Y-axis positive from base (link6 should respond)
            Debug.Log("\nTEST 4: Y-axis positive rotation");
            currentTest.currentPhase = "Y+ (Link6)";
            yield return TestRotation(0, baseYRotation + 30, 0, "Y+30");
            
            // Test 5: Y-axis negative from base (link6 should respond)
            Debug.Log("\nTEST 5: Y-axis negative rotation");
            currentTest.currentPhase = "Y- (Link6)";
            yield return TestRotation(0, baseYRotation - 30, 0, "Y-30");
            
            // Test 6: Combined rotation
            Debug.Log("\nTEST 6: Combined X and Y rotation");
            currentTest.currentPhase = "Combined";
            yield return TestRotation(20, baseYRotation + 20, 0, "Combined");
            
            // Final reset
            Debug.Log("\nFINAL: Resetting to default");
            currentTest.currentPhase = "Final Reset";
            yield return TestRotation(0, baseYRotation, 0, "Final Reset");
            
            // Generate report
            GenerateReport();
            
            currentTest.isRunning = false;
        }
        
        IEnumerator TestRotation(float x, float y, float z, string testName)
        {
            // Set target rotation
            targetTransform.rotation = Quaternion.Euler(x, y, z);
            currentTest.targetX = x;
            currentTest.targetY = y;
            currentTest.targetZ = z;
            
            // Calculate expected values
            float xNormalized = NormalizeAngle(x);
            float yNormalized = NormalizeAngle(y - baseYRotation);
            
            currentTest.expectedLink4 = invertXAxis ? -xNormalized : xNormalized;
            currentTest.expectedLink6 = yNormalized;
            
            Debug.Log($"  Setting target to: ({x:F1}, {y:F1}, {z:F1})");
            Debug.Log($"  Expected: Link4={currentTest.expectedLink4:F1}°, Link6={currentTest.expectedLink6:F1}°");
            
            // Wait for physics to settle
            yield return new WaitForSeconds(testInterval);
            
            // Read actual joint values
            UpdateActualValues();
            
            // Calculate errors
            currentTest.link4Error = Mathf.Abs(currentTest.expectedLink4 - currentTest.actualLink4);
            currentTest.link6Error = Mathf.Abs(currentTest.expectedLink6 - currentTest.actualLink6);
            
            // Determine pass/fail (tolerance of 2 degrees)
            currentTest.link4Pass = currentTest.link4Error < 2f;
            currentTest.link6Pass = currentTest.link6Error < 2f;
            currentTest.overallPass = currentTest.link4Pass && currentTest.link6Pass;
            
            // Log results
            string status = currentTest.overallPass ? "✓ PASS" : "✗ FAIL";
            Debug.Log($"  Actual: Link4={currentTest.actualLink4:F1}° (err={currentTest.link4Error:F2}), " +
                     $"Link6={currentTest.actualLink6:F1}° (err={currentTest.link6Error:F2})");
            Debug.Log($"  Result: {status}");
        }
        
        void UpdateActualValues()
        {
            if (link4Joint != null && link4Joint.jointPosition.dofCount > 0)
            {
                currentTest.actualLink4 = link4Joint.jointPosition[0] * Mathf.Rad2Deg;
            }
            
            if (link6Joint != null && link6Joint.jointPosition.dofCount > 0)
            {
                currentTest.actualLink6 = link6Joint.jointPosition[0] * Mathf.Rad2Deg;
            }
        }
        
        bool FindComponents()
        {
            // Find TargetTransform
            if (targetTransform == null)
            {
                GameObject target = GameObject.Find("TargetTransform");
                if (target != null)
                {
                    targetTransform = target.transform;
                    Debug.Log("[TargetTransformMappingTest] Found TargetTransform");
                }
            }
            
            // Find robot
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("rb10_1300e(Clone)");
            
            if (robot != null)
            {
                var joints = robot.GetComponentsInChildren<ArticulationBody>();
                
                // Find link4 and link6
                foreach (var joint in joints)
                {
                    string name = joint.name.ToLower();
                    if (name.Contains("link4") && link4Joint == null)
                    {
                        link4Joint = joint;
                        Debug.Log($"[TargetTransformMappingTest] Found link4: {joint.name}");
                    }
                    else if (name.Contains("link6") && link6Joint == null)
                    {
                        link6Joint = joint;
                        Debug.Log($"[TargetTransformMappingTest] Found link6: {joint.name}");
                    }
                }
            }
            
            return targetTransform != null && link4Joint != null && link6Joint != null;
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void GenerateReport()
        {
            Debug.Log("\n=== TEST REPORT ===");
            Debug.Log($"Overall Result: {(currentTest.overallPass ? "✓✓✓ ALL TESTS PASSED" : "✗✗✗ SOME TESTS FAILED")}");
            
            if (!currentTest.overallPass)
            {
                Debug.Log("\nIssues Found:");
                if (!currentTest.link4Pass)
                {
                    Debug.Log($"  • Link4 mapping error: {currentTest.link4Error:F2}° (threshold: 2°)");
                }
                if (!currentTest.link6Pass)
                {
                    Debug.Log($"  • Link6 mapping error: {currentTest.link6Error:F2}° (threshold: 2°)");
                }
                
                Debug.Log("\nPossible Causes:");
                Debug.Log("  1. Physics simulation not running properly");
                Debug.Log("  2. Drive stiffness/damping too low");
                Debug.Log("  3. Mapping component not active or misconfigured");
                Debug.Log("  4. Other scripts interfering with joint control");
            }
            
            Debug.Log("==================\n");
        }
        
        [ContextMenu("Quick Status Check")]
        public void QuickStatusCheck()
        {
            if (targetTransform == null || link4Joint == null || link6Joint == null)
            {
                Debug.LogError("[TargetTransformMappingTest] Components not assigned!");
                return;
            }
            
            UpdateActualValues();
            
            Vector3 targetRot = targetTransform.rotation.eulerAngles;
            Debug.Log($"Target: ({targetRot.x:F1}, {targetRot.y:F1}, {targetRot.z:F1})");
            Debug.Log($"Link4: {currentTest.actualLink4:F1}°");
            Debug.Log($"Link6: {currentTest.actualLink6:F1}°");
            Debug.Log($"Physics.autoSimulation: {Physics.autoSimulation}");
            Debug.Log($"Time.timeScale: {Time.timeScale}");
        }
    }
}