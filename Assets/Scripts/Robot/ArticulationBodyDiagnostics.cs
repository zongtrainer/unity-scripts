using UnityEngine;
using System.Collections.Generic;
using System.Text;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Comprehensive diagnostics for ArticulationBody physics chain
    /// Identifies exactly why xDrive.target → Transform updates aren't working
    /// </summary>
    public class ArticulationBodyDiagnostics : MonoBehaviour
    {
        [Header("=== Diagnostics Settings ===")]
        public bool runDiagnostics = false;
        public bool continuousMonitoring = false;
        public float monitorInterval = 1f;
        
        [Header("=== Test Settings ===")]
        public bool runPhysicsTest = false;
        public float testAngle = 30f;
        
        [Header("=== Diagnostic Results ===")]
        [TextArea(10, 20)]
        public string diagnosticReport = "Click 'Run Diagnostics' in context menu";
        
        [System.Serializable]
        public class JointDiagnostics
        {
            public string name;
            public bool hasArticulationBody;
            public bool isRevoluteJoint;
            public bool driveConfigured;
            public bool physicsWorking;
            public float targetAngle;
            public float currentAngle;
            public float transformAngle;
            public float angleError;
            public string status;
        }
        
        public List<JointDiagnostics> jointDiagnostics = new List<JointDiagnostics>();
        
        private float nextMonitorTime = 0f;
        private ArticulationBody rootBody;
        
        void Start()
        {
            rootBody = GetComponent<ArticulationBody>();
            if (runDiagnostics)
            {
                RunCompleteDiagnostics();
            }
        }
        
        void Update()
        {
            if (continuousMonitoring && Time.time > nextMonitorTime)
            {
                nextMonitorTime = Time.time + monitorInterval;
                RunCompleteDiagnostics();
            }
            
            if (runPhysicsTest)
            {
                runPhysicsTest = false;
                TestPhysicsChain();
            }
        }
        
        [ContextMenu("Run Complete Diagnostics")]
        public void RunCompleteDiagnostics()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== ARTICULATION BODY DIAGNOSTICS ===");
            report.AppendLine($"Time: {System.DateTime.Now:HH:mm:ss.fff}");
            report.AppendLine();
            
            // Check global physics
            report.AppendLine("GLOBAL PHYSICS:");
            bool physicsOK = CheckGlobalPhysics(report);
            report.AppendLine();
            
            // Check root configuration
            report.AppendLine("ROOT CONFIGURATION:");
            bool rootOK = CheckRootConfiguration(report);
            report.AppendLine();
            
            // Check all joints
            report.AppendLine("JOINT ANALYSIS:");
            bool jointsOK = CheckAllJoints(report);
            report.AppendLine();
            
            // Identify issues
            report.AppendLine("ISSUE IDENTIFICATION:");
            IdentifyIssues(report, physicsOK, rootOK, jointsOK);
            report.AppendLine();
            
            // Provide solutions
            report.AppendLine("RECOMMENDED SOLUTIONS:");
            ProvideSolutions(report, physicsOK, rootOK, jointsOK);
            
            diagnosticReport = report.ToString();
            Debug.Log(diagnosticReport);
        }
        
        bool CheckGlobalPhysics(StringBuilder report)
        {
            bool allOK = true;
            
            // Check auto simulation
            if (Physics.autoSimulation)
            {
                report.AppendLine("✓ Physics.autoSimulation = true");
            }
            else
            {
                report.AppendLine("✗ Physics.autoSimulation = FALSE (CRITICAL!)");
                allOK = false;
            }
            
            // Check time scale
            if (Time.timeScale > 0)
            {
                report.AppendLine($"✓ Time.timeScale = {Time.timeScale}");
            }
            else
            {
                report.AppendLine($"✗ Time.timeScale = {Time.timeScale} (CRITICAL!)");
                allOK = false;
            }
            
            // Check fixed delta time
            report.AppendLine($"  Time.fixedDeltaTime = {Time.fixedDeltaTime} ({1f/Time.fixedDeltaTime:F0} Hz)");
            
            // Check solver iterations
            if (Physics.defaultSolverIterations >= 6)
            {
                report.AppendLine($"✓ Solver iterations = {Physics.defaultSolverIterations}");
            }
            else
            {
                report.AppendLine($"⚠ Solver iterations = {Physics.defaultSolverIterations} (low)");
            }
            
            return allOK;
        }
        
        bool CheckRootConfiguration(StringBuilder report)
        {
            if (rootBody == null)
            {
                report.AppendLine("✗ No ArticulationBody on root!");
                return false;
            }
            
            bool allOK = true;
            
            // Check joint type
            if (rootBody.jointType == ArticulationJointType.FixedJoint)
            {
                report.AppendLine("✓ Root is FixedJoint");
            }
            else
            {
                report.AppendLine($"✗ Root is {rootBody.jointType} (should be FixedJoint)");
                allOK = false;
            }
            
            // Check immovable
            if (rootBody.immovable)
            {
                report.AppendLine("✓ Root is immovable");
            }
            else
            {
                report.AppendLine("⚠ Root is movable");
            }
            
            // Check solver iterations
            report.AppendLine($"  Root solver iterations: {rootBody.solverIterations}");
            report.AppendLine($"  Root velocity iterations: {rootBody.solverVelocityIterations}");
            
            return allOK;
        }
        
        bool CheckAllJoints(StringBuilder report)
        {
            jointDiagnostics.Clear();
            bool allOK = true;
            
            ArticulationBody[] bodies = GetComponentsInChildren<ArticulationBody>();
            
            foreach (var ab in bodies)
            {
                if (ab == rootBody) continue;
                
                JointDiagnostics diag = new JointDiagnostics();
                diag.name = ab.name;
                diag.hasArticulationBody = true;
                
                // Check joint type
                diag.isRevoluteJoint = (ab.jointType == ArticulationJointType.RevoluteJoint);
                
                if (diag.isRevoluteJoint)
                {
                    // Check drive configuration
                    var drive = ab.xDrive;
                    diag.driveConfigured = (drive.stiffness > 0 && drive.damping > 0);
                    
                    // Get angles
                    diag.targetAngle = drive.target;
                    if (ab.jointPosition.dofCount > 0)
                    {
                        diag.currentAngle = ab.jointPosition[0] * Mathf.Rad2Deg;
                    }
                    diag.transformAngle = ab.transform.localEulerAngles.x;
                    
                    // Calculate error
                    diag.angleError = Mathf.Abs(diag.targetAngle - diag.currentAngle);
                    
                    // Check if physics is working
                    diag.physicsWorking = (diag.angleError < 5f);
                    
                    // Set status
                    if (!diag.driveConfigured)
                    {
                        diag.status = "DRIVE NOT CONFIGURED";
                        allOK = false;
                    }
                    else if (!diag.physicsWorking)
                    {
                        diag.status = "PHYSICS NOT RESPONDING";
                        allOK = false;
                    }
                    else
                    {
                        diag.status = "OK";
                    }
                    
                    // Report
                    string status = diag.physicsWorking ? "✓" : "✗";
                    report.AppendLine($"{status} {ab.name}:");
                    report.AppendLine($"    Target: {diag.targetAngle:F1}° | Current: {diag.currentAngle:F1}° | Error: {diag.angleError:F1}°");
                    report.AppendLine($"    Drive: S={drive.stiffness:E1} D={drive.damping:E1} F={drive.forceLimit:E1}");
                    report.AppendLine($"    Status: {diag.status}");
                }
                else
                {
                    report.AppendLine($"  {ab.name}: {ab.jointType} (skipped)");
                }
                
                jointDiagnostics.Add(diag);
            }
            
            return allOK;
        }
        
        void IdentifyIssues(StringBuilder report, bool physicsOK, bool rootOK, bool jointsOK)
        {
            List<string> issues = new List<string>();
            
            if (!physicsOK)
            {
                issues.Add("CRITICAL: Global physics is not properly configured");
                if (!Physics.autoSimulation)
                    issues.Add("  - Physics.autoSimulation is disabled");
                if (Time.timeScale <= 0)
                    issues.Add("  - Time.timeScale is 0 or negative");
            }
            
            if (!rootOK)
            {
                issues.Add("CRITICAL: Root ArticulationBody is not properly configured");
            }
            
            if (!jointsOK)
            {
                issues.Add("CRITICAL: Joint physics chain is broken");
                
                foreach (var diag in jointDiagnostics)
                {
                    if (!diag.physicsWorking && diag.isRevoluteJoint)
                    {
                        if (!diag.driveConfigured)
                        {
                            issues.Add($"  - {diag.name}: Drive not configured (stiffness/damping = 0)");
                        }
                        else if (diag.angleError > 5f)
                        {
                            issues.Add($"  - {diag.name}: Physics not responding (error = {diag.angleError:F1}°)");
                        }
                    }
                }
            }
            
            if (issues.Count == 0)
            {
                report.AppendLine("✓ No critical issues detected");
            }
            else
            {
                foreach (var issue in issues)
                {
                    report.AppendLine(issue);
                }
            }
        }
        
        void ProvideSolutions(StringBuilder report, bool physicsOK, bool rootOK, bool jointsOK)
        {
            if (!physicsOK)
            {
                report.AppendLine("1. Enable physics simulation:");
                report.AppendLine("   Physics.autoSimulation = true;");
                report.AppendLine("   Time.timeScale = 1f;");
            }
            
            if (!rootOK)
            {
                report.AppendLine("2. Fix root ArticulationBody:");
                report.AppendLine("   root.jointType = ArticulationJointType.FixedJoint;");
                report.AppendLine("   root.immovable = true;");
            }
            
            if (!jointsOK)
            {
                report.AppendLine("3. Fix joint drives:");
                report.AppendLine("   drive.stiffness = 10000000f; // Very high");
                report.AppendLine("   drive.damping = 1000000f;    // High");
                report.AppendLine("   drive.forceLimit = 1000000f; // High");
                report.AppendLine("   drive.driveType = ArticulationDriveType.Target;");
                report.AppendLine("");
                report.AppendLine("4. Force physics update:");
                report.AppendLine("   body.SetDriveTarget(ArticulationDriveAxis.X, angle);");
                report.AppendLine("   Physics.Simulate(Time.fixedDeltaTime);");
                report.AppendLine("   root.TeleportRoot(position, rotation);");
            }
            
            if (physicsOK && rootOK && jointsOK)
            {
                report.AppendLine("✓ All systems operational");
                report.AppendLine("  If still not working, try:");
                report.AppendLine("  - Increase drive stiffness to maximum (float.MaxValue)");
                report.AppendLine("  - Call Physics.Simulate() after setting targets");
                report.AppendLine("  - Use jointPosition direct assignment for immediate response");
            }
        }
        
        [ContextMenu("Test Physics Chain")]
        public void TestPhysicsChain()
        {
            Debug.Log("=== TESTING PHYSICS CHAIN ===");
            
            // Find a test joint
            ArticulationBody testBody = null;
            foreach (var ab in GetComponentsInChildren<ArticulationBody>())
            {
                if (ab != rootBody && ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    if (ab.name.ToLower().Contains("link4") || ab.name.ToLower().Contains("link6"))
                    {
                        testBody = ab;
                        break;
                    }
                }
            }
            
            if (testBody == null)
            {
                Debug.LogError("No suitable test joint found!");
                return;
            }
            
            Debug.Log($"Testing {testBody.name}...");
            
            // Store original
            float original = testBody.xDrive.target;
            
            // Test sequence
            Debug.Log("1. Setting xDrive.target to " + testAngle);
            var drive = testBody.xDrive;
            drive.target = testAngle;
            testBody.xDrive = drive;
            
            Debug.Log("2. Calling SetDriveTarget");
            testBody.SetDriveTarget(ArticulationDriveAxis.X, testAngle);
            
            Debug.Log("3. Forcing Physics.Simulate");
            Physics.Simulate(Time.fixedDeltaTime);
            
            // Check result
            float newAngle = 0f;
            if (testBody.jointPosition.dofCount > 0)
            {
                newAngle = testBody.jointPosition[0] * Mathf.Rad2Deg;
            }
            
            Debug.Log($"4. Result: {newAngle:F1}° (target was {testAngle:F1}°)");
            
            if (Mathf.Abs(newAngle - testAngle) < 5f)
            {
                Debug.Log("✓ PHYSICS CHAIN IS WORKING!");
            }
            else
            {
                Debug.LogError("✗ PHYSICS CHAIN IS BROKEN!");
                Debug.Log("Attempting direct position set...");
                
                float radians = testAngle * Mathf.Deg2Rad;
                testBody.jointPosition = new ArticulationReducedSpace(radians);
                
                Physics.Simulate(Time.fixedDeltaTime);
                
                newAngle = testBody.jointPosition[0] * Mathf.Rad2Deg;
                Debug.Log($"Direct set result: {newAngle:F1}°");
            }
            
            // Restore
            drive.target = original;
            testBody.xDrive = drive;
        }
        
        [ContextMenu("Apply Emergency Fix")]
        public void ApplyEmergencyFix()
        {
            Debug.Log("=== APPLYING EMERGENCY FIX ===");
            
            // Fix global physics
            Physics.autoSimulation = true;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            Physics.defaultSolverIterations = 20;
            Physics.defaultSolverVelocityIterations = 20;
            Debug.Log("✓ Fixed global physics");
            
            // Fix root
            if (rootBody != null)
            {
                rootBody.jointType = ArticulationJointType.FixedJoint;
                rootBody.immovable = true;
                rootBody.solverIterations = 30;
                rootBody.solverVelocityIterations = 20;
                Debug.Log("✓ Fixed root ArticulationBody");
            }
            
            // Fix all joints
            foreach (var ab in GetComponentsInChildren<ArticulationBody>())
            {
                if (ab == rootBody) continue;
                
                if (ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    var drive = ab.xDrive;
                    drive.stiffness = 10000000f;
                    drive.damping = 1000000f;
                    drive.forceLimit = 1000000f;
                    drive.driveType = ArticulationDriveType.Target;
                    ab.xDrive = drive;
                    
                    ab.solverIterations = 20;
                    ab.solverVelocityIterations = 10;
                    
                    Debug.Log($"✓ Fixed {ab.name}");
                }
            }
            
            Debug.Log("=== EMERGENCY FIX COMPLETE ===");
            Debug.Log("Now run 'Test Physics Chain' to verify");
        }
    }
}