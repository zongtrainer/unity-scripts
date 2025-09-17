using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Comprehensive test system for ArticulationBody physics
    /// Verifies that xDrive.target → Physics → Transform chain works correctly
    /// </summary>
    public class ArticulationPhysicsTest : MonoBehaviour
    {
        [Header("=== Test Configuration ===")]
        [SerializeField] private bool autoRunOnStart = true;
        [SerializeField] private float testDelay = 1f;
        
        [Header("=== Robot Reference ===")]
        [SerializeField] private GameObject robotObject;
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("=== Test Parameters ===")]
        [SerializeField] private float[] testAngles = { 30f, -45f, 60f, -30f, 45f, -60f };
        [SerializeField] private float toleranceDegrees = 1f;
        [SerializeField] private float timeoutSeconds = 5f;
        
        [Header("=== Test Results ===")]
        [SerializeField] private TestStatus globalPhysicsStatus = TestStatus.NotTested;
        [SerializeField] private TestStatus driveConfigStatus = TestStatus.NotTested;
        [SerializeField] private TestStatus motionTestStatus = TestStatus.NotTested;
        [SerializeField] private List<JointTestResult> jointResults = new List<JointTestResult>();
        
        [Header("=== Debug ===")]
        [SerializeField] private bool verboseLogging = true;
        
        private Coroutine testCoroutine;
        
        public enum TestStatus
        {
            NotTested,
            Testing,
            Passed,
            Failed,
            Warning
        }
        
        [System.Serializable]
        public class JointTestResult
        {
            public string jointName;
            public float targetAngle;
            public float achievedAngle;
            public float error;
            public bool passed;
            public string issue;
        }
        
        void Start()
        {
            if (autoRunOnStart)
            {
                StartCoroutine(RunTestAfterDelay());
            }
        }
        
        IEnumerator RunTestAfterDelay()
        {
            yield return new WaitForSeconds(testDelay);
            RunComprehensiveTest();
        }
        
        [ContextMenu("Run Comprehensive Test")]
        public void RunComprehensiveTest()
        {
            if (testCoroutine != null)
            {
                StopCoroutine(testCoroutine);
            }
            testCoroutine = StartCoroutine(ComprehensiveTestSequence());
        }
        
        IEnumerator ComprehensiveTestSequence()
        {
            Debug.Log("[ArticulationPhysicsTest] === STARTING COMPREHENSIVE TEST ===");
            
            // Initialize
            if (!Initialize())
            {
                Debug.LogError("[ArticulationPhysicsTest] Initialization failed!");
                yield break;
            }
            
            // Test 1: Global Physics
            yield return TestGlobalPhysics();
            
            // Test 2: Drive Configuration
            yield return TestDriveConfiguration();
            
            // Test 3: Motion Test
            yield return TestMotion();
            
            // Generate report
            GenerateReport();
            
            Debug.Log("[ArticulationPhysicsTest] === TEST COMPLETE ===");
        }
        
        bool Initialize()
        {
            // Find robot if not assigned
            if (robotObject == null)
            {
                robotObject = GameObject.Find("rb10_1300e");
                if (robotObject == null)
                {
                    robotObject = GameObject.Find("rb10_1300e(Clone)");
                }
            }
            
            if (robotObject == null)
            {
                Debug.LogError("[ArticulationPhysicsTest] Robot object not found!");
                return false;
            }
            
            // Find root body
            if (rootBody == null)
            {
                var allBodies = robotObject.GetComponentsInChildren<ArticulationBody>();
                rootBody = allBodies.FirstOrDefault(ab => ab.isRoot);
            }
            
            if (rootBody == null)
            {
                Debug.LogError("[ArticulationPhysicsTest] Root ArticulationBody not found!");
                return false;
            }
            
            // Collect joint bodies
            jointBodies.Clear();
            var allJoints = rootBody.GetComponentsInChildren<ArticulationBody>();
            jointBodies = allJoints
                .Where(ab => !ab.isRoot && ab.jointType == ArticulationJointType.RevoluteJoint)
                .OrderBy(ab => ab.name)
                .Take(6)
                .ToList();
            
            Debug.Log($"[ArticulationPhysicsTest] Found {jointBodies.Count} joints to test");
            return jointBodies.Count > 0;
        }
        
        IEnumerator TestGlobalPhysics()
        {
            globalPhysicsStatus = TestStatus.Testing;
            Debug.Log("[ArticulationPhysicsTest] Testing global physics settings...");
            
            bool allOK = true;
            
            // Check auto simulation
            if (!Physics.autoSimulation)
            {
                Debug.LogError("  ✗ Physics.autoSimulation is FALSE!");
                Physics.autoSimulation = true;
                Debug.Log("  → Fixed: Enabled autoSimulation");
                allOK = false;
            }
            else
            {
                Debug.Log("  ✓ Physics.autoSimulation is enabled");
            }
            
            // Check time scale
            if (Time.timeScale <= 0)
            {
                Debug.LogError($"  ✗ Time.timeScale is {Time.timeScale}!");
                Time.timeScale = 1f;
                Debug.Log("  → Fixed: Set timeScale to 1");
                allOK = false;
            }
            else
            {
                Debug.Log($"  ✓ Time.timeScale is {Time.timeScale}");
            }
            
            // Check fixed delta time
            if (Time.fixedDeltaTime > 0.02f)
            {
                Debug.LogWarning($"  ⚠ Time.fixedDeltaTime is {Time.fixedDeltaTime} (slow physics)");
                Time.fixedDeltaTime = 0.01f;
                Debug.Log("  → Optimized: Set to 0.01 (100Hz)");
            }
            else
            {
                Debug.Log($"  ✓ Time.fixedDeltaTime is {Time.fixedDeltaTime}");
            }
            
            globalPhysicsStatus = allOK ? TestStatus.Passed : TestStatus.Warning;
            yield return null;
        }
        
        IEnumerator TestDriveConfiguration()
        {
            driveConfigStatus = TestStatus.Testing;
            Debug.Log("[ArticulationPhysicsTest] Testing drive configuration...");
            
            bool allOK = true;
            
            foreach (var joint in jointBodies)
            {
                var drive = joint.xDrive;
                bool needsFix = false;
                
                // Check drive type
                if (drive.driveType != ArticulationDriveType.Target)
                {
                    Debug.LogError($"  ✗ {joint.name} has wrong driveType: {drive.driveType}");
                    drive.driveType = ArticulationDriveType.Target;
                    needsFix = true;
                    allOK = false;
                }
                
                // Check stiffness
                if (drive.stiffness < 1000000f)
                {
                    Debug.LogWarning($"  ⚠ {joint.name} has low stiffness: {drive.stiffness}");
                    drive.stiffness = 10000000f;
                    needsFix = true;
                }
                
                // Check damping
                if (drive.damping < 100000f)
                {
                    Debug.LogWarning($"  ⚠ {joint.name} has low damping: {drive.damping}");
                    drive.damping = 1000000f;
                    needsFix = true;
                }
                
                // Apply fixes if needed
                if (needsFix)
                {
                    joint.xDrive = drive;
                    Debug.Log($"  → Fixed {joint.name} drive settings");
                }
                else
                {
                    if (verboseLogging)
                        Debug.Log($"  ✓ {joint.name} drive configuration OK");
                }
            }
            
            driveConfigStatus = allOK ? TestStatus.Passed : TestStatus.Warning;
            yield return null;
        }
        
        IEnumerator TestMotion()
        {
            motionTestStatus = TestStatus.Testing;
            Debug.Log("[ArticulationPhysicsTest] Testing joint motion...");
            
            jointResults.Clear();
            
            // Reset all joints to zero first
            Debug.Log("  Resetting joints to zero...");
            foreach (var joint in jointBodies)
            {
                SetJointAngle(joint, 0f);
            }
            
            // Force physics update
            Physics.Simulate(0.5f);
            yield return new WaitForSeconds(0.5f);
            
            // Test each joint
            for (int i = 0; i < jointBodies.Count && i < testAngles.Length; i++)
            {
                var joint = jointBodies[i];
                float targetAngle = testAngles[i];
                
                Debug.Log($"  Testing {joint.name} → {targetAngle}°...");
                
                // Set target angle
                SetJointAngle(joint, targetAngle);
                
                // Wait for motion with timeout
                float startTime = Time.time;
                float lastAngle = GetJointAngle(joint);
                bool moving = true;
                
                while (Time.time - startTime < timeoutSeconds && moving)
                {
                    yield return new WaitForFixedUpdate();
                    Physics.Simulate(Time.fixedDeltaTime);
                    
                    float currentAngle = GetJointAngle(joint);
                    float error = Mathf.Abs(currentAngle - targetAngle);
                    
                    // Check if reached target
                    if (error < toleranceDegrees)
                    {
                        var result = new JointTestResult
                        {
                            jointName = joint.name,
                            targetAngle = targetAngle,
                            achievedAngle = currentAngle,
                            error = error,
                            passed = true,
                            issue = "OK"
                        };
                        jointResults.Add(result);
                        Debug.Log($"    ✓ {joint.name} reached target: {currentAngle:F1}° (error: {error:F2}°)");
                        break;
                    }
                    
                    // Check if still moving
                    moving = Mathf.Abs(currentAngle - lastAngle) > 0.01f;
                    lastAngle = currentAngle;
                }
                
                // Check if timed out or stopped
                if (Time.time - startTime >= timeoutSeconds || !moving)
                {
                    float finalAngle = GetJointAngle(joint);
                    float finalError = Mathf.Abs(finalAngle - targetAngle);
                    
                    var result = new JointTestResult
                    {
                        jointName = joint.name,
                        targetAngle = targetAngle,
                        achievedAngle = finalAngle,
                        error = finalError,
                        passed = false,
                        issue = moving ? "Timeout" : "Stopped early"
                    };
                    jointResults.Add(result);
                    
                    Debug.LogError($"    ✗ {joint.name} failed: {finalAngle:F1}° (error: {finalError:F2}°) - {result.issue}");
                }
            }
            
            // Determine overall status
            bool allPassed = jointResults.All(r => r.passed);
            motionTestStatus = allPassed ? TestStatus.Passed : TestStatus.Failed;
            
            yield return null;
        }
        
        void SetJointAngle(ArticulationBody joint, float angleDegrees)
        {
            // Method 1: Set xDrive
            var drive = joint.xDrive;
            drive.target = angleDegrees;
            joint.xDrive = drive;
            
            // Method 2: SetDriveTarget
            joint.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
        }
        
        float GetJointAngle(ArticulationBody joint)
        {
            if (joint.jointPosition.dofCount > 0)
            {
                return joint.jointPosition[0] * Mathf.Rad2Deg;
            }
            return 0f;
        }
        
        void GenerateReport()
        {
            Debug.Log("\n=== ARTICULATION PHYSICS TEST REPORT ===");
            
            // Global physics
            Debug.Log($"Global Physics: {GetStatusString(globalPhysicsStatus)}");
            
            // Drive configuration
            Debug.Log($"Drive Config: {GetStatusString(driveConfigStatus)}");
            
            // Motion test
            Debug.Log($"Motion Test: {GetStatusString(motionTestStatus)}");
            
            // Joint details
            if (jointResults.Count > 0)
            {
                Debug.Log("\nJoint Results:");
                foreach (var result in jointResults)
                {
                    string status = result.passed ? "✓ PASS" : "✗ FAIL";
                    Debug.Log($"  {result.jointName}: {status} | Target={result.targetAngle:F1}° | Achieved={result.achievedAngle:F1}° | Error={result.error:F2}° | {result.issue}");
                }
            }
            
            // Overall result
            bool allPassed = globalPhysicsStatus == TestStatus.Passed &&
                            driveConfigStatus == TestStatus.Passed &&
                            motionTestStatus == TestStatus.Passed;
            
            if (allPassed)
            {
                Debug.Log("\n✓✓✓ ALL TESTS PASSED ✓✓✓");
            }
            else
            {
                Debug.LogWarning("\n⚠⚠⚠ SOME TESTS FAILED OR HAD WARNINGS ⚠⚠⚠");
                Debug.Log("\nRecommendations:");
                
                if (globalPhysicsStatus != TestStatus.Passed)
                {
                    Debug.Log("• Fix global physics settings");
                }
                
                if (driveConfigStatus != TestStatus.Passed)
                {
                    Debug.Log("• Reconfigure ArticulationBody drives");
                }
                
                if (motionTestStatus != TestStatus.Passed)
                {
                    Debug.Log("• Check for components interfering with physics");
                    Debug.Log("• Increase drive stiffness/damping");
                    Debug.Log("• Verify no transform manipulation scripts");
                }
            }
            
            Debug.Log("========================================\n");
        }
        
        string GetStatusString(TestStatus status)
        {
            switch (status)
            {
                case TestStatus.Passed: return "✓ PASSED";
                case TestStatus.Failed: return "✗ FAILED";
                case TestStatus.Warning: return "⚠ WARNING";
                case TestStatus.Testing: return "⏳ TESTING";
                default: return "○ NOT TESTED";
            }
        }
        
        [ContextMenu("Quick Physics Fix")]
        public void QuickPhysicsFix()
        {
            // Enable physics
            Physics.autoSimulation = true;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.01f;
            Physics.defaultSolverIterations = 30;
            Physics.defaultSolverVelocityIterations = 15;
            
            // Fix all joints
            if (Initialize())
            {
                foreach (var joint in jointBodies)
                {
                    var drive = joint.xDrive;
                    drive.stiffness = 10000000f;
                    drive.damping = 1000000f;
                    drive.forceLimit = 1000000f;
                    drive.driveType = ArticulationDriveType.Target;
                    joint.xDrive = drive;
                    
                    joint.solverIterations = 50;
                    joint.solverVelocityIterations = 20;
                }
                
                Debug.Log("[ArticulationPhysicsTest] Applied quick physics fix!");
            }
        }
    }
}