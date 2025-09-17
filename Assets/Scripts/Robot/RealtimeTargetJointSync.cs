using UnityEngine;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Realtime synchronization between TargetTransform rotation and robot joints
    /// Optimized for immediate response with physics simulation
    /// </summary>
    [RequireComponent(typeof(ArticulationBody))]
    public class RealtimeTargetJointSync : MonoBehaviour
    {
        [Header("=== Core References ===")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private ArticulationBody rootArticulation;
        
        [Header("=== Joint References ===")]
        [SerializeField] private ArticulationBody[] jointBodies;
        [SerializeField] private ArticulationBody link4Joint; // Joint index 3
        [SerializeField] private ArticulationBody link6Joint; // Joint index 5
        
        [Header("=== Rotation Mapping ===")]
        [Tooltip("Base Y rotation offset for TargetTransform")]
        [SerializeField] private float baseYRotation = 45f;
        
        [Tooltip("Invert X axis mapping to link4")]
        [SerializeField] private bool invertXAxis = true;
        
        [Tooltip("Scaling factors")]
        [SerializeField] private float xToLink4Scale = 1f;
        [SerializeField] private float yToLink6Scale = 1f;
        
        [Header("=== Physics Optimization ===")]
        [SerializeField] private bool immediateMode = true;
        [SerializeField] private float physicsUpdateRate = 100f; // Hz
        
        [Header("=== Drive Configuration ===")]
        [SerializeField] private float jointStiffness = 10000000f;
        [SerializeField] private float jointDamping = 1000000f;
        [SerializeField] private float jointForceLimit = 10000000f;
        
        [Header("=== Debug Display ===")]
        [SerializeField] private bool showDebug = true;
        [SerializeField] private DebugInfo debugInfo = new DebugInfo();
        
        [System.Serializable]
        public class DebugInfo
        {
            public float targetX;
            public float targetY;
            public float link4Target;
            public float link6Target;
            public float link4Actual;
            public float link6Actual;
            public float link4Error;
            public float link6Error;
            public bool physicsActive;
        }
        
        private bool initialized = false;
        private float lastPhysicsTime = 0f;
        private Vector3 lastTargetRotation;
        
        void Awake()
        {
            // Get root articulation body
            rootArticulation = GetComponent<ArticulationBody>();
            if (rootArticulation == null)
            {
                rootArticulation = GetComponentInParent<ArticulationBody>();
            }
        }
        
        void Start()
        {
            StartCoroutine(InitializeSystem());
        }
        
        IEnumerator InitializeSystem()
        {
            Debug.Log("[RealtimeTargetJointSync] Starting initialization...");
            
            // Step 1: Ensure physics is properly configured
            ConfigurePhysicsSystem();
            yield return new WaitForFixedUpdate();
            
            // Step 2: Find and configure components
            FindComponents();
            yield return null;
            
            // Step 3: Configure all joints
            ConfigureAllJoints();
            yield return new WaitForFixedUpdate();
            
            // Step 4: Verify setup
            if (VerifySetup())
            {
                initialized = true;
                Debug.Log("[RealtimeTargetJointSync] ✓ Initialization complete!");
            }
            else
            {
                Debug.LogError("[RealtimeTargetJointSync] ✗ Initialization failed!");
                enabled = false;
            }
        }
        
        void ConfigurePhysicsSystem()
        {
            // Ensure physics simulation is enabled
            Physics.autoSimulation = true;
            
            // Ensure time is running
            if (Time.timeScale <= 0) Time.timeScale = 1f;
            
            // Set optimal physics timestep
            Time.fixedDeltaTime = 1f / physicsUpdateRate;
            
            // Increase solver iterations for stability
            Physics.defaultSolverIterations = 50;
            Physics.defaultSolverVelocityIterations = 20;
            
            Debug.Log($"[RealtimeTargetJointSync] Physics configured: {physicsUpdateRate}Hz, dt={Time.fixedDeltaTime:F4}");
        }
        
        void FindComponents()
        {
            // Find TargetTransform if not assigned
            if (targetTransform == null)
            {
                GameObject target = GameObject.Find("TargetTransform");
                if (target != null)
                {
                    targetTransform = target.transform;
                    Debug.Log("[RealtimeTargetJointSync] Found TargetTransform");
                }
            }
            
            // Find robot joints if not assigned
            if (jointBodies == null || jointBodies.Length == 0)
            {
                jointBodies = GetComponentsInChildren<ArticulationBody>();
                Debug.Log($"[RealtimeTargetJointSync] Found {jointBodies.Length} joints");
            }
            
            // Find specific joints
            foreach (var joint in jointBodies)
            {
                if (joint.isRoot) continue;
                
                string jointName = joint.name.ToLower();
                
                if (jointName.Contains("link4") || jointName.Contains("joint4"))
                {
                    link4Joint = joint;
                    Debug.Log($"[RealtimeTargetJointSync] Found link4: {joint.name}");
                }
                else if (jointName.Contains("link6") || jointName.Contains("joint6"))
                {
                    link6Joint = joint;
                    Debug.Log($"[RealtimeTargetJointSync] Found link6: {joint.name}");
                }
            }
            
            // Alternative: use indices if not found by name
            if (link4Joint == null && jointBodies.Length > 4)
            {
                // Skip root, so joint 4 is at index 4
                for (int i = 3; i < jointBodies.Length && i <= 4; i++)
                {
                    if (!jointBodies[i].isRoot && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        link4Joint = jointBodies[i];
                        Debug.Log($"[RealtimeTargetJointSync] Assigned link4 by index: {jointBodies[i].name}");
                        break;
                    }
                }
            }
            
            if (link6Joint == null && jointBodies.Length > 6)
            {
                // Skip root, so joint 6 is at index 6
                for (int i = 5; i < jointBodies.Length && i <= 6; i++)
                {
                    if (!jointBodies[i].isRoot && jointBodies[i].jointType == ArticulationJointType.RevoluteJoint)
                    {
                        link6Joint = jointBodies[i];
                        Debug.Log($"[RealtimeTargetJointSync] Assigned link6 by index: {jointBodies[i].name}");
                        break;
                    }
                }
            }
        }
        
        void ConfigureAllJoints()
        {
            // Configure link4
            if (link4Joint != null)
            {
                ConfigureJoint(link4Joint);
            }
            
            // Configure link6
            if (link6Joint != null)
            {
                ConfigureJoint(link6Joint);
            }
        }
        
        void ConfigureJoint(ArticulationBody joint)
        {
            if (joint == null || joint.isRoot) return;
            
            // Configure xDrive for high responsiveness
            var drive = joint.xDrive;
            drive.stiffness = jointStiffness;
            drive.damping = jointDamping;
            drive.forceLimit = jointForceLimit;
            drive.driveType = ArticulationDriveType.Target;
            joint.xDrive = drive;
            
            // Configure solver
            joint.solverIterations = 100;
            joint.solverVelocityIterations = 50;
            
            // Disable gravity for joints
            joint.useGravity = false;
            
            Debug.Log($"[RealtimeTargetJointSync] Configured {joint.name}: S={jointStiffness}, D={jointDamping}");
        }
        
        bool VerifySetup()
        {
            if (targetTransform == null)
            {
                Debug.LogError("[RealtimeTargetJointSync] TargetTransform not found!");
                return false;
            }
            
            if (link4Joint == null || link6Joint == null)
            {
                Debug.LogError("[RealtimeTargetJointSync] Required joints not found!");
                return false;
            }
            
            debugInfo.physicsActive = Physics.autoSimulation;
            
            return true;
        }
        
        void Update()
        {
            if (!initialized || targetTransform == null) return;
            
            // Get current target rotation
            Vector3 currentRotation = targetTransform.rotation.eulerAngles;
            
            // Only update if rotation changed
            if (Vector3.Distance(currentRotation, lastTargetRotation) > 0.01f)
            {
                ProcessRotationMapping(currentRotation);
                lastTargetRotation = currentRotation;
            }
        }
        
        void ProcessRotationMapping(Vector3 targetRotation)
        {
            // Normalize angles
            float xRotation = NormalizeAngle(targetRotation.x);
            float yRotation = NormalizeAngle(targetRotation.y - baseYRotation);
            
            debugInfo.targetX = xRotation;
            debugInfo.targetY = yRotation;
            
            // Map X rotation to link4 (with inversion)
            float link4Angle = xRotation * xToLink4Scale;
            if (invertXAxis) link4Angle = -link4Angle;
            
            // Map Y rotation to link6
            float link6Angle = yRotation * yToLink6Scale;
            
            debugInfo.link4Target = link4Angle;
            debugInfo.link6Target = link6Angle;
            
            // Apply to joints immediately
            SetJointTarget(link4Joint, link4Angle);
            SetJointTarget(link6Joint, link6Angle);
            
            // Force immediate physics update if enabled
            if (immediateMode)
            {
                ForceImmediateUpdate();
            }
        }
        
        void SetJointTarget(ArticulationBody joint, float targetDegrees)
        {
            if (joint == null) return;
            
            // Method 1: Direct xDrive update
            var drive = joint.xDrive;
            drive.target = targetDegrees;
            joint.xDrive = drive;
            
            // Method 2: SetDriveTarget API
            joint.SetDriveTarget(ArticulationDriveAxis.X, targetDegrees);
        }
        
        void ForceImmediateUpdate()
        {
            // Force a physics simulation step
            Physics.Simulate(Time.fixedDeltaTime);
            
            // Force ArticulationBody update
            if (rootArticulation != null)
            {
                rootArticulation.TeleportRoot(
                    rootArticulation.transform.position,
                    rootArticulation.transform.rotation
                );
            }
        }
        
        void FixedUpdate()
        {
            if (!initialized) return;
            
            // Update debug info
            UpdateDebugInfo();
            
            // Log status periodically
            if (showDebug && Time.time - lastPhysicsTime > 1f)
            {
                LogStatus();
                lastPhysicsTime = Time.time;
            }
        }
        
        void UpdateDebugInfo()
        {
            if (link4Joint != null && link4Joint.jointPosition.dofCount > 0)
            {
                debugInfo.link4Actual = link4Joint.jointPosition[0] * Mathf.Rad2Deg;
                debugInfo.link4Error = Mathf.Abs(debugInfo.link4Target - debugInfo.link4Actual);
            }
            
            if (link6Joint != null && link6Joint.jointPosition.dofCount > 0)
            {
                debugInfo.link6Actual = link6Joint.jointPosition[0] * Mathf.Rad2Deg;
                debugInfo.link6Error = Mathf.Abs(debugInfo.link6Target - debugInfo.link6Actual);
            }
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void LogStatus()
        {
            if (!showDebug) return;
            
            Debug.Log($"[RealtimeTargetJointSync] Target(X:{debugInfo.targetX:F1}°, Y:{debugInfo.targetY:F1}°) → " +
                     $"L4(T:{debugInfo.link4Target:F1}°, A:{debugInfo.link4Actual:F1}°, E:{debugInfo.link4Error:F2}°) " +
                     $"L6(T:{debugInfo.link6Target:F1}°, A:{debugInfo.link6Actual:F1}°, E:{debugInfo.link6Error:F2}°)");
        }
        
        [ContextMenu("Test Target Rotation")]
        public void TestTargetRotation()
        {
            if (targetTransform == null) return;
            
            // Test rotation sequence
            StartCoroutine(TestSequence());
        }
        
        IEnumerator TestSequence()
        {
            Debug.Log("[RealtimeTargetJointSync] Starting test sequence...");
            
            // Reset to default
            targetTransform.rotation = Quaternion.Euler(0, baseYRotation, 0);
            yield return new WaitForSeconds(1f);
            
            // Test X rotation (link4)
            targetTransform.rotation = Quaternion.Euler(30, baseYRotation, 0);
            Debug.Log("Test: X=30°");
            yield return new WaitForSeconds(2f);
            
            targetTransform.rotation = Quaternion.Euler(-30, baseYRotation, 0);
            Debug.Log("Test: X=-30°");
            yield return new WaitForSeconds(2f);
            
            // Test Y rotation (link6)
            targetTransform.rotation = Quaternion.Euler(0, baseYRotation + 30, 0);
            Debug.Log("Test: Y=+30° from base");
            yield return new WaitForSeconds(2f);
            
            targetTransform.rotation = Quaternion.Euler(0, baseYRotation - 30, 0);
            Debug.Log("Test: Y=-30° from base");
            yield return new WaitForSeconds(2f);
            
            // Reset
            targetTransform.rotation = Quaternion.Euler(0, baseYRotation, 0);
            Debug.Log("[RealtimeTargetJointSync] Test sequence complete");
        }
    }
}