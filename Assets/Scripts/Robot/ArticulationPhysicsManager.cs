using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Comprehensive ArticulationBody physics management system
    /// Ensures xDrive.target → Physics Simulation → Transform Update works properly
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class ArticulationPhysicsManager : MonoBehaviour
    {
        [Header("=== Physics Configuration ===")]
        [SerializeField] private bool autoConfigureOnStart = true;
        [SerializeField] private bool continuousPhysicsCheck = true;
        [SerializeField] private float checkInterval = 0.1f;
        
        [Header("=== Drive Settings ===")]
        [SerializeField] private float targetStiffness = 10000000f;  // Very high for precise control
        [SerializeField] private float targetDamping = 1000000f;     // High damping
        [SerializeField] private float targetForceLimit = 1000000f;  // High force limit
        [SerializeField] private ArticulationDriveType driveType = ArticulationDriveType.Target;
        
        [Header("=== Solver Settings ===")]
        [SerializeField] private int solverIterations = 50;
        [SerializeField] private int solverVelocityIterations = 20;
        
        [Header("=== Debug Info ===")]
        [SerializeField] private bool enableDebugLogs = true;
        [SerializeField] private List<ArticulationBody> managedJoints = new List<ArticulationBody>();
        [SerializeField] private bool physicsWorking = false;
        
        private ArticulationBody rootBody;
        private Dictionary<ArticulationBody, JointState> jointStates = new Dictionary<ArticulationBody, JointState>();
        private Coroutine physicsMonitor;
        
        [System.Serializable]
        private class JointState
        {
            public string name;
            public float targetAngle;
            public float currentAngle;
            public float transformAngle;
            public bool isMoving;
            public float lastUpdateTime;
        }
        
        void Awake()
        {
            // Find root ArticulationBody
            ArticulationBody currentBody = GetComponent<ArticulationBody>();
            while (currentBody != null && !currentBody.isRoot)
            {
                currentBody = currentBody.transform.parent?.GetComponent<ArticulationBody>();
            }
            rootBody = currentBody;
            
            if (rootBody == null)
            {
                Debug.LogError("[ArticulationPhysicsManager] No root ArticulationBody found!");
                enabled = false;
                return;
            }
        }
        
        void Start()
        {
            if (autoConfigureOnStart)
            {
                StartCoroutine(InitializePhysics());
            }
        }
        
        IEnumerator InitializePhysics()
        {
            Debug.Log("[ArticulationPhysicsManager] === INITIALIZING PHYSICS SYSTEM ===");
            
            // Step 1: Ensure global physics is enabled
            EnsureGlobalPhysics();
            yield return null;
            
            // Step 2: Configure all ArticulationBodies
            ConfigureAllArticulationBodies();
            yield return null;
            
            // Step 3: Force initial physics update
            ForcePhysicsUpdate();
            yield return new WaitForFixedUpdate();
            
            // Step 4: Verify physics is working
            physicsWorking = TestPhysics();
            
            if (physicsWorking)
            {
                Debug.Log("[ArticulationPhysicsManager] ✓ Physics system initialized successfully!");
            }
            else
            {
                Debug.LogError("[ArticulationPhysicsManager] ✗ Physics system initialization failed!");
            }
            
            // Step 5: Start continuous monitoring
            if (continuousPhysicsCheck)
            {
                physicsMonitor = StartCoroutine(MonitorPhysics());
            }
        }
        
        void EnsureGlobalPhysics()
        {
            // Enable auto simulation
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.LogWarning("[ArticulationPhysicsManager] Enabled Physics.autoSimulation");
            }
            
            // Ensure time scale is not zero
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.LogWarning("[ArticulationPhysicsManager] Reset Time.timeScale to 1");
            }
            
            // Set proper fixed timestep
            if (Time.fixedDeltaTime > 0.02f || Time.fixedDeltaTime < 0.005f)
            {
                Time.fixedDeltaTime = 0.01f; // 100Hz physics
                Debug.Log("[ArticulationPhysicsManager] Set fixedDeltaTime to 0.01 (100Hz)");
            }
            
            // Increase global solver iterations
            Physics.defaultSolverIterations = 20;
            Physics.defaultSolverVelocityIterations = 10;
            
            Debug.Log($"[ArticulationPhysicsManager] Global Physics: autoSim={Physics.autoSimulation}, timeScale={Time.timeScale}, fixedDT={Time.fixedDeltaTime}");
        }
        
        void ConfigureAllArticulationBodies()
        {
            // Get all ArticulationBodies in hierarchy
            managedJoints.Clear();
            managedJoints = rootBody.GetComponentsInChildren<ArticulationBody>().ToList();
            
            Debug.Log($"[ArticulationPhysicsManager] Configuring {managedJoints.Count} ArticulationBodies");
            
            foreach (var ab in managedJoints)
            {
                ConfigureArticulationBody(ab);
                
                // Track joint state
                if (ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    var state = new JointState
                    {
                        name = ab.name,
                        targetAngle = ab.xDrive.target,
                        currentAngle = ab.jointPosition.dofCount > 0 ? ab.jointPosition[0] * Mathf.Rad2Deg : 0f,
                        transformAngle = ab.transform.localEulerAngles.x,
                        isMoving = false,
                        lastUpdateTime = Time.time
                    };
                    jointStates[ab] = state;
                }
            }
        }
        
        void ConfigureArticulationBody(ArticulationBody ab)
        {
            if (ab == null) return;
            
            // Configure root
            if (ab.isRoot)
            {
                ab.immovable = true; // Root should be immovable
                ab.useGravity = false;
                Debug.Log($"[ArticulationPhysicsManager] Configured root: {ab.name}");
                return;
            }
            
            // Configure non-root joints
            if (ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                // Get current drive
                var xDrive = ab.xDrive;
                
                // Apply optimal settings
                xDrive.stiffness = targetStiffness;
                xDrive.damping = targetDamping;
                xDrive.forceLimit = targetForceLimit;
                xDrive.driveType = driveType;
                
                // Apply drive back
                ab.xDrive = xDrive;
                
                // Set solver iterations
                ab.solverIterations = solverIterations;
                ab.solverVelocityIterations = solverVelocityIterations;
                
                // Disable gravity on joints
                ab.useGravity = false;
                
                // Ensure collision detection is set properly
                ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
                
                if (enableDebugLogs)
                {
                    Debug.Log($"[ArticulationPhysicsManager] Configured {ab.name}: S={xDrive.stiffness}, D={xDrive.damping}, F={xDrive.forceLimit}");
                }
            }
        }
        
        public void SetJointAngle(int jointIndex, float angleDegrees)
        {
            if (jointIndex < 0 || jointIndex >= managedJoints.Count) return;
            
            var joint = managedJoints[jointIndex];
            if (joint.jointType != ArticulationJointType.RevoluteJoint) return;
            
            // Method 1: Set xDrive target
            var xDrive = joint.xDrive;
            xDrive.target = angleDegrees;
            joint.xDrive = xDrive;
            
            // Method 2: Use SetDriveTarget for immediate update
            joint.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
            
            // Force physics update
            ForcePhysicsUpdate();
            
            if (enableDebugLogs)
            {
                Debug.Log($"[ArticulationPhysicsManager] Set {joint.name} target to {angleDegrees}°");
            }
            
            // Update state tracking
            if (jointStates.ContainsKey(joint))
            {
                jointStates[joint].targetAngle = angleDegrees;
                jointStates[joint].lastUpdateTime = Time.time;
                jointStates[joint].isMoving = true;
            }
        }
        
        public void SetJointAngles(float[] angles)
        {
            for (int i = 0; i < angles.Length && i < managedJoints.Count; i++)
            {
                SetJointAngle(i, angles[i]);
            }
        }
        
        void ForcePhysicsUpdate()
        {
            // Method 1: Force physics simulation step
            Physics.Simulate(Time.fixedDeltaTime);
            
            // Method 2: Use TeleportRoot to force update
            if (rootBody != null)
            {
                rootBody.TeleportRoot(rootBody.transform.position, rootBody.transform.rotation);
            }
        }
        
        bool TestPhysics()
        {
            // Find a test joint
            var testJoint = managedJoints.FirstOrDefault(j => 
                j.jointType == ArticulationJointType.RevoluteJoint && j.name.Contains("link"));
            
            if (testJoint == null)
            {
                Debug.LogWarning("[ArticulationPhysicsManager] No test joint found");
                return false;
            }
            
            // Get initial angle
            float initialAngle = testJoint.jointPosition.dofCount > 0 ? 
                testJoint.jointPosition[0] * Mathf.Rad2Deg : 0f;
            
            // Set new target
            float testTarget = initialAngle + 10f;
            SetJointAngle(managedJoints.IndexOf(testJoint), testTarget);
            
            // Force physics update
            Physics.Simulate(0.1f);
            
            // Check if it moved
            float newAngle = testJoint.jointPosition.dofCount > 0 ? 
                testJoint.jointPosition[0] * Mathf.Rad2Deg : 0f;
            
            bool moved = Mathf.Abs(newAngle - initialAngle) > 0.01f;
            
            if (moved)
            {
                Debug.Log($"[ArticulationPhysicsManager] ✓ Physics test PASSED - {testJoint.name} moved from {initialAngle:F1}° to {newAngle:F1}°");
            }
            else
            {
                Debug.LogError($"[ArticulationPhysicsManager] ✗ Physics test FAILED - {testJoint.name} didn't move");
            }
            
            // Reset to original position
            SetJointAngle(managedJoints.IndexOf(testJoint), initialAngle);
            
            return moved;
        }
        
        IEnumerator MonitorPhysics()
        {
            while (continuousPhysicsCheck)
            {
                yield return new WaitForSeconds(checkInterval);
                
                // Check global physics
                if (!Physics.autoSimulation)
                {
                    Debug.LogWarning("[ArticulationPhysicsManager] Physics disabled! Re-enabling...");
                    Physics.autoSimulation = true;
                }
                
                if (Time.timeScale <= 0)
                {
                    Debug.LogWarning("[ArticulationPhysicsManager] TimeScale is 0! Resetting...");
                    Time.timeScale = 1f;
                }
                
                // Update joint states
                foreach (var kvp in jointStates)
                {
                    var joint = kvp.Key;
                    var state = kvp.Value;
                    
                    if (joint == null) continue;
                    
                    // Update current angle
                    float currentAngle = joint.jointPosition.dofCount > 0 ? 
                        joint.jointPosition[0] * Mathf.Rad2Deg : 0f;
                    float transformAngle = joint.transform.localEulerAngles.x;
                    
                    // Check if moving
                    bool wasMoving = state.isMoving;
                    state.isMoving = Mathf.Abs(currentAngle - state.currentAngle) > 0.01f;
                    
                    // Log if movement stopped
                    if (wasMoving && !state.isMoving)
                    {
                        float error = Mathf.Abs(currentAngle - state.targetAngle);
                        if (error > 1f)
                        {
                            Debug.LogWarning($"[ArticulationPhysicsManager] {joint.name} stopped with error: {error:F2}°");
                        }
                    }
                    
                    state.currentAngle = currentAngle;
                    state.transformAngle = transformAngle;
                }
            }
        }
        
        void FixedUpdate()
        {
            // Ensure physics is processed properly
            if (!physicsWorking) return;
            
            // Additional physics enforcement if needed
            foreach (var joint in managedJoints)
            {
                if (joint == null || joint.jointType != ArticulationJointType.RevoluteJoint) continue;
                
                // Ensure drive is applied
                var drive = joint.xDrive;
                if (drive.stiffness < targetStiffness * 0.5f)
                {
                    // Drive settings were reset somehow, reapply
                    ConfigureArticulationBody(joint);
                }
            }
        }
        
        [ContextMenu("Manual Physics Test")]
        public void ManualPhysicsTest()
        {
            EnsureGlobalPhysics();
            ConfigureAllArticulationBodies();
            ForcePhysicsUpdate();
            physicsWorking = TestPhysics();
        }
        
        [ContextMenu("Force All Joints to Zero")]
        public void ResetAllJointsToZero()
        {
            float[] zeros = new float[managedJoints.Count];
            SetJointAngles(zeros);
        }
        
        [ContextMenu("Log Physics Status")]
        public void LogPhysicsStatus()
        {
            Debug.Log("=== ARTICULATION PHYSICS STATUS ===");
            Debug.Log($"Physics.autoSimulation: {Physics.autoSimulation}");
            Debug.Log($"Time.timeScale: {Time.timeScale}");
            Debug.Log($"Time.fixedDeltaTime: {Time.fixedDeltaTime} ({1f/Time.fixedDeltaTime:F0} Hz)");
            Debug.Log($"Physics Working: {physicsWorking}");
            
            foreach (var kvp in jointStates)
            {
                var state = kvp.Value;
                Debug.Log($"{state.name}: Target={state.targetAngle:F1}°, Current={state.currentAngle:F1}°, Transform={state.transformAngle:F1}°, Moving={state.isMoving}");
            }
            
            Debug.Log("====================================");
        }
        
        void OnDestroy()
        {
            if (physicsMonitor != null)
            {
                StopCoroutine(physicsMonitor);
            }
        }
    }
}