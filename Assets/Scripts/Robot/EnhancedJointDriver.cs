using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Enhanced joint driver that ensures ArticulationBody joints respond to xDrive.target changes
    /// Uses multiple techniques to force physics simulation and transform updates
    /// </summary>
    public class EnhancedJointDriver : MonoBehaviour
    {
        [Header("=== Robot Configuration ===")]
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private List<ArticulationBody> jointBodies = new List<ArticulationBody>();
        
        [Header("=== Drive Method ===")]
        [Tooltip("Method to use for setting joint angles")]
        [SerializeField] private DriveMethod driveMethod = DriveMethod.Combined;
        
        [Header("=== Physics Settings ===")]
        [SerializeField] private bool forcePhysicsUpdate = true;
        [SerializeField] private bool useTeleportRoot = true;
        [SerializeField] private bool useSetDriveTarget = true;
        [SerializeField] private int physicsStepsPerUpdate = 1;
        
        [Header("=== Testing ===")]
        [SerializeField] private bool testMode = false;
        [SerializeField] private float testAmplitude = 30f;
        [SerializeField] private float testFrequency = 0.5f;
        
        [Header("=== Debug ===")]
        [SerializeField] private bool showDebugInfo = true;
        [SerializeField] private float[] currentTargets = new float[6];
        [SerializeField] private float[] currentPositions = new float[6];
        
        private float testTime = 0f;
        private bool isInitialized = false;
        
        public enum DriveMethod
        {
            XDriveOnly,        // Only set xDrive.target
            SetDriveTarget,    // Use SetDriveTarget API
            Combined,          // Use both methods
            ForcedUpdate       // Use all methods + physics forcing
        }
        
        void Start()
        {
            StartCoroutine(Initialize());
        }
        
        IEnumerator Initialize()
        {
            Debug.Log("[EnhancedJointDriver] Initializing...");
            
            // Wait for scene to be ready
            yield return new WaitForEndOfFrame();
            
            // Find root if not assigned
            if (rootBody == null)
            {
                rootBody = GetComponentInChildren<ArticulationBody>();
                if (rootBody != null && !rootBody.isRoot)
                {
                    // Find the actual root
                    var allBodies = GetComponentsInChildren<ArticulationBody>();
                    rootBody = allBodies.FirstOrDefault(ab => ab.isRoot);
                }
            }
            
            if (rootBody == null)
            {
                Debug.LogError("[EnhancedJointDriver] No root ArticulationBody found!");
                enabled = false;
                yield break;
            }
            
            // Collect joint bodies
            CollectJointBodies();
            
            // Configure physics
            ConfigurePhysics();
            
            // Configure each joint
            foreach (var joint in jointBodies)
            {
                ConfigureJoint(joint);
            }
            
            isInitialized = true;
            Debug.Log($"[EnhancedJointDriver] Initialized with {jointBodies.Count} joints");
        }
        
        void CollectJointBodies()
        {
            jointBodies.Clear();
            
            // Get all articulation bodies
            var allBodies = rootBody.GetComponentsInChildren<ArticulationBody>();
            
            // Filter for revolute joints (skip root and fixed joints)
            jointBodies = allBodies
                .Where(ab => !ab.isRoot && ab.jointType == ArticulationJointType.RevoluteJoint)
                .OrderBy(ab => ab.name) // Order by name to ensure consistent ordering
                .Take(6) // Maximum 6 DOF robot
                .ToList();
            
            Debug.Log($"[EnhancedJointDriver] Found {jointBodies.Count} revolute joints");
        }
        
        void ConfigurePhysics()
        {
            // Ensure physics is enabled
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.Log("[EnhancedJointDriver] Enabled Physics.autoSimulation");
            }
            
            // Ensure time scale is proper
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.Log("[EnhancedJointDriver] Set Time.timeScale to 1");
            }
            
            // Set physics timestep for smooth operation
            Time.fixedDeltaTime = 0.01f; // 100Hz
            
            // Increase solver iterations
            Physics.defaultSolverIterations = 30;
            Physics.defaultSolverVelocityIterations = 15;
        }
        
        void ConfigureJoint(ArticulationBody joint)
        {
            if (joint == null || joint.jointType != ArticulationJointType.RevoluteJoint) return;
            
            // Get and configure xDrive
            var xDrive = joint.xDrive;
            
            // Set very high stiffness and damping for precise control
            xDrive.stiffness = 10000000f;
            xDrive.damping = 1000000f;
            xDrive.forceLimit = 1000000f;
            
            // IMPORTANT: Use Target drive type for position control
            xDrive.driveType = ArticulationDriveType.Target;
            
            // Apply the drive
            joint.xDrive = xDrive;
            
            // Set solver iterations for this body
            joint.solverIterations = 50;
            joint.solverVelocityIterations = 20;
            
            Debug.Log($"[EnhancedJointDriver] Configured {joint.name} with high-precision drive");
        }
        
        public void SetJointAngles(float[] angles)
        {
            if (!isInitialized)
            {
                Debug.LogWarning("[EnhancedJointDriver] Not initialized yet!");
                return;
            }
            
            for (int i = 0; i < angles.Length && i < jointBodies.Count; i++)
            {
                SetJointAngle(i, angles[i]);
            }
            
            // Force physics update after setting all angles
            if (forcePhysicsUpdate)
            {
                ForcePhysicsStep();
            }
        }
        
        public void SetJointAngle(int jointIndex, float angleDegrees)
        {
            if (jointIndex < 0 || jointIndex >= jointBodies.Count) return;
            
            var joint = jointBodies[jointIndex];
            if (joint == null) return;
            
            // Store target
            currentTargets[jointIndex] = angleDegrees;
            
            switch (driveMethod)
            {
                case DriveMethod.XDriveOnly:
                    SetViaXDrive(joint, angleDegrees);
                    break;
                    
                case DriveMethod.SetDriveTarget:
                    SetViaSetDriveTarget(joint, angleDegrees);
                    break;
                    
                case DriveMethod.Combined:
                    SetViaXDrive(joint, angleDegrees);
                    SetViaSetDriveTarget(joint, angleDegrees);
                    break;
                    
                case DriveMethod.ForcedUpdate:
                    SetViaXDrive(joint, angleDegrees);
                    SetViaSetDriveTarget(joint, angleDegrees);
                    ForcePhysicsStep();
                    break;
            }
            
            if (showDebugInfo)
            {
                Debug.Log($"[EnhancedJointDriver] Set {joint.name} to {angleDegrees:F1}° using {driveMethod}");
            }
        }
        
        void SetViaXDrive(ArticulationBody joint, float angleDegrees)
        {
            var xDrive = joint.xDrive;
            xDrive.target = angleDegrees;
            joint.xDrive = xDrive;
        }
        
        void SetViaSetDriveTarget(ArticulationBody joint, float angleDegrees)
        {
            if (useSetDriveTarget)
            {
                joint.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
            }
        }
        
        void ForcePhysicsStep()
        {
            // Multiple methods to force physics update
            
            // Method 1: Manual physics simulation
            for (int i = 0; i < physicsStepsPerUpdate; i++)
            {
                Physics.Simulate(Time.fixedDeltaTime);
            }
            
            // Method 2: TeleportRoot to force recalculation
            if (useTeleportRoot && rootBody != null)
            {
                rootBody.TeleportRoot(rootBody.transform.position, rootBody.transform.rotation);
            }
        }
        
        void FixedUpdate()
        {
            if (!isInitialized) return;
            
            // Update current positions for debug
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                var joint = jointBodies[i];
                if (joint != null && joint.jointPosition.dofCount > 0)
                {
                    currentPositions[i] = joint.jointPosition[0] * Mathf.Rad2Deg;
                }
            }
            
            // Test mode - sinusoidal motion
            if (testMode)
            {
                testTime += Time.fixedDeltaTime;
                float[] testAngles = new float[6];
                
                for (int i = 0; i < jointBodies.Count && i < 6; i++)
                {
                    // Create sinusoidal motion with different phases for each joint
                    float phase = (i * Mathf.PI * 2f) / 6f;
                    testAngles[i] = Mathf.Sin(testTime * testFrequency * Mathf.PI * 2f + phase) * testAmplitude;
                }
                
                SetJointAngles(testAngles);
            }
        }
        
        [ContextMenu("Test Single Joint")]
        public void TestSingleJoint()
        {
            if (jointBodies.Count > 0)
            {
                SetJointAngle(0, 45f);
                Debug.Log("[EnhancedJointDriver] Set first joint to 45°");
            }
        }
        
        [ContextMenu("Test All Joints")]
        public void TestAllJoints()
        {
            float[] testAngles = { 30f, -30f, 45f, -45f, 60f, -60f };
            SetJointAngles(testAngles);
            Debug.Log("[EnhancedJointDriver] Set all joints to test positions");
        }
        
        [ContextMenu("Reset All Joints")]
        public void ResetAllJoints()
        {
            float[] zeros = new float[6];
            SetJointAngles(zeros);
            Debug.Log("[EnhancedJointDriver] Reset all joints to 0°");
        }
        
        [ContextMenu("Enable Test Mode")]
        public void EnableTestMode()
        {
            testMode = true;
            testTime = 0f;
        }
        
        [ContextMenu("Disable Test Mode")]
        public void DisableTestMode()
        {
            testMode = false;
            ResetAllJoints();
        }
        
        [ContextMenu("Log Joint Status")]
        public void LogJointStatus()
        {
            Debug.Log("=== JOINT STATUS ===");
            for (int i = 0; i < jointBodies.Count && i < 6; i++)
            {
                var joint = jointBodies[i];
                if (joint != null)
                {
                    float target = currentTargets[i];
                    float current = currentPositions[i];
                    float error = Mathf.Abs(target - current);
                    
                    Debug.Log($"{joint.name}: Target={target:F1}°, Current={current:F1}°, Error={error:F2}°");
                }
            }
            Debug.Log("====================");
        }
    }
}