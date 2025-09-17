using UnityEngine;
using System.Collections.Generic;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Unified physics controller that ensures ArticulationBody chain works correctly
    /// Fixes: xDrive.target → physics simulation → Transform update chain
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class RB10UnifiedPhysicsController : MonoBehaviour
    {
        [Header("=== CRITICAL PHYSICS SETTINGS ===")]
        [Tooltip("Must be TRUE for physics to work")]
        public bool ensurePhysicsActive = true;
        
        [Header("=== Target Control ===")]
        public Transform targetTransform;
        public float yBaseline = 45f;
        public float xBaseline = 0f;
        
        [Header("=== Drive Configuration (CRITICAL) ===")]
        [Tooltip("Stiffness must be very high for immediate response")]
        public float driveStiffness = 10000000f; // 10 million for instant response
        
        [Tooltip("Damping prevents oscillation")]
        public float driveDamping = 1000000f; // 1 million for stability
        
        [Tooltip("Force limit must be high")]
        public float driveForceLimit = 1000000f;
        
        [System.Serializable]
        public class JointInfo
        {
            public string name;
            public Transform transform;
            public ArticulationBody body;
            public float currentAngle;
            public float targetAngle;
            public float actualTransformAngle;
            public bool isWorking = false;
        }
        
        [Header("=== Joint Configuration ===")]
        public List<JointInfo> joints = new List<JointInfo>();
        
        [Header("=== Wrist Control ===")]
        public bool enableWristControl = true;
        public float rotationMultiplier = 2f;
        public bool invertX = true;
        
        [Header("=== Physics Diagnostics ===")]
        [SerializeField] private bool physicsSimulationActive;
        [SerializeField] private float timeScale;
        [SerializeField] private float fixedDeltaTime;
        [SerializeField] private int solverIterations;
        [SerializeField] private bool allJointsConfigured;
        
        // Core components
        private ArticulationBody rootBody;
        private bool initialized = false;
        private float lastPhysicsUpdate = 0f;
        
        void Awake()
        {
            // Ensure physics is active IMMEDIATELY
            EnsurePhysicsActive();
        }
        
        void Start()
        {
            StartCoroutine(InitializeWithDelay());
        }
        
        IEnumerator InitializeWithDelay()
        {
            // Wait for physics system to fully initialize
            yield return new WaitForFixedUpdate();
            yield return null;
            
            Initialize();
            
            // Force initial physics update
            ForcePhysicsUpdate();
        }
        
        void EnsurePhysicsActive()
        {
            // CRITICAL: Enable physics simulation
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.LogWarning("[UnifiedPhysics] Enabled Physics.autoSimulation");
            }
            
            // CRITICAL: Ensure time is running
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.LogWarning("[UnifiedPhysics] Set Time.timeScale to 1");
            }
            
            // Set proper physics timestep
            Time.fixedDeltaTime = 0.02f; // 50Hz physics
            
            // Increase solver iterations for stability
            Physics.defaultSolverIterations = 20;
            Physics.defaultSolverVelocityIterations = 20;
            
            Debug.Log("[UnifiedPhysics] Physics system configured and active");
        }
        
        void Initialize()
        {
            Debug.Log("[UnifiedPhysics] === INITIALIZING UNIFIED CONTROLLER ===");
            
            // Get root ArticulationBody
            rootBody = GetComponent<ArticulationBody>();
            if (rootBody == null)
            {
                Debug.LogError("[UnifiedPhysics] No root ArticulationBody found!");
                enabled = false;
                return;
            }
            
            // Ensure root is fixed
            if (rootBody.jointType != ArticulationJointType.FixedJoint)
            {
                rootBody.jointType = ArticulationJointType.FixedJoint;
                Debug.Log("[UnifiedPhysics] Set root to FixedJoint");
            }
            
            // Configure root for maximum responsiveness
            rootBody.solverIterations = 30;
            rootBody.solverVelocityIterations = 20;
            
            // Find all joints
            FindAndConfigureAllJoints();
            
            // Find target
            if (targetTransform == null)
            {
                GameObject target = GameObject.Find("TargetTransform");
                if (target != null)
                    targetTransform = target.transform;
            }
            
            initialized = true;
            allJointsConfigured = true;
            
            Debug.Log($"[UnifiedPhysics] Initialized with {joints.Count} joints");
        }
        
        void FindAndConfigureAllJoints()
        {
            joints.Clear();
            
            // Find all child ArticulationBodies
            ArticulationBody[] allBodies = GetComponentsInChildren<ArticulationBody>();
            
            foreach (var ab in allBodies)
            {
                if (ab == rootBody) continue; // Skip root
                
                if (ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    JointInfo joint = new JointInfo
                    {
                        name = ab.name,
                        transform = ab.transform,
                        body = ab
                    };
                    
                    // Configure the joint for maximum responsiveness
                    ConfigureJointForImmediateResponse(ab);
                    
                    joints.Add(joint);
                    Debug.Log($"[UnifiedPhysics] Configured joint: {ab.name}");
                }
            }
        }
        
        void ConfigureJointForImmediateResponse(ArticulationBody ab)
        {
            // Get current drive
            ArticulationDrive drive = ab.xDrive;
            
            // Set EXTREME stiffness and damping for immediate response
            drive.stiffness = driveStiffness;
            drive.damping = driveDamping;
            drive.forceLimit = driveForceLimit;
            
            // CRITICAL: Use Target mode, not Force mode
            drive.driveType = ArticulationDriveType.Target;
            
            // Remove limits if they're too restrictive
            drive.lowerLimit = -180f;
            drive.upperLimit = 180f;
            
            // Apply the drive
            ab.xDrive = drive;
            
            // Set high solver iterations for this specific body
            ab.solverIterations = 30;
            ab.solverVelocityIterations = 20;
            
            // Set collision detection mode
            ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
            
            // Enable preprocessing
            ab.jointFriction = 0f; // No friction for smooth movement
            
            Debug.Log($"[UnifiedPhysics] {ab.name} configured with S={drive.stiffness} D={drive.damping}");
        }
        
        void FixedUpdate()
        {
            if (!initialized) return;
            
            // Ensure physics stays active
            if (ensurePhysicsActive)
            {
                EnsurePhysicsActive();
            }
            
            // Update diagnostics
            UpdateDiagnostics();
            
            // Apply wrist control
            if (enableWristControl && targetTransform != null)
            {
                ApplyWristControl();
            }
            
            // Apply all joint targets
            ApplyAllJointTargets();
            
            // Force physics update
            ForcePhysicsUpdate();
        }
        
        void ApplyWristControl()
        {
            Vector3 targetEuler = targetTransform.eulerAngles;
            float normalizedX = NormalizeAngle(targetEuler.x);
            float normalizedY = NormalizeAngle(targetEuler.y);
            
            float deltaX = (normalizedX - xBaseline) * rotationMultiplier;
            float deltaY = (normalizedY - yBaseline) * rotationMultiplier;
            
            // Find link4 and link6
            foreach (var joint in joints)
            {
                if (joint.name.ToLower().Contains("link4"))
                {
                    joint.targetAngle = invertX ? -deltaX : deltaX;
                }
                else if (joint.name.ToLower().Contains("link6"))
                {
                    joint.targetAngle = deltaY;
                }
            }
        }
        
        void ApplyAllJointTargets()
        {
            List<float> allTargets = new List<float>();
            
            foreach (var joint in joints)
            {
                if (joint.body != null)
                {
                    // Method 1: Set xDrive target
                    ArticulationDrive drive = joint.body.xDrive;
                    drive.target = joint.targetAngle;
                    joint.body.xDrive = drive;
                    
                    // Method 2: Use SetDriveTarget for immediate update
                    joint.body.SetDriveTarget(ArticulationDriveAxis.X, joint.targetAngle);
                    
                    // Method 3: Also try setting joint position directly
                    if (Mathf.Abs(joint.targetAngle - joint.currentAngle) > 0.1f)
                    {
                        float radians = joint.targetAngle * Mathf.Deg2Rad;
                        joint.body.jointPosition = new ArticulationReducedSpace(radians);
                    }
                    
                    // Update current angle
                    if (joint.body.jointPosition.dofCount > 0)
                    {
                        joint.currentAngle = joint.body.jointPosition[0] * Mathf.Rad2Deg;
                    }
                    
                    // Check actual transform
                    joint.actualTransformAngle = joint.transform.localEulerAngles.x;
                    
                    // Track if it's working
                    joint.isWorking = Mathf.Abs(joint.targetAngle - joint.currentAngle) < 5f;
                    
                    allTargets.Add(joint.targetAngle);
                }
            }
            
            // Method 4: Set all targets at once on root
            if (rootBody != null && allTargets.Count > 0)
            {
                rootBody.SetDriveTargets(allTargets);
            }
        }
        
        void ForcePhysicsUpdate()
        {
            // Method 1: Force a physics simulation step
            Physics.Simulate(Time.fixedDeltaTime);
            
            // Method 2: Wake up the articulation chain
            if (rootBody != null)
            {
                rootBody.WakeUp();
                
                // Method 3: Force root teleport to trigger update
                Vector3 currentPos = rootBody.transform.position;
                Quaternion currentRot = rootBody.transform.rotation;
                rootBody.TeleportRoot(currentPos, currentRot);
            }
            
            // Method 4: Wake up all joints
            foreach (var joint in joints)
            {
                if (joint.body != null)
                {
                    joint.body.WakeUp();
                }
            }
            
            lastPhysicsUpdate = Time.time;
        }
        
        void UpdateDiagnostics()
        {
            physicsSimulationActive = Physics.autoSimulation;
            timeScale = Time.timeScale;
            fixedDeltaTime = Time.fixedDeltaTime;
            solverIterations = Physics.defaultSolverIterations;
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        // Manual test controls
        [Header("=== MANUAL TEST ===")]
        public bool testMode = false;
        [Range(-90f, 90f)]
        public float testLink4 = 0f;
        [Range(-90f, 90f)]
        public float testLink6 = 0f;
        
        void OnValidate()
        {
            if (testMode && Application.isPlaying && initialized)
            {
                foreach (var joint in joints)
                {
                    if (joint.name.ToLower().Contains("link4"))
                    {
                        joint.targetAngle = testLink4;
                    }
                    else if (joint.name.ToLower().Contains("link6"))
                    {
                        joint.targetAngle = testLink6;
                    }
                }
                
                ApplyAllJointTargets();
                ForcePhysicsUpdate();
                
                Debug.Log($"[UnifiedPhysics] TEST: link4={testLink4}° link6={testLink6}°");
            }
        }
        
        [ContextMenu("Force Initialize")]
        public void ForceInitialize()
        {
            EnsurePhysicsActive();
            Initialize();
            ForcePhysicsUpdate();
        }
        
        [ContextMenu("Log Joint Status")]
        public void LogJointStatus()
        {
            Debug.Log("=== UNIFIED PHYSICS STATUS ===");
            Debug.Log($"Physics Active: {Physics.autoSimulation}");
            Debug.Log($"Time Scale: {Time.timeScale}");
            Debug.Log($"Fixed DeltaTime: {Time.fixedDeltaTime}");
            Debug.Log($"Solver Iterations: {Physics.defaultSolverIterations}");
            
            foreach (var joint in joints)
            {
                Debug.Log($"{joint.name}:");
                Debug.Log($"  Target: {joint.targetAngle:F1}°");
                Debug.Log($"  Current: {joint.currentAngle:F1}°");
                Debug.Log($"  Transform: {joint.actualTransformAngle:F1}°");
                Debug.Log($"  Working: {(joint.isWorking ? "✓" : "✗")}");
                
                if (joint.body != null)
                {
                    var drive = joint.body.xDrive;
                    Debug.Log($"  Drive: S={drive.stiffness} D={drive.damping} T={drive.target:F1}°");
                }
            }
            Debug.Log("==============================");
        }
        
        [ContextMenu("Test Physics Chain")]
        public void TestPhysicsChain()
        {
            Debug.Log("[UnifiedPhysics] === TESTING PHYSICS CHAIN ===");
            
            // Find link4
            JointInfo link4 = null;
            foreach (var joint in joints)
            {
                if (joint.name.ToLower().Contains("link4"))
                {
                    link4 = joint;
                    break;
                }
            }
            
            if (link4 != null && link4.body != null)
            {
                Debug.Log($"[UnifiedPhysics] Testing {link4.name}");
                
                // Step 1: Set target
                float testTarget = 30f;
                link4.targetAngle = testTarget;
                Debug.Log($"  1. Set target to {testTarget}°");
                
                // Step 2: Apply to xDrive
                var drive = link4.body.xDrive;
                drive.target = testTarget;
                link4.body.xDrive = drive;
                Debug.Log($"  2. Applied to xDrive.target");
                
                // Step 3: Force physics
                link4.body.SetDriveTarget(ArticulationDriveAxis.X, testTarget);
                Physics.Simulate(0.02f);
                Debug.Log($"  3. Forced physics simulation");
                
                // Step 4: Check result
                float newAngle = link4.body.jointPosition[0] * Mathf.Rad2Deg;
                Debug.Log($"  4. Result: {newAngle:F1}°");
                
                if (Mathf.Abs(newAngle - testTarget) < 5f)
                {
                    Debug.Log("[UnifiedPhysics] ✓ PHYSICS CHAIN WORKING!");
                }
                else
                {
                    Debug.LogError("[UnifiedPhysics] ✗ PHYSICS CHAIN BROKEN!");
                    Debug.Log("  Attempting direct position override...");
                    
                    // Force direct position
                    float radians = testTarget * Mathf.Deg2Rad;
                    link4.body.jointPosition = new ArticulationReducedSpace(radians);
                    link4.body.jointVelocity = new ArticulationReducedSpace(0f);
                    // jointAcceleration setter is obsolete in newer Unity versions
                    // link4.body.jointAcceleration = new ArticulationReducedSpace(0f);
                    link4.body.jointForce = new ArticulationReducedSpace(0f);
                    
                    Physics.Simulate(0.02f);
                    
                    newAngle = link4.body.jointPosition[0] * Mathf.Rad2Deg;
                    Debug.Log($"  Direct override result: {newAngle:F1}°");
                }
            }
        }
        
        [ContextMenu("Apply Maximum Force Settings")]
        public void ApplyMaximumForceSettings()
        {
            driveStiffness = float.MaxValue;
            driveDamping = 10000000f;
            driveForceLimit = float.MaxValue;
            
            foreach (var joint in joints)
            {
                if (joint.body != null)
                {
                    ConfigureJointForImmediateResponse(joint.body);
                }
            }
            
            Debug.Log("[UnifiedPhysics] Applied MAXIMUM force settings!");
        }
    }
}