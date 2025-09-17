using UnityEngine;
using System.Linq;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Test script to verify that link4 and link6 are not getting set to Fixed joint type
    /// </summary>
    public class VerifyJointTypesFix : MonoBehaviour
    {
        [Header("Test Configuration")]
        public bool runTestOnStart = true;
        public float testInterval = 2f;
        
        [Header("Robot Reference")]
        public GameObject robotObject;
        
        [Header("Test Results")]
        public bool link4IsFixed = false;
        public bool link6IsFixed = false;
        public string testStatus = "Not started";
        
        private ArticulationBody link4Body;
        private ArticulationBody link6Body;
        private float nextTestTime = 0f;
        
        void Start()
        {
            // Find robot if not assigned
            if (robotObject == null)
            {
                // Try to find rb10_1300e robot
                robotObject = GameObject.Find("rb10_1300e");
                if (robotObject == null)
                {
                    // Try variant names
                    robotObject = GameObject.Find("rb10_1300e(Clone)");
                }
                if (robotObject == null)
                {
                    // Find any object with ArticulationBody components
                    var rootBodies = FindObjectsOfType<ArticulationBody>()
                        .Where(ab => ab.isRoot)
                        .ToArray();
                    if (rootBodies.Length > 0)
                    {
                        robotObject = rootBodies[0].gameObject;
                    }
                }
            }
            
            if (robotObject != null)
            {
                FindTargetLinks();
                if (runTestOnStart)
                {
                    RunTest();
                }
            }
            else
            {
                testStatus = "ERROR: No robot found!";
                Debug.LogError("[VerifyJointTypesFix] No robot object found!");
            }
        }
        
        void FindTargetLinks()
        {
            if (robotObject == null) return;
            
            // Find all articulation bodies
            var allBodies = robotObject.GetComponentsInChildren<ArticulationBody>();
            
            // Find link4
            link4Body = allBodies.FirstOrDefault(ab => 
                ab.name.ToLower().Contains("link4"));
            
            // Find link6
            link6Body = allBodies.FirstOrDefault(ab => 
                ab.name.ToLower().Contains("link6"));
            
            if (link4Body == null)
            {
                Debug.LogWarning("[VerifyJointTypesFix] link4 not found!");
            }
            if (link6Body == null)
            {
                Debug.LogWarning("[VerifyJointTypesFix] link6 not found!");
            }
        }
        
        void Update()
        {
            if (Time.time >= nextTestTime)
            {
                RunTest();
                nextTestTime = Time.time + testInterval;
            }
        }
        
        void RunTest()
        {
            testStatus = "Testing...";
            
            // Check link4
            if (link4Body != null)
            {
                link4IsFixed = (link4Body.jointType == ArticulationJointType.FixedJoint);
                if (link4IsFixed)
                {
                    Debug.LogError($"[VerifyJointTypesFix] FAIL: link4 is Fixed! Type={link4Body.jointType}");
                }
                else
                {
                    Debug.Log($"[VerifyJointTypesFix] OK: link4 is {link4Body.jointType}");
                }
            }
            else
            {
                Debug.LogWarning("[VerifyJointTypesFix] link4 ArticulationBody not found");
            }
            
            // Check link6
            if (link6Body != null)
            {
                link6IsFixed = (link6Body.jointType == ArticulationJointType.FixedJoint);
                if (link6IsFixed)
                {
                    Debug.LogError($"[VerifyJointTypesFix] FAIL: link6 is Fixed! Type={link6Body.jointType}");
                }
                else
                {
                    Debug.Log($"[VerifyJointTypesFix] OK: link6 is {link6Body.jointType}");
                }
            }
            else
            {
                Debug.LogWarning("[VerifyJointTypesFix] link6 ArticulationBody not found");
            }
            
            // Update status
            if (!link4IsFixed && !link6IsFixed)
            {
                testStatus = "PASS: Both joints are movable";
                Debug.Log("[VerifyJointTypesFix] TEST PASSED: All joints are correctly configured");
            }
            else
            {
                testStatus = $"FAIL: link4={link4IsFixed}, link6={link6IsFixed}";
                Debug.LogError("[VerifyJointTypesFix] TEST FAILED: Some joints are Fixed!");
            }
            
            // Log additional info
            LogJointInfo();
        }
        
        void LogJointInfo()
        {
            Debug.Log("=== JOINT TYPE VERIFICATION ===");
            
            if (link4Body != null)
            {
                var drive = link4Body.xDrive;
                float angle = link4Body.jointPosition.dofCount > 0 ? 
                    link4Body.jointPosition[0] * Mathf.Rad2Deg : 0f;
                Debug.Log($"link4: Type={link4Body.jointType}, " +
                         $"Stiffness={drive.stiffness}, " +
                         $"Target={drive.target:F1}°, " +
                         $"Current={angle:F1}°");
            }
            
            if (link6Body != null)
            {
                var drive = link6Body.xDrive;
                float angle = link6Body.jointPosition.dofCount > 0 ? 
                    link6Body.jointPosition[0] * Mathf.Rad2Deg : 0f;
                Debug.Log($"link6: Type={link6Body.jointType}, " +
                         $"Stiffness={drive.stiffness}, " +
                         $"Target={drive.target:F1}°, " +
                         $"Current={angle:F1}°");
            }
            
            Debug.Log("================================");
        }
        
        [ContextMenu("Run Test Now")]
        public void RunTestNow()
        {
            FindTargetLinks();
            RunTest();
        }
        
        [ContextMenu("Fix Joints If Needed")]
        public void FixJointsIfNeeded()
        {
            if (link4Body != null && link4Body.jointType == ArticulationJointType.FixedJoint)
            {
                Debug.Log("[VerifyJointTypesFix] Fixing link4...");
                link4Body.jointType = ArticulationJointType.RevoluteJoint;
                ConfigureRevoluteJoint(link4Body);
            }
            
            if (link6Body != null && link6Body.jointType == ArticulationJointType.FixedJoint)
            {
                Debug.Log("[VerifyJointTypesFix] Fixing link6...");
                link6Body.jointType = ArticulationJointType.RevoluteJoint;
                ConfigureRevoluteJoint(link6Body);
            }
            
            RunTest();
        }
        
        void ConfigureRevoluteJoint(ArticulationBody ab)
        {
            var xDrive = ab.xDrive;
            xDrive.lowerLimit = -180f;
            xDrive.upperLimit = 180f;
            xDrive.stiffness = 1000000f;
            xDrive.damping = 100000f;
            xDrive.forceLimit = 100000f;
            xDrive.driveType = ArticulationDriveType.Target;
            ab.xDrive = xDrive;
            
            ab.solverIterations = 20;
            ab.solverVelocityIterations = 10;
        }
    }
}