using UnityEngine;
using System.Collections.Generic;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Proper ArticulationBody physics controller for RB10 robot
    /// Ensures xDrive.target → physics simulation → Transform update works correctly
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class RB10PhysicsController : MonoBehaviour
    {
        [Header("=== PHYSICS DIAGNOSTICS ===")]
        [SerializeField] private bool showDiagnostics = true;
        [SerializeField] private bool verboseLogging = false;
        
        [Header("=== Target Control ===")]
        public Transform targetTransform;
        [SerializeField] private float yBaseline = 45f;
        [SerializeField] private float xBaseline = 0f;
        
        [System.Serializable]
        public class JointConfig
        {
            public string name;
            public ArticulationBody articulationBody;
            public float minLimit = -180f;
            public float maxLimit = 180f;
            public float currentAngle;
            public float targetAngle;
            public float actualAngle;
            public bool isConfigured = false;
        }
        
        [Header("=== Joint Configuration ===")]
        public List<JointConfig> joints = new List<JointConfig>();
        
        [Header("=== Drive Settings (CRITICAL) ===")]
        [Tooltip("Higher = faster response")]
        public float driveStiffness = 100000f;
        
        [Tooltip("Higher = less oscillation")]
        public float driveDamping = 10000f;
        
        [Tooltip("Maximum force to apply")]
        public float driveForceLimit = 10000f;
        
        [Tooltip("Target or Force mode")]
        public ArticulationDriveType driveType = ArticulationDriveType.Target;
        
        [Header("=== Wrist Control ===")]
        public bool enableWristControl = true;
        public float rotationMultiplier = 2f;
        public bool invertX = true;
        
        [Header("=== Physics Status ===")]
        [SerializeField] private bool physicsActive = false;
        [SerializeField] private float physicsTimeScale;
        [SerializeField] private bool autoSimulation;
        [SerializeField] private int solverIterations;
        [SerializeField] private int solverVelocityIterations;
        
        // Root ArticulationBody
        private ArticulationBody rootBody;
        private bool initialized = false;
        
        void Start()
        {
            InitializePhysics();
        }
        
        void InitializePhysics()
        {
            Debug.Log("[RB10Physics] === INITIALIZING PHYSICS CONTROLLER ===");
            
            // Check physics settings
            CheckPhysicsSettings();
            
            // Get root ArticulationBody
            rootBody = GetComponent<ArticulationBody>();
            if (rootBody == null)
            {
                Debug.LogError("[RB10Physics] No ArticulationBody on root! Adding one...");
                rootBody = gameObject.AddComponent<ArticulationBody>();
                rootBody.jointType = ArticulationJointType.FixedJoint;
            }
            
            // Find all child ArticulationBodies
            FindAllJoints();
            
            // Configure all joints
            ConfigureAllJoints();
            
            // Find target
            if (targetTransform == null)
            {
                GameObject target = GameObject.Find("TargetTransform");
                if (target != null)
                    targetTransform = target.transform;
            }
            
            initialized = true;
            Debug.Log($"[RB10Physics] Initialized with {joints.Count} joints");
        }
        
        void CheckPhysicsSettings()
        {
            physicsTimeScale = Time.fixedDeltaTime;
            autoSimulation = Physics.autoSimulation;
            solverIterations = Physics.defaultSolverIterations;
            solverVelocityIterations = Physics.defaultSolverVelocityIterations;
            
            Debug.Log($"[RB10Physics] Physics Settings:");
            Debug.Log($"  - Time.fixedDeltaTime: {Time.fixedDeltaTime}");
            Debug.Log($"  - Physics.autoSimulation: {Physics.autoSimulation}");
            Debug.Log($"  - Solver Iterations: {solverIterations}");
            Debug.Log($"  - Time.timeScale: {Time.timeScale}");
            
            if (!Physics.autoSimulation)
            {
                Debug.LogWarning("[RB10Physics] Physics.autoSimulation is OFF! Enabling...");
                Physics.autoSimulation = true;
            }
            
            if (Time.timeScale == 0)
            {
                Debug.LogWarning("[RB10Physics] Time.timeScale is 0! Setting to 1...");
                Time.timeScale = 1f;
            }
            
            physicsActive = true;
        }
        
        void FindAllJoints()
        {
            joints.Clear();
            
            // Find joints in order
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                Transform linkTransform = FindDeepChild(transform, linkName);
                
                if (linkTransform != null)
                {
                    ArticulationBody ab = linkTransform.GetComponent<ArticulationBody>();
                    if (ab == null)
                    {
                        Debug.LogWarning($"[RB10Physics] {linkName} has no ArticulationBody! Adding...");
                        ab = linkTransform.gameObject.AddComponent<ArticulationBody>();
                        ab.jointType = ArticulationJointType.RevoluteJoint;
                        ab.anchorRotation = Quaternion.identity;
                    }
                    
                    JointConfig config = new JointConfig
                    {
                        name = linkName,
                        articulationBody = ab
                    };
                    
                    joints.Add(config);
                    Debug.Log($"[RB10Physics] Found {linkName} with ArticulationBody");
                }
                else
                {
                    Debug.LogWarning($"[RB10Physics] Could not find {linkName}");
                }
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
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
        
        void ConfigureAllJoints()
        {
            foreach (var joint in joints)
            {
                ConfigureJoint(joint);
            }
        }
        
        void ConfigureJoint(JointConfig joint)
        {
            if (joint.articulationBody == null) return;
            
            ArticulationBody ab = joint.articulationBody;
            
            // Ensure it's a revolute joint
            if (ab.jointType != ArticulationJointType.RevoluteJoint &&
                ab.jointType != ArticulationJointType.FixedJoint)
            {
                ab.jointType = ArticulationJointType.RevoluteJoint;
            }
            
            if (ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                // Configure X drive (primary rotation axis)
                ArticulationDrive xDrive = ab.xDrive;
                
                // Set drive parameters
                xDrive.stiffness = driveStiffness;
                xDrive.damping = driveDamping;
                xDrive.forceLimit = driveForceLimit;
                xDrive.driveType = driveType;
                
                // Set limits
                xDrive.lowerLimit = joint.minLimit;
                xDrive.upperLimit = joint.maxLimit;
                
                // Apply configuration
                ab.xDrive = xDrive;
                
                // Set solver iterations for this body
                ab.solverIterations = 20;
                ab.solverVelocityIterations = 10;
                
                // Enable collision detection
                ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
                
                joint.isConfigured = true;
                
                Debug.Log($"[RB10Physics] Configured {joint.name}:");
                Debug.Log($"  - Stiffness: {xDrive.stiffness}");
                Debug.Log($"  - Damping: {xDrive.damping}");
                Debug.Log($"  - Force Limit: {xDrive.forceLimit}");
                Debug.Log($"  - Drive Type: {xDrive.driveType}");
            }
        }
        
        void FixedUpdate()
        {
            if (!initialized || !physicsActive) return;
            
            // Update joint angles
            UpdateJointAngles();
            
            // Apply wrist control if enabled
            if (enableWristControl && targetTransform != null)
            {
                ApplyWristControl();
            }
            
            // Apply all targets
            ApplyAllTargets();
            
            // Log diagnostics
            if (showDiagnostics && Time.frameCount % 30 == 0)
            {
                LogDiagnostics();
            }
        }
        
        void UpdateJointAngles()
        {
            foreach (var joint in joints)
            {
                if (joint.articulationBody != null && 
                    joint.articulationBody.jointType == ArticulationJointType.RevoluteJoint)
                {
                    // Read current angle from ArticulationBody
                    if (joint.articulationBody.jointPosition.dofCount > 0)
                    {
                        joint.currentAngle = joint.articulationBody.jointPosition[0] * Mathf.Rad2Deg;
                    }
                    
                    // Read actual transform angle
                    joint.actualAngle = joint.articulationBody.transform.localEulerAngles.x;
                }
            }
        }
        
        void ApplyWristControl()
        {
            Vector3 targetEuler = targetTransform.eulerAngles;
            float normalizedX = NormalizeAngle(targetEuler.x);
            float normalizedY = NormalizeAngle(targetEuler.y);
            
            float deltaX = (normalizedX - xBaseline) * rotationMultiplier;
            float deltaY = (normalizedY - yBaseline) * rotationMultiplier;
            
            // Apply to link4 (index 3)
            if (joints.Count > 3)
            {
                joints[3].targetAngle = invertX ? -deltaX : deltaX;
            }
            
            // Apply to link6 (index 5)
            if (joints.Count > 5)
            {
                joints[5].targetAngle = deltaY;
            }
        }
        
        void ApplyAllTargets()
        {
            foreach (var joint in joints)
            {
                if (joint.articulationBody != null && 
                    joint.articulationBody.jointType == ArticulationJointType.RevoluteJoint)
                {
                    ApplyTargetToJoint(joint);
                }
            }
            
            // Force physics update
            if (rootBody != null)
            {
                // This forces the entire articulation chain to update
                rootBody.SetDriveTargets(new List<float>());
            }
        }
        
        void ApplyTargetToJoint(JointConfig joint)
        {
            ArticulationBody ab = joint.articulationBody;
            
            // Get current drive
            ArticulationDrive drive = ab.xDrive;
            
            // Ensure drive is configured
            if (drive.stiffness == 0)
            {
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.driveType = driveType;
            }
            
            // Set target
            drive.target = joint.targetAngle;
            
            // Apply drive
            ab.xDrive = drive;
            
            // Also use SetDriveTarget for immediate update
            ab.SetDriveTarget(ArticulationDriveAxis.X, joint.targetAngle);
            
            if (verboseLogging)
            {
                Debug.Log($"[RB10Physics] {joint.name}: Target={joint.targetAngle:F1}° Current={joint.currentAngle:F1}°");
            }
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void LogDiagnostics()
        {
            Debug.Log("[RB10Physics] === DIAGNOSTICS ===");
            foreach (var joint in joints)
            {
                if (joint.isConfigured)
                {
                    float error = Mathf.Abs(joint.targetAngle - joint.currentAngle);
                    string status = error < 1f ? "✓" : "✗";
                    Debug.Log($"{status} {joint.name}: Target={joint.targetAngle:F1}° Current={joint.currentAngle:F1}° Error={error:F1}°");
                }
            }
        }
        
        // Manual control for testing
        [Header("=== MANUAL TEST ===")]
        public bool testMode = false;
        [Range(-90f, 90f)]
        public float testAngle = 0f;
        [Range(0, 5)]
        public int testJointIndex = 0;
        
        void OnValidate()
        {
            if (testMode && Application.isPlaying && initialized)
            {
                if (testJointIndex < joints.Count)
                {
                    joints[testJointIndex].targetAngle = testAngle;
                    Debug.Log($"[RB10Physics] TEST: Setting {joints[testJointIndex].name} to {testAngle}°");
                }
            }
        }
        
        [ContextMenu("Reinitialize")]
        public void Reinitialize()
        {
            InitializePhysics();
        }
        
        [ContextMenu("Force Physics Update")]
        public void ForcePhysicsUpdate()
        {
            if (rootBody != null)
            {
                // Force immediate physics simulation
                Physics.Simulate(Time.fixedDeltaTime);
                Debug.Log("[RB10Physics] Forced physics simulation step");
            }
        }
        
        [ContextMenu("Log Joint Status")]
        public void LogJointStatus()
        {
            Debug.Log("=== RB10 Physics Controller Status ===");
            Debug.Log($"Initialized: {initialized}");
            Debug.Log($"Physics Active: {physicsActive}");
            Debug.Log($"Time.timeScale: {Time.timeScale}");
            Debug.Log($"Physics.autoSimulation: {Physics.autoSimulation}");
            Debug.Log($"Drive Settings: Stiffness={driveStiffness} Damping={driveDamping} Force={driveForceLimit}");
            
            foreach (var joint in joints)
            {
                if (joint.articulationBody != null)
                {
                    var drive = joint.articulationBody.xDrive;
                    Debug.Log($"{joint.name}:");
                    Debug.Log($"  - Configured: {joint.isConfigured}");
                    Debug.Log($"  - Target: {joint.targetAngle:F1}°");
                    Debug.Log($"  - Current: {joint.currentAngle:F1}°");
                    Debug.Log($"  - Transform: {joint.actualAngle:F1}°");
                    Debug.Log($"  - Drive Target: {drive.target:F1}°");
                }
            }
            Debug.Log("=====================================");
        }
        
        [ContextMenu("Increase Drive Stiffness")]
        public void IncreaseDriveStiffness()
        {
            driveStiffness *= 2f;
            driveDamping *= 2f;
            ConfigureAllJoints();
            Debug.Log($"[RB10Physics] Increased stiffness to {driveStiffness}");
        }
        
        [ContextMenu("Test All Joints +30°")]
        public void TestAllJointsPlus30()
        {
            foreach (var joint in joints)
            {
                joint.targetAngle = 30f;
            }
            Debug.Log("[RB10Physics] Set all joints to +30°");
        }
    }
}