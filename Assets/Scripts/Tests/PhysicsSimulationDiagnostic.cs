using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SmartTeaching.Tests
{
    /// <summary>
    /// Comprehensive diagnostic tool for ArticulationBody physics simulation
    /// Identifies and fixes issues preventing xDrive.target → Transform updates
    /// </summary>
    public class PhysicsSimulationDiagnostic : MonoBehaviour
    {
        [Header("=== Diagnostic Settings ===")]
        [SerializeField] private bool runDiagnosticOnStart = true;
        [SerializeField] private bool autoFixIssues = true;
        [SerializeField] private bool continuousMonitoring = false;
        [SerializeField] private float monitoringInterval = 0.5f;
        
        [Header("=== Robot Reference ===")]
        [SerializeField] private GameObject robotObject;
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private List<ArticulationBody> allJoints = new List<ArticulationBody>();
        
        [Header("=== Critical Joints ===")]
        [SerializeField] private ArticulationBody link4Body;
        [SerializeField] private ArticulationBody link6Body;
        
        [Header("=== Diagnostic Results ===")]
        [SerializeField] private DiagnosticReport report = new DiagnosticReport();
        
        [System.Serializable]
        public class DiagnosticReport
        {
            [Header("Physics System")]
            public bool physicsAutoSimulation;
            public float timeScale;
            public float fixedDeltaTime;
            public int solverIterations;
            
            [Header("Root Issues")]
            public bool rootFound;
            public bool rootIsImmovable;
            public bool rootHasGravity;
            public string rootIssues = "";
            
            [Header("Joint Issues")]
            public int totalJoints;
            public int fixedJoints;
            public int revoluteJoints;
            public List<JointIssue> jointIssues = new List<JointIssue>();
            
            [Header("Component Conflicts")]
            public List<ComponentConflict> conflicts = new List<ComponentConflict>();
            
            [Header("Critical Problems")]
            public List<string> criticalProblems = new List<string>();
            
            [Header("Overall Status")]
            public bool allSystemsOperational;
            public int issueCount;
            public int fixedCount;
        }
        
        [System.Serializable]
        public class JointIssue
        {
            public string jointName;
            public string issue;
            public bool isFixed;
        }
        
        [System.Serializable]
        public class ComponentConflict
        {
            public string componentName;
            public string conflict;
            public bool resolved;
        }
        
        void Start()
        {
            if (runDiagnosticOnStart)
            {
                RunCompleteDiagnostic();
            }
            
            if (continuousMonitoring)
            {
                InvokeRepeating(nameof(MonitorPhysics), monitoringInterval, monitoringInterval);
            }
        }
        
        [ContextMenu("Run Complete Diagnostic")]
        public void RunCompleteDiagnostic()
        {
            Debug.Log("\n========== PHYSICS SIMULATION DIAGNOSTIC ==========\n");
            
            // Clear previous report
            report = new DiagnosticReport();
            
            // Step 1: Check global physics
            CheckGlobalPhysics();
            
            // Step 2: Find and check robot
            FindRobotComponents();
            
            // Step 3: Check root ArticulationBody
            CheckRootArticulationBody();
            
            // Step 4: Check all joints
            CheckAllJoints();
            
            // Step 5: Check for conflicting components
            CheckConflictingComponents();
            
            // Step 6: Apply fixes if enabled
            if (autoFixIssues)
            {
                ApplyFixes();
            }
            
            // Step 7: Generate final report
            GenerateFinalReport();
        }
        
        void CheckGlobalPhysics()
        {
            Debug.Log("[DIAGNOSTIC] Checking global physics settings...");
            
            report.physicsAutoSimulation = Physics.autoSimulation;
            report.timeScale = Time.timeScale;
            report.fixedDeltaTime = Time.fixedDeltaTime;
            report.solverIterations = Physics.defaultSolverIterations;
            
            if (!Physics.autoSimulation)
            {
                report.criticalProblems.Add("❌ CRITICAL: Physics.autoSimulation is FALSE!");
                if (autoFixIssues)
                {
                    Physics.autoSimulation = true;
                    Debug.Log("  ✓ Fixed: Enabled Physics.autoSimulation");
                }
            }
            else
            {
                Debug.Log("  ✓ Physics.autoSimulation is enabled");
            }
            
            if (Time.timeScale <= 0)
            {
                report.criticalProblems.Add($"❌ CRITICAL: Time.timeScale is {Time.timeScale}!");
                if (autoFixIssues)
                {
                    Time.timeScale = 1f;
                    Debug.Log("  ✓ Fixed: Set Time.timeScale to 1");
                }
            }
            else
            {
                Debug.Log($"  ✓ Time.timeScale is {Time.timeScale}");
            }
            
            if (Time.fixedDeltaTime > 0.02f)
            {
                Debug.LogWarning($"  ⚠ Time.fixedDeltaTime is {Time.fixedDeltaTime} (may cause slow physics)");
                if (autoFixIssues)
                {
                    Time.fixedDeltaTime = 0.01f;
                    Debug.Log("  ✓ Optimized: Set fixedDeltaTime to 0.01");
                }
            }
        }
        
        void FindRobotComponents()
        {
            Debug.Log("[DIAGNOSTIC] Finding robot components...");
            
            if (robotObject == null)
            {
                robotObject = GameObject.Find("rb10_1300e");
                if (robotObject == null)
                {
                    robotObject = GameObject.Find("rb10_1300e(Clone)");
                }
            }
            
            if (robotObject == null)
            {
                report.criticalProblems.Add("❌ CRITICAL: Robot object not found!");
                return;
            }
            
            // Find all ArticulationBodies
            allJoints = robotObject.GetComponentsInChildren<ArticulationBody>().ToList();
            report.totalJoints = allJoints.Count;
            
            // Find root
            rootBody = allJoints.FirstOrDefault(ab => ab.isRoot);
            report.rootFound = rootBody != null;
            
            if (rootBody == null)
            {
                report.criticalProblems.Add("❌ CRITICAL: Root ArticulationBody not found!");
                return;
            }
            
            // Find critical joints
            foreach (var joint in allJoints)
            {
                if (joint.name.ToLower().Contains("link4"))
                {
                    link4Body = joint;
                    Debug.Log($"  Found link4: {joint.name}");
                }
                else if (joint.name.ToLower().Contains("link6"))
                {
                    link6Body = joint;
                    Debug.Log($"  Found link6: {joint.name}");
                }
            }
            
            Debug.Log($"  Found {allJoints.Count} ArticulationBodies");
        }
        
        void CheckRootArticulationBody()
        {
            if (rootBody == null) return;
            
            Debug.Log("[DIAGNOSTIC] Checking root ArticulationBody...");
            
            report.rootIsImmovable = rootBody.immovable;
            report.rootHasGravity = rootBody.useGravity;
            
            // CRITICAL: Check if root is immovable (blocks entire hierarchy!)
            if (rootBody.immovable)
            {
                report.criticalProblems.Add("❌ CRITICAL: Root is immovable! This blocks ALL physics!");
                report.rootIssues = "Root set to immovable - blocking entire hierarchy movement";
                
                if (autoFixIssues)
                {
                    rootBody.immovable = false;
                    Debug.Log("  ✓ Fixed: Set root.immovable to false");
                    report.fixedCount++;
                    
                    // Anchor root using joint limits instead
                    rootBody.linearLockX = ArticulationDofLock.LockedMotion;
                    rootBody.linearLockY = ArticulationDofLock.LockedMotion;
                    rootBody.linearLockZ = ArticulationDofLock.LockedMotion;
                    Debug.Log("  ✓ Applied linear locks to keep root in place");
                }
            }
            else
            {
                Debug.Log("  ✓ Root is movable");
            }
            
            // Check if root has unnecessary gravity
            if (rootBody.useGravity)
            {
                Debug.LogWarning("  ⚠ Root has gravity enabled (may cause instability)");
                if (autoFixIssues)
                {
                    rootBody.useGravity = false;
                    Debug.Log("  ✓ Fixed: Disabled gravity on root");
                    report.fixedCount++;
                }
            }
        }
        
        void CheckAllJoints()
        {
            if (allJoints == null || allJoints.Count == 0) return;
            
            Debug.Log("[DIAGNOSTIC] Checking all joints...");
            
            report.fixedJoints = 0;
            report.revoluteJoints = 0;
            
            foreach (var joint in allJoints)
            {
                if (joint.isRoot) continue;
                
                // Count joint types
                if (joint.jointType == ArticulationJointType.FixedJoint)
                {
                    report.fixedJoints++;
                    
                    // Check if this is link4 or link6 (should NOT be fixed!)
                    if (joint == link4Body || joint == link6Body)
                    {
                        var issue = new JointIssue
                        {
                            jointName = joint.name,
                            issue = "Critical joint is Fixed type!",
                            isFixed = false
                        };
                        report.jointIssues.Add(issue);
                        report.criticalProblems.Add($"❌ CRITICAL: {joint.name} is Fixed!");
                        
                        if (autoFixIssues)
                        {
                            joint.jointType = ArticulationJointType.RevoluteJoint;
                            ConfigureRevoluteJoint(joint);
                            issue.isFixed = true;
                            report.fixedCount++;
                            Debug.Log($"  ✓ Fixed: Changed {joint.name} to RevoluteJoint");
                        }
                    }
                }
                else if (joint.jointType == ArticulationJointType.RevoluteJoint)
                {
                    report.revoluteJoints++;
                    
                    // Check drive configuration
                    var drive = joint.xDrive;
                    if (drive.stiffness < 1000000f || drive.damping < 100000f)
                    {
                        var issue = new JointIssue
                        {
                            jointName = joint.name,
                            issue = $"Low drive values: S={drive.stiffness}, D={drive.damping}",
                            isFixed = false
                        };
                        report.jointIssues.Add(issue);
                        
                        if (autoFixIssues)
                        {
                            drive.stiffness = 10000000f;
                            drive.damping = 1000000f;
                            drive.forceLimit = 1000000f;
                            drive.driveType = ArticulationDriveType.Target;
                            joint.xDrive = drive;
                            issue.isFixed = true;
                            report.fixedCount++;
                            Debug.Log($"  ✓ Fixed drive settings for {joint.name}");
                        }
                    }
                }
            }
            
            Debug.Log($"  Joint counts: {report.revoluteJoints} revolute, {report.fixedJoints} fixed");
        }
        
        void CheckConflictingComponents()
        {
            if (robotObject == null) return;
            
            Debug.Log("[DIAGNOSTIC] Checking for conflicting components...");
            
            // Check for Rigidbody components (conflict with ArticulationBody)
            var rigidbodies = robotObject.GetComponentsInChildren<Rigidbody>();
            foreach (var rb in rigidbodies)
            {
                if (rb.isKinematic)
                {
                    var conflict = new ComponentConflict
                    {
                        componentName = $"Rigidbody on {rb.gameObject.name}",
                        conflict = "isKinematic=true blocks physics!",
                        resolved = false
                    };
                    report.conflicts.Add(conflict);
                    report.criticalProblems.Add($"❌ Rigidbody.isKinematic on {rb.gameObject.name}");
                    
                    if (autoFixIssues)
                    {
                        rb.isKinematic = false;
                        conflict.resolved = true;
                        report.fixedCount++;
                        Debug.Log($"  ✓ Fixed: Set isKinematic to false on {rb.gameObject.name}");
                    }
                }
            }
            
            // Check for scripts that might interfere
            var allScripts = robotObject.GetComponentsInChildren<MonoBehaviour>();
            foreach (var script in allScripts)
            {
                string scriptName = script.GetType().Name;
                
                // Known problematic scripts
                if (scriptName == "RobotPhysicsController" || 
                    scriptName == "ArticulationPhysicsManager")
                {
                    Debug.LogWarning($"  ⚠ Found {scriptName} - may set immovable=true");
                    report.conflicts.Add(new ComponentConflict
                    {
                        componentName = scriptName,
                        conflict = "May set root.immovable=true",
                        resolved = false
                    });
                }
            }
        }
        
        void ConfigureRevoluteJoint(ArticulationBody joint)
        {
            // Configure as revolute joint with proper settings
            joint.jointType = ArticulationJointType.RevoluteJoint;
            joint.anchorPosition = Vector3.zero;
            joint.anchorRotation = Quaternion.identity;
            
            // Set joint axis (X-axis rotation)
            joint.linearLockX = ArticulationDofLock.LockedMotion;
            joint.linearLockY = ArticulationDofLock.LockedMotion;
            joint.linearLockZ = ArticulationDofLock.LockedMotion;
            joint.swingYLock = ArticulationDofLock.LockedMotion;
            joint.swingZLock = ArticulationDofLock.LockedMotion;
            joint.twistLock = ArticulationDofLock.FreeMotion;
            
            // Configure drive
            var drive = joint.xDrive;
            drive.stiffness = 10000000f;
            drive.damping = 1000000f;
            drive.forceLimit = 1000000f;
            drive.driveType = ArticulationDriveType.Target;
            joint.xDrive = drive;
            
            // Set solver iterations
            joint.solverIterations = 50;
            joint.solverVelocityIterations = 20;
        }
        
        void ApplyFixes()
        {
            Debug.Log("[DIAGNOSTIC] Applying fixes...");
            
            report.issueCount = report.criticalProblems.Count + 
                              report.jointIssues.Count + 
                              report.conflicts.Count;
            
            // Force physics step to apply changes
            if (report.fixedCount > 0)
            {
                Physics.Simulate(Time.fixedDeltaTime);
                Debug.Log($"  Applied {report.fixedCount} fixes and forced physics update");
            }
        }
        
        void GenerateFinalReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("\n========== DIAGNOSTIC REPORT ==========");
            
            // Critical problems
            if (report.criticalProblems.Count > 0)
            {
                sb.AppendLine("\n❌ CRITICAL PROBLEMS:");
                foreach (var problem in report.criticalProblems)
                {
                    sb.AppendLine($"  {problem}");
                }
            }
            else
            {
                sb.AppendLine("\n✅ No critical problems found!");
            }
            
            // System status
            sb.AppendLine($"\n📊 SYSTEM STATUS:");
            sb.AppendLine($"  Physics.autoSimulation: {report.physicsAutoSimulation}");
            sb.AppendLine($"  Time.timeScale: {report.timeScale}");
            sb.AppendLine($"  Time.fixedDeltaTime: {report.fixedDeltaTime}");
            sb.AppendLine($"  Solver iterations: {report.solverIterations}");
            
            // Robot status
            sb.AppendLine($"\n🤖 ROBOT STATUS:");
            sb.AppendLine($"  Total joints: {report.totalJoints}");
            sb.AppendLine($"  Revolute joints: {report.revoluteJoints}");
            sb.AppendLine($"  Fixed joints: {report.fixedJoints}");
            sb.AppendLine($"  Root found: {report.rootFound}");
            sb.AppendLine($"  Root immovable: {report.rootIsImmovable}");
            
            // Issues fixed
            if (autoFixIssues && report.fixedCount > 0)
            {
                sb.AppendLine($"\n✓ FIXES APPLIED: {report.fixedCount}");
            }
            
            // Overall status
            report.allSystemsOperational = report.criticalProblems.Count == 0 && 
                                          report.physicsAutoSimulation && 
                                          !report.rootIsImmovable;
            
            if (report.allSystemsOperational)
            {
                sb.AppendLine("\n✅✅✅ ALL SYSTEMS OPERATIONAL ✅✅✅");
                sb.AppendLine("Physics simulation pipeline should now work correctly!");
            }
            else
            {
                sb.AppendLine("\n⚠️⚠️⚠️ ISSUES REMAIN - Manual intervention required ⚠️⚠️⚠️");
            }
            
            sb.AppendLine("=====================================\n");
            
            Debug.Log(sb.ToString());
        }
        
        void MonitorPhysics()
        {
            // Quick monitoring check
            if (rootBody != null && rootBody.immovable)
            {
                Debug.LogError("[MONITOR] Root became immovable again!");
                if (autoFixIssues)
                {
                    rootBody.immovable = false;
                    Debug.Log("[MONITOR] Auto-fixed: Set root.immovable to false");
                }
            }
            
            // Check critical joints
            if (link4Body != null && link4Body.jointType == ArticulationJointType.FixedJoint)
            {
                Debug.LogError("[MONITOR] link4 became Fixed!");
                if (autoFixIssues)
                {
                    link4Body.jointType = ArticulationJointType.RevoluteJoint;
                    ConfigureRevoluteJoint(link4Body);
                    Debug.Log("[MONITOR] Auto-fixed: link4 back to RevoluteJoint");
                }
            }
            
            if (link6Body != null && link6Body.jointType == ArticulationJointType.FixedJoint)
            {
                Debug.LogError("[MONITOR] link6 became Fixed!");
                if (autoFixIssues)
                {
                    link6Body.jointType = ArticulationJointType.RevoluteJoint;
                    ConfigureRevoluteJoint(link6Body);
                    Debug.Log("[MONITOR] Auto-fixed: link6 back to RevoluteJoint");
                }
            }
        }
        
        [ContextMenu("Test Physics Pipeline")]
        public void TestPhysicsPipeline()
        {
            if (link4Body == null || link6Body == null)
            {
                Debug.LogError("Critical joints not found!");
                return;
            }
            
            Debug.Log("\n=== TESTING PHYSICS PIPELINE ===");
            
            // Test setting xDrive.target
            float testAngle = 30f;
            
            Debug.Log($"Setting link4.xDrive.target to {testAngle}°...");
            link4Body.SetDriveTarget(ArticulationDriveAxis.X, testAngle);
            
            Debug.Log($"Setting link6.xDrive.target to {testAngle}°...");
            link6Body.SetDriveTarget(ArticulationDriveAxis.X, testAngle);
            
            // Force physics update
            Physics.Simulate(0.1f);
            
            // Check if positions changed
            float link4Angle = link4Body.jointPosition[0] * Mathf.Rad2Deg;
            float link6Angle = link6Body.jointPosition[0] * Mathf.Rad2Deg;
            
            Debug.Log($"After physics step:");
            Debug.Log($"  link4 position: {link4Angle:F2}°");
            Debug.Log($"  link6 position: {link6Angle:F2}°");
            
            if (Mathf.Abs(link4Angle) > 0.1f || Mathf.Abs(link6Angle) > 0.1f)
            {
                Debug.Log("✅ Physics pipeline is working!");
            }
            else
            {
                Debug.LogError("❌ Physics pipeline NOT working - joints didn't move!");
            }
            
            Debug.Log("=================================\n");
        }
    }
}