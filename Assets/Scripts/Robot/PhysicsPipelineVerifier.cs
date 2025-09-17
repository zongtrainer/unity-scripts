using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Verifies and ensures the complete physics pipeline works:
    /// xDrive.target → Physics.Simulate() → Transform update
    /// Specifically for TargetTransform → link4/link6 mapping
    /// </summary>
    public class PhysicsPipelineVerifier : MonoBehaviour
    {
        [Header("=== Pipeline Configuration ===")]
        [SerializeField] private bool enablePipeline = true;
        [SerializeField] private bool forcePhysicsUpdates = true;
        [SerializeField] private int physicsStepsPerFrame = 1;
        
        [Header("=== Target Mapping ===")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private float baseYRotation = 45f;
        [SerializeField] private bool invertXAxis = true;
        
        [Header("=== Robot Joints ===")]
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private ArticulationBody link4Body;
        [SerializeField] private ArticulationBody link6Body;
        
        [Header("=== Drive Configuration ===")]
        [SerializeField] private float driveStiffness = 10000000f;
        [SerializeField] private float driveDamping = 1000000f;
        [SerializeField] private float driveForceLimit = 1000000f;
        
        [Header("=== Pipeline Status ===")]
        [SerializeField] private PipelineStatus status = new PipelineStatus();
        
        [System.Serializable]
        public class PipelineStatus
        {
            [Header("Input")]
            public float targetX;
            public float targetY;
            
            [Header("Mapped Values")]
            public float link4TargetDegrees;
            public float link6TargetDegrees;
            
            [Header("Drive Values")]
            public float link4DriveTarget;
            public float link6DriveTarget;
            
            [Header("Physics Results")]
            public float link4JointAngle;
            public float link6JointAngle;
            
            [Header("Transform Results")]
            public Vector3 link4LocalRotation;
            public Vector3 link6LocalRotation;
            
            [Header("Pipeline Health")]
            public bool inputReceived;
            public bool driveUpdated;
            public bool physicsSimulated;
            public bool transformUpdated;
            public bool pipelineWorking;
        }
        
        private float lastUpdateTime;
        private bool initialized = false;
        
        void Start()
        {
            StartCoroutine(InitializePipeline());
        }
        
        IEnumerator InitializePipeline()
        {
            Debug.Log("[PhysicsPipelineVerifier] Initializing physics pipeline...");
            
            // Ensure physics is enabled
            EnsurePhysicsEnabled();
            
            yield return null;
            
            // Find components
            if (!FindComponents())
            {
                Debug.LogError("[PhysicsPipelineVerifier] Failed to find required components!");
                enabled = false;
                yield break;
            }
            
            yield return null;
            
            // Fix root immovable issue
            FixRootImmovable();
            
            yield return null;
            
            // Configure joints
            ConfigureJoints();
            
            yield return new WaitForFixedUpdate();
            
            // Verify pipeline
            bool pipelineOK = VerifyPipeline();
            
            if (pipelineOK)
            {
                initialized = true;
                Debug.Log("[PhysicsPipelineVerifier] ✅ Pipeline initialized successfully!");
            }
            else
            {
                Debug.LogError("[PhysicsPipelineVerifier] ❌ Pipeline verification failed!");
            }
        }
        
        void EnsurePhysicsEnabled()
        {
            // Global physics settings
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.Log("  Enabled Physics.autoSimulation");
            }
            
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.Log("  Set Time.timeScale to 1");
            }
            
            // Optimal physics rate
            Time.fixedDeltaTime = 0.01f; // 100Hz
            Physics.defaultSolverIterations = 30;
            Physics.defaultSolverVelocityIterations = 15;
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
                    Debug.Log("  Found TargetTransform");
                }
            }
            
            // Find robot
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("rb10_1300e(Clone)");
            
            if (robot == null)
            {
                Debug.LogError("  Robot not found!");
                return false;
            }
            
            // Find ArticulationBodies
            var bodies = robot.GetComponentsInChildren<ArticulationBody>();
            
            foreach (var body in bodies)
            {
                if (body.isRoot)
                {
                    rootBody = body;
                    Debug.Log($"  Found root: {body.name}");
                }
                else if (body.name.ToLower().Contains("link4"))
                {
                    link4Body = body;
                    Debug.Log($"  Found link4: {body.name}");
                }
                else if (body.name.ToLower().Contains("link6"))
                {
                    link6Body = body;
                    Debug.Log($"  Found link6: {body.name}");
                }
            }
            
            return targetTransform != null && rootBody != null && 
                   link4Body != null && link6Body != null;
        }
        
        void FixRootImmovable()
        {
            if (rootBody == null) return;
            
            // CRITICAL: Root must NOT be immovable
            if (rootBody.immovable)
            {
                rootBody.immovable = false;
                Debug.Log("  ✓ Fixed: root.immovable = false");
            }
            
            // Anchor using motion locks instead
            rootBody.linearLockX = ArticulationDofLock.LockedMotion;
            rootBody.linearLockY = ArticulationDofLock.LockedMotion;
            rootBody.linearLockZ = ArticulationDofLock.LockedMotion;
            
            // Disable gravity
            rootBody.useGravity = false;
            
            Debug.Log("  Root configured for physics simulation");
        }
        
        void ConfigureJoints()
        {
            // Configure link4
            if (link4Body != null)
            {
                ConfigureJoint(link4Body, "link4");
            }
            
            // Configure link6
            if (link6Body != null)
            {
                ConfigureJoint(link6Body, "link6");
            }
        }
        
        void ConfigureJoint(ArticulationBody joint, string name)
        {
            // Ensure it's a revolute joint
            if (joint.jointType != ArticulationJointType.RevoluteJoint)
            {
                joint.jointType = ArticulationJointType.RevoluteJoint;
                Debug.Log($"  Changed {name} to RevoluteJoint");
            }
            
            // Configure drive
            var drive = joint.xDrive;
            drive.stiffness = driveStiffness;
            drive.damping = driveDamping;
            drive.forceLimit = driveForceLimit;
            drive.driveType = ArticulationDriveType.Target;
            joint.xDrive = drive;
            
            // Solver iterations
            joint.solverIterations = 30;
            joint.solverVelocityIterations = 15;
            
            Debug.Log($"  Configured {name} drive: S={driveStiffness}, D={driveDamping}");
        }
        
        void Update()
        {
            if (!initialized || !enablePipeline) return;
            
            // Step 1: Read input (TargetTransform rotation)
            ReadInput();
            
            // Step 2: Map to joint angles
            MapToJointAngles();
            
            // Step 3: Set drive targets
            SetDriveTargets();
            
            // Step 4: Force physics update if needed
            if (forcePhysicsUpdates)
            {
                ForcePhysicsUpdate();
            }
            
            // Step 5: Read results
            ReadResults();
            
            // Step 6: Update status
            UpdatePipelineStatus();
        }
        
        void ReadInput()
        {
            if (targetTransform == null) return;
            
            Vector3 rotation = targetTransform.rotation.eulerAngles;
            
            // Normalize angles
            status.targetX = NormalizeAngle(rotation.x);
            status.targetY = NormalizeAngle(rotation.y);
            
            status.inputReceived = true;
        }
        
        void MapToJointAngles()
        {
            // Map X rotation to link4 (with inversion)
            float xNormalized = status.targetX;
            status.link4TargetDegrees = invertXAxis ? -xNormalized : xNormalized;
            
            // Map Y rotation to link6 (offset from base)
            float yNormalized = NormalizeAngle(status.targetY - baseYRotation);
            status.link6TargetDegrees = yNormalized;
        }
        
        void SetDriveTargets()
        {
            // Set link4 drive target
            if (link4Body != null)
            {
                // Method 1: Direct xDrive
                var drive = link4Body.xDrive;
                drive.target = status.link4TargetDegrees;
                link4Body.xDrive = drive;
                
                // Method 2: SetDriveTarget API
                link4Body.SetDriveTarget(ArticulationDriveAxis.X, status.link4TargetDegrees);
                
                status.link4DriveTarget = status.link4TargetDegrees;
            }
            
            // Set link6 drive target
            if (link6Body != null)
            {
                // Method 1: Direct xDrive
                var drive = link6Body.xDrive;
                drive.target = status.link6TargetDegrees;
                link6Body.xDrive = drive;
                
                // Method 2: SetDriveTarget API
                link6Body.SetDriveTarget(ArticulationDriveAxis.X, status.link6TargetDegrees);
                
                status.link6DriveTarget = status.link6TargetDegrees;
            }
            
            status.driveUpdated = true;
        }
        
        void ForcePhysicsUpdate()
        {
            // Multiple physics steps for smoother motion
            for (int i = 0; i < physicsStepsPerFrame; i++)
            {
                Physics.Simulate(Time.fixedDeltaTime);
            }
            
            // TeleportRoot to force update
            if (rootBody != null)
            {
                rootBody.TeleportRoot(rootBody.transform.position, rootBody.transform.rotation);
            }
            
            status.physicsSimulated = true;
        }
        
        void ReadResults()
        {
            // Read joint angles
            if (link4Body != null && link4Body.jointPosition.dofCount > 0)
            {
                status.link4JointAngle = link4Body.jointPosition[0] * Mathf.Rad2Deg;
                status.link4LocalRotation = link4Body.transform.localEulerAngles;
            }
            
            if (link6Body != null && link6Body.jointPosition.dofCount > 0)
            {
                status.link6JointAngle = link6Body.jointPosition[0] * Mathf.Rad2Deg;
                status.link6LocalRotation = link6Body.transform.localEulerAngles;
            }
            
            // Check if transforms updated
            float link4Error = Mathf.Abs(status.link4JointAngle - status.link4TargetDegrees);
            float link6Error = Mathf.Abs(status.link6JointAngle - status.link6TargetDegrees);
            
            status.transformUpdated = (link4Error < 5f && link6Error < 5f);
        }
        
        void UpdatePipelineStatus()
        {
            // Overall pipeline health
            status.pipelineWorking = status.inputReceived && 
                                    status.driveUpdated && 
                                    status.physicsSimulated && 
                                    status.transformUpdated;
            
            // Log status periodically
            if (Time.time - lastUpdateTime > 1f)
            {
                if (!status.pipelineWorking)
                {
                    Debug.LogWarning($"[Pipeline] Status: Input={status.inputReceived}, " +
                                   $"Drive={status.driveUpdated}, Physics={status.physicsSimulated}, " +
                                   $"Transform={status.transformUpdated}");
                }
                lastUpdateTime = Time.time;
            }
        }
        
        bool VerifyPipeline()
        {
            Debug.Log("[PhysicsPipelineVerifier] Verifying pipeline...");
            
            // Test the pipeline
            if (link4Body != null && link6Body != null)
            {
                // Set test targets
                link4Body.SetDriveTarget(ArticulationDriveAxis.X, 10f);
                link6Body.SetDriveTarget(ArticulationDriveAxis.X, 10f);
                
                // Force physics
                Physics.Simulate(0.1f);
                
                // Check results
                float angle4 = link4Body.jointPosition[0] * Mathf.Rad2Deg;
                float angle6 = link6Body.jointPosition[0] * Mathf.Rad2Deg;
                
                // Reset
                link4Body.SetDriveTarget(ArticulationDriveAxis.X, 0f);
                link6Body.SetDriveTarget(ArticulationDriveAxis.X, 0f);
                Physics.Simulate(0.1f);
                
                bool working = (Mathf.Abs(angle4) > 0.1f || Mathf.Abs(angle6) > 0.1f);
                
                if (working)
                {
                    Debug.Log("  ✅ Pipeline verified - joints respond to drive targets!");
                }
                else
                {
                    Debug.LogError("  ❌ Pipeline broken - joints don't respond!");
                }
                
                return working;
            }
            
            return false;
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        [ContextMenu("Test Full Pipeline")]
        public void TestFullPipeline()
        {
            if (!initialized)
            {
                Debug.LogError("Pipeline not initialized!");
                return;
            }
            
            Debug.Log("\n=== TESTING FULL PHYSICS PIPELINE ===");
            
            // Set TargetTransform to test position
            if (targetTransform != null)
            {
                targetTransform.rotation = Quaternion.Euler(30f, baseYRotation + 30f, 0f);
                Debug.Log("Set TargetTransform to (30°, 75°, 0°)");
            }
            
            // Run pipeline
            ReadInput();
            MapToJointAngles();
            SetDriveTargets();
            ForcePhysicsUpdate();
            ReadResults();
            
            // Report results
            Debug.Log($"\nPipeline Results:");
            Debug.Log($"  Input: X={status.targetX:F1}°, Y={status.targetY:F1}°");
            Debug.Log($"  Mapped: L4={status.link4TargetDegrees:F1}°, L6={status.link6TargetDegrees:F1}°");
            Debug.Log($"  Drive: L4={status.link4DriveTarget:F1}°, L6={status.link6DriveTarget:F1}°");
            Debug.Log($"  Joint: L4={status.link4JointAngle:F1}°, L6={status.link6JointAngle:F1}°");
            Debug.Log($"  Transform: L4={status.link4LocalRotation}, L6={status.link6LocalRotation}");
            Debug.Log($"\nPipeline Working: {status.pipelineWorking}");
            
            Debug.Log("=====================================\n");
        }
        
        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !initialized) return;
            
            // Draw pipeline status
            Vector3 pos = transform.position + Vector3.up * 2f;
            
            Gizmos.color = status.pipelineWorking ? Color.green : Color.red;
            Gizmos.DrawWireCube(pos, Vector3.one * 0.2f);
            
            #if UNITY_EDITOR
            string label = status.pipelineWorking ? "Pipeline OK" : "Pipeline BROKEN";
            UnityEditor.Handles.Label(pos + Vector3.up * 0.3f, label);
            #endif
        }
    }
}