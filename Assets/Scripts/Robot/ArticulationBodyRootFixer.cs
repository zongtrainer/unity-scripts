using UnityEngine;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Fixes the root ArticulationBody immovable issue that blocks physics simulation
    /// Ensures root is properly anchored without preventing child joint movement
    /// </summary>
    public class ArticulationBodyRootFixer : MonoBehaviour
    {
        [Header("=== Configuration ===")]
        [SerializeField] private bool fixOnStart = true;
        [SerializeField] private bool continuousMonitoring = true;
        [SerializeField] private float monitorInterval = 0.5f;
        
        [Header("=== Root Settings ===")]
        [SerializeField] private bool anchorRootPosition = true;
        [SerializeField] private bool anchorRootRotation = false;
        [SerializeField] private bool disableRootGravity = true;
        
        [Header("=== References ===")]
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private Transform robotTransform;
        
        [Header("=== Status ===")]
        [SerializeField] private bool isFixed = false;
        [SerializeField] private int fixApplyCount = 0;
        
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        
        void Start()
        {
            if (fixOnStart)
            {
                StartCoroutine(InitializeAndFix());
            }
        }
        
        IEnumerator InitializeAndFix()
        {
            // Wait a frame for other components to initialize
            yield return null;
            
            // Find root if not assigned
            if (rootBody == null)
            {
                FindRootArticulationBody();
            }
            
            if (rootBody != null)
            {
                // Store initial transform
                initialPosition = rootBody.transform.position;
                initialRotation = rootBody.transform.rotation;
                
                // Apply the fix
                ApplyRootFix();
                
                // Start monitoring if enabled
                if (continuousMonitoring)
                {
                    InvokeRepeating(nameof(MonitorAndMaintain), monitorInterval, monitorInterval);
                }
            }
            else
            {
                Debug.LogError("[ArticulationBodyRootFixer] Root ArticulationBody not found!");
            }
        }
        
        void FindRootArticulationBody()
        {
            // Try to find robot object
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null)
            {
                robot = GameObject.Find("rb10_1300e(Clone)");
            }
            
            if (robot != null)
            {
                robotTransform = robot.transform;
                
                // Find root ArticulationBody
                var bodies = robot.GetComponentsInChildren<ArticulationBody>();
                foreach (var body in bodies)
                {
                    if (body.isRoot)
                    {
                        rootBody = body;
                        Debug.Log($"[ArticulationBodyRootFixer] Found root: {body.name}");
                        break;
                    }
                }
            }
        }
        
        void ApplyRootFix()
        {
            if (rootBody == null) return;
            
            Debug.Log("[ArticulationBodyRootFixer] Applying root fix...");
            
            // CRITICAL FIX: Set immovable to FALSE to allow physics
            if (rootBody.immovable)
            {
                rootBody.immovable = false;
                Debug.Log("  ✓ Set root.immovable = false (enables physics)");
            }
            
            // Anchor the root using motion locks instead of immovable
            if (anchorRootPosition)
            {
                rootBody.linearLockX = ArticulationDofLock.LockedMotion;
                rootBody.linearLockY = ArticulationDofLock.LockedMotion;
                rootBody.linearLockZ = ArticulationDofLock.LockedMotion;
                Debug.Log("  ✓ Applied linear motion locks (anchors position)");
            }
            else
            {
                rootBody.linearLockX = ArticulationDofLock.FreeMotion;
                rootBody.linearLockY = ArticulationDofLock.FreeMotion;
                rootBody.linearLockZ = ArticulationDofLock.FreeMotion;
                Debug.Log("  ✓ Removed linear motion locks (free position)");
            }
            
            // Optionally anchor rotation
            if (anchorRootRotation)
            {
                rootBody.swingYLock = ArticulationDofLock.LockedMotion;
                rootBody.swingZLock = ArticulationDofLock.LockedMotion;
                rootBody.twistLock = ArticulationDofLock.LockedMotion;
                Debug.Log("  ✓ Applied angular motion locks (anchors rotation)");
            }
            else
            {
                rootBody.swingYLock = ArticulationDofLock.FreeMotion;
                rootBody.swingZLock = ArticulationDofLock.FreeMotion;
                rootBody.twistLock = ArticulationDofLock.FreeMotion;
                Debug.Log("  ✓ Removed angular motion locks (free rotation)");
            }
            
            // Disable gravity on root
            if (disableRootGravity)
            {
                rootBody.useGravity = false;
                Debug.Log("  ✓ Disabled gravity on root");
            }
            
            // Configure mass and inertia for stability
            rootBody.mass = 100f; // Heavy base for stability
            rootBody.automaticCenterOfMass = true;
            rootBody.automaticInertiaTensor = true;
            
            // Reset velocities
            rootBody.linearVelocity = Vector3.zero;
            rootBody.angularVelocity = Vector3.zero;
            
            // Teleport to ensure physics update
            rootBody.TeleportRoot(initialPosition, initialRotation);
            
            isFixed = true;
            fixApplyCount++;
            
            Debug.Log($"[ArticulationBodyRootFixer] Root fix applied successfully! (Count: {fixApplyCount})");
        }
        
        void MonitorAndMaintain()
        {
            if (rootBody == null) return;
            
            // Check if someone set immovable back to true
            if (rootBody.immovable)
            {
                Debug.LogWarning("[ArticulationBodyRootFixer] Root became immovable again! Re-applying fix...");
                ApplyRootFix();
            }
            
            // Optional: Maintain position if anchored
            if (anchorRootPosition && Vector3.Distance(rootBody.transform.position, initialPosition) > 0.01f)
            {
                rootBody.TeleportRoot(initialPosition, rootBody.transform.rotation);
            }
            
            // Optional: Maintain rotation if anchored
            if (anchorRootRotation && Quaternion.Angle(rootBody.transform.rotation, initialRotation) > 0.1f)
            {
                rootBody.TeleportRoot(rootBody.transform.position, initialRotation);
            }
        }
        
        [ContextMenu("Force Apply Fix")]
        public void ForceApplyFix()
        {
            if (rootBody == null)
            {
                FindRootArticulationBody();
            }
            
            if (rootBody != null)
            {
                ApplyRootFix();
                
                // Test physics
                TestPhysicsMovement();
            }
        }
        
        [ContextMenu("Test Physics Movement")]
        public void TestPhysicsMovement()
        {
            if (rootBody == null) return;
            
            Debug.Log("\n=== TESTING ROOT PHYSICS ===");
            Debug.Log($"Root immovable: {rootBody.immovable}");
            Debug.Log($"Root gravity: {rootBody.useGravity}");
            Debug.Log($"Linear locks: X={rootBody.linearLockX}, Y={rootBody.linearLockY}, Z={rootBody.linearLockZ}");
            Debug.Log($"Angular locks: SwingY={rootBody.swingYLock}, SwingZ={rootBody.swingZLock}, Twist={rootBody.twistLock}");
            
            // Find a child joint to test
            var joints = rootBody.GetComponentsInChildren<ArticulationBody>();
            ArticulationBody testJoint = null;
            foreach (var joint in joints)
            {
                if (!joint.isRoot && joint.jointType == ArticulationJointType.RevoluteJoint)
                {
                    testJoint = joint;
                    break;
                }
            }
            
            if (testJoint != null)
            {
                Debug.Log($"\nTesting joint: {testJoint.name}");
                float oldTarget = testJoint.xDrive.target;
                
                // Set new target
                testJoint.SetDriveTarget(ArticulationDriveAxis.X, 30f);
                Debug.Log($"Set target to 30°");
                
                // Force physics step
                Physics.Simulate(0.1f);
                
                // Check position
                float newAngle = testJoint.jointPosition[0] * Mathf.Rad2Deg;
                Debug.Log($"Joint angle after physics: {newAngle:F2}°");
                
                if (Mathf.Abs(newAngle) > 0.1f)
                {
                    Debug.Log("✅ Physics working! Joint moved!");
                }
                else
                {
                    Debug.LogError("❌ Physics NOT working! Joint didn't move!");
                }
                
                // Reset
                testJoint.SetDriveTarget(ArticulationDriveAxis.X, oldTarget);
            }
            
            Debug.Log("============================\n");
        }
        
        void OnDestroy()
        {
            CancelInvoke();
        }
    }
}