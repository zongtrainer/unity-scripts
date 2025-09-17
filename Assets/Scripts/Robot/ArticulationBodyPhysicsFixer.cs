using UnityEngine;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Fixes ArticulationBody physics issues and ensures proper simulation
    /// Run this ONCE to fix all ArticulationBody settings
    /// </summary>
    public class ArticulationBodyPhysicsFixer : MonoBehaviour
    {
        [Header("=== Auto Fix Settings ===")]
        public bool autoFixOnStart = true;
        public bool continuousMonitoring = true;
        
        [Header("=== Optimal Drive Settings ===")]
        public float optimalStiffness = 1000000f;
        public float optimalDamping = 100000f;
        public float optimalForceLimit = 100000f;
        
        [Header("=== Status ===")]
        [SerializeField] private int jointsFixed = 0;
        [SerializeField] private bool physicsEnabled = false;
        [SerializeField] private float currentTimeScale;
        
        void Start()
        {
            if (autoFixOnStart)
            {
                StartCoroutine(FixAllPhysics());
            }
        }
        
        IEnumerator FixAllPhysics()
        {
            Debug.Log("[PhysicsFixer] === STARTING PHYSICS FIX ===");
            
            // Step 1: Fix global physics settings
            FixGlobalPhysics();
            yield return null;
            
            // Step 2: Find and fix all ArticulationBodies
            FixAllArticulationBodies();
            yield return null;
            
            // Step 3: Test physics
            TestPhysics();
            yield return null;
            
            Debug.Log("[PhysicsFixer] === PHYSICS FIX COMPLETE ===");
            Debug.Log($"[PhysicsFixer] Fixed {jointsFixed} joints");
            
            if (continuousMonitoring)
            {
                StartCoroutine(MonitorPhysics());
            }
        }
        
        void FixGlobalPhysics()
        {
            Debug.Log("[PhysicsFixer] Fixing global physics settings...");
            
            // Enable physics simulation
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.LogWarning("[PhysicsFixer] Enabled Physics.autoSimulation");
            }
            
            // Fix time scale
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.LogWarning("[PhysicsFixer] Set Time.timeScale to 1");
            }
            
            // Set proper physics timestep
            if (Time.fixedDeltaTime > 0.02f)
            {
                Time.fixedDeltaTime = 0.02f;
                Debug.Log("[PhysicsFixer] Set fixedDeltaTime to 0.02");
            }
            
            // Increase solver iterations
            if (Physics.defaultSolverIterations < 10)
            {
                Physics.defaultSolverIterations = 10;
                Physics.defaultSolverVelocityIterations = 10;
                Debug.Log("[PhysicsFixer] Increased solver iterations to 10");
            }
            
            physicsEnabled = true;
            currentTimeScale = Time.timeScale;
            
            Debug.Log("[PhysicsFixer] Global physics settings fixed");
        }
        
        void FixAllArticulationBodies()
        {
            Debug.Log("[PhysicsFixer] Finding and fixing all ArticulationBodies...");
            
            ArticulationBody[] allBodies = FindObjectsOfType<ArticulationBody>();
            jointsFixed = 0;
            
            foreach (ArticulationBody ab in allBodies)
            {
                if (FixArticulationBody(ab))
                {
                    jointsFixed++;
                }
            }
            
            Debug.Log($"[PhysicsFixer] Found and fixed {jointsFixed} ArticulationBodies");
        }
        
        bool FixArticulationBody(ArticulationBody ab)
        {
            if (ab == null) return false;
            
            bool wasFixed = false;
            
            // Check if this is a link that should be revolute but is fixed
            string linkName = ab.name.ToLower();
            if ((linkName.Contains("link4") || linkName.Contains("link6")) && 
                ab.jointType == ArticulationJointType.FixedJoint)
            {
                Debug.LogWarning($"[PhysicsFixer] {ab.name} is incorrectly set to Fixed! Changing to RevoluteJoint...");
                ab.jointType = ArticulationJointType.RevoluteJoint;
                wasFixed = true;
            }
            
            // Fix revolute joints
            if (ab.jointType == ArticulationJointType.RevoluteJoint)
            {
                ArticulationDrive xDrive = ab.xDrive;
                
                // Check if drive needs fixing
                if (xDrive.stiffness < 1000f || xDrive.damping < 100f)
                {
                    Debug.Log($"[PhysicsFixer] Fixing {ab.name} - Old: S={xDrive.stiffness} D={xDrive.damping}");
                    
                    // Apply optimal settings
                    xDrive.stiffness = optimalStiffness;
                    xDrive.damping = optimalDamping;
                    xDrive.forceLimit = optimalForceLimit;
                    
                    // Ensure target mode
                    xDrive.driveType = ArticulationDriveType.Target;
                    
                    // Apply the fixed drive
                    ab.xDrive = xDrive;
                    
                    // Also fix Y and Z drives if they exist
                    if (ab.linearLockX == ArticulationDofLock.FreeMotion)
                    {
                        var yDrive = ab.yDrive;
                        yDrive.stiffness = optimalStiffness;
                        yDrive.damping = optimalDamping;
                        yDrive.forceLimit = optimalForceLimit;
                        ab.yDrive = yDrive;
                    }
                    
                    // Increase solver iterations for this body
                    ab.solverIterations = 20;
                    ab.solverVelocityIterations = 10;
                    
                    Debug.Log($"[PhysicsFixer] Fixed {ab.name} - New: S={xDrive.stiffness} D={xDrive.damping}");
                    wasFixed = true;
                }
                
                // Ensure proper collision detection
                if (ab.collisionDetectionMode != CollisionDetectionMode.Discrete)
                {
                    ab.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    wasFixed = true;
                }
            }
            
            return wasFixed;
        }
        
        void TestPhysics()
        {
            Debug.Log("[PhysicsFixer] Testing physics...");
            
            // Find a test joint
            ArticulationBody testBody = null;
            ArticulationBody[] bodies = FindObjectsOfType<ArticulationBody>();
            
            foreach (var ab in bodies)
            {
                if (ab.jointType == ArticulationJointType.RevoluteJoint && ab.name.Contains("link"))
                {
                    testBody = ab;
                    break;
                }
            }
            
            if (testBody != null)
            {
                // Store original target
                float originalTarget = testBody.xDrive.target;
                
                // Set test target
                var drive = testBody.xDrive;
                drive.target = 30f;
                testBody.xDrive = drive;
                
                // Force physics step
                Physics.Simulate(Time.fixedDeltaTime);
                
                // Check if it moved
                float newAngle = testBody.jointPosition[0] * Mathf.Rad2Deg;
                
                if (Mathf.Abs(newAngle - originalTarget) > 0.1f)
                {
                    Debug.Log($"[PhysicsFixer] ✓ Physics test PASSED - {testBody.name} moved to {newAngle:F1}°");
                }
                else
                {
                    Debug.LogWarning($"[PhysicsFixer] ✗ Physics test FAILED - {testBody.name} didn't move");
                }
                
                // Restore original
                drive.target = originalTarget;
                testBody.xDrive = drive;
            }
        }
        
        IEnumerator MonitorPhysics()
        {
            while (continuousMonitoring)
            {
                yield return new WaitForSeconds(1f);
                
                // Check if physics is still enabled
                if (!Physics.autoSimulation)
                {
                    Debug.LogWarning("[PhysicsFixer] Physics was disabled! Re-enabling...");
                    Physics.autoSimulation = true;
                }
                
                if (Time.timeScale <= 0)
                {
                    Debug.LogWarning("[PhysicsFixer] TimeScale was 0! Resetting...");
                    Time.timeScale = 1f;
                }
                
                currentTimeScale = Time.timeScale;
            }
        }
        
        [ContextMenu("Manual Fix All Physics")]
        public void ManualFixAll()
        {
            FixGlobalPhysics();
            FixAllArticulationBodies();
            TestPhysics();
        }
        
        [ContextMenu("Test Single Joint Movement")]
        public void TestSingleJoint()
        {
            ArticulationBody[] bodies = FindObjectsOfType<ArticulationBody>();
            
            foreach (var ab in bodies)
            {
                if (ab.name.Contains("link4"))
                {
                    Debug.Log($"[PhysicsFixer] Testing {ab.name}...");
                    
                    // Get current position
                    float current = ab.jointPosition[0] * Mathf.Rad2Deg;
                    Debug.Log($"  Current position: {current:F1}°");
                    
                    // Set new target
                    var drive = ab.xDrive;
                    float newTarget = current + 30f;
                    drive.target = newTarget;
                    ab.xDrive = drive;
                    
                    Debug.Log($"  Set target to: {newTarget:F1}°");
                    Debug.Log($"  Drive settings: S={drive.stiffness} D={drive.damping} F={drive.forceLimit}");
                    
                    // Force update
                    ab.SetDriveTarget(ArticulationDriveAxis.X, newTarget);
                    
                    break;
                }
            }
        }
        
        [ContextMenu("Force Physics Step")]
        public void ForcePhysicsStep()
        {
            Physics.Simulate(Time.fixedDeltaTime);
            Debug.Log("[PhysicsFixer] Forced one physics simulation step");
        }
        
        [ContextMenu("Log Physics Status")]
        public void LogPhysicsStatus()
        {
            Debug.Log("=== PHYSICS STATUS ===");
            Debug.Log($"Physics.autoSimulation: {Physics.autoSimulation}");
            Debug.Log($"Time.timeScale: {Time.timeScale}");
            Debug.Log($"Time.fixedDeltaTime: {Time.fixedDeltaTime}");
            Debug.Log($"Solver Iterations: {Physics.defaultSolverIterations}");
            Debug.Log($"Solver Velocity Iterations: {Physics.defaultSolverVelocityIterations}");
            
            ArticulationBody[] bodies = FindObjectsOfType<ArticulationBody>();
            Debug.Log($"Total ArticulationBodies: {bodies.Length}");
            
            foreach (var ab in bodies)
            {
                if (ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    var drive = ab.xDrive;
                    float currentAngle = ab.jointPosition.dofCount > 0 ? ab.jointPosition[0] * Mathf.Rad2Deg : 0;
                    Debug.Log($"{ab.name}: S={drive.stiffness} D={drive.damping} Target={drive.target:F1}° Current={currentAngle:F1}°");
                }
            }
            Debug.Log("====================");
        }
    }
}