using UnityEngine;
using System.Collections;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Fixes specific articulation joints to ensure they remain as RevoluteJoint type
    /// Specifically targets link4 and link6 which are getting set to Fixed incorrectly
    /// </summary>
    public class ArticulationJointTypeFixer : MonoBehaviour
    {
        [Header("Joint Configuration")]
        [SerializeField] private bool fixOnStart = true;
        [SerializeField] private bool continuousMonitoring = true;
        [SerializeField] private float monitoringInterval = 0.5f;
        
        [Header("Target Links")]
        [SerializeField] private string[] targetLinkNames = { "link4", "link6" };
        
        [Header("Status")]
        [SerializeField] private int jointsFixed = 0;
        [SerializeField] private bool isMonitoring = false;
        
        private ArticulationBody[] targetJoints;
        
        void Start()
        {
            if (fixOnStart)
            {
                StartCoroutine(InitializeAndFix());
            }
        }
        
        IEnumerator InitializeAndFix()
        {
            // Wait a frame to ensure all components are initialized
            yield return null;
            
            // Find and fix target joints
            FindTargetJoints();
            FixJointTypes();
            
            // Start continuous monitoring if enabled
            if (continuousMonitoring)
            {
                StartCoroutine(MonitorJoints());
            }
        }
        
        void FindTargetJoints()
        {
            Debug.Log("[ArticulationJointTypeFixer] Finding target joints...");
            
            // Get all articulation bodies
            ArticulationBody[] allBodies = GetComponentsInChildren<ArticulationBody>();
            
            // Filter for target links
            targetJoints = allBodies.Where(ab => 
                ab != null && 
                targetLinkNames.Any(name => ab.name.ToLower().Contains(name.ToLower()))
            ).ToArray();
            
            Debug.Log($"[ArticulationJointTypeFixer] Found {targetJoints.Length} target joints: " + 
                      string.Join(", ", targetJoints.Select(j => j.name)));
        }
        
        void FixJointTypes()
        {
            if (targetJoints == null || targetJoints.Length == 0)
            {
                Debug.LogWarning("[ArticulationJointTypeFixer] No target joints found to fix!");
                return;
            }
            
            jointsFixed = 0;
            
            foreach (var joint in targetJoints)
            {
                if (joint == null) continue;
                
                // Check if joint type needs fixing
                if (joint.jointType == ArticulationJointType.FixedJoint)
                {
                    Debug.LogWarning($"[ArticulationJointTypeFixer] {joint.name} is Fixed! Changing to RevoluteJoint...");
                    
                    // Change joint type to revolute
                    joint.jointType = ArticulationJointType.RevoluteJoint;
                    
                    // Configure joint axis (typically Y axis for robot joints)
                    joint.anchorRotation = Quaternion.identity;
                    
                    // Set joint limits (typical for robot joints)
                    var xDrive = joint.xDrive;
                    xDrive.lowerLimit = -180f;
                    xDrive.upperLimit = 180f;
                    
                    // Set drive parameters for proper control
                    xDrive.stiffness = 1000000f;
                    xDrive.damping = 100000f;
                    xDrive.forceLimit = 100000f;
                    xDrive.driveType = ArticulationDriveType.Target;
                    
                    joint.xDrive = xDrive;
                    
                    // Enable joint
                    joint.enabled = true;
                    
                    jointsFixed++;
                    Debug.Log($"[ArticulationJointTypeFixer] Fixed {joint.name} - now RevoluteJoint");
                }
                else if (joint.jointType == ArticulationJointType.RevoluteJoint)
                {
                    // Joint is already correct type, just ensure proper configuration
                    var xDrive = joint.xDrive;
                    
                    // Ensure drive is properly configured
                    if (xDrive.stiffness < 1000f || xDrive.damping < 100f)
                    {
                        Debug.Log($"[ArticulationJointTypeFixer] Updating drive parameters for {joint.name}");
                        
                        xDrive.stiffness = 1000000f;
                        xDrive.damping = 100000f;
                        xDrive.forceLimit = 100000f;
                        xDrive.driveType = ArticulationDriveType.Target;
                        
                        joint.xDrive = xDrive;
                    }
                    
                    Debug.Log($"[ArticulationJointTypeFixer] {joint.name} is already RevoluteJoint - OK");
                }
                
                // Ensure solver iterations are sufficient
                joint.solverIterations = 20;
                joint.solverVelocityIterations = 10;
            }
            
            if (jointsFixed > 0)
            {
                Debug.Log($"[ArticulationJointTypeFixer] Fixed {jointsFixed} joints");
            }
            else
            {
                Debug.Log("[ArticulationJointTypeFixer] All target joints were already correct type");
            }
        }
        
        IEnumerator MonitorJoints()
        {
            isMonitoring = true;
            Debug.Log("[ArticulationJointTypeFixer] Starting continuous monitoring...");
            
            while (continuousMonitoring && Application.isPlaying)
            {
                yield return new WaitForSeconds(monitoringInterval);
                
                // Check if any joints have been changed to Fixed
                bool needsFix = false;
                
                foreach (var joint in targetJoints)
                {
                    if (joint != null && joint.jointType == ArticulationJointType.FixedJoint)
                    {
                        Debug.LogWarning($"[ArticulationJointTypeFixer] {joint.name} was changed to Fixed! Fixing...");
                        needsFix = true;
                        break;
                    }
                }
                
                if (needsFix)
                {
                    FixJointTypes();
                }
            }
            
            isMonitoring = false;
            Debug.Log("[ArticulationJointTypeFixer] Monitoring stopped");
        }
        
        [ContextMenu("Manual Fix Joints")]
        public void ManualFixJoints()
        {
            FindTargetJoints();
            FixJointTypes();
        }
        
        [ContextMenu("Log Joint Status")]
        public void LogJointStatus()
        {
            if (targetJoints == null || targetJoints.Length == 0)
            {
                FindTargetJoints();
            }
            
            Debug.Log("=== TARGET JOINT STATUS ===");
            
            foreach (var joint in targetJoints)
            {
                if (joint != null)
                {
                    string status = joint.jointType == ArticulationJointType.FixedJoint ? "FIXED (PROBLEM!)" : "REVOLUTE (OK)";
                    var drive = joint.xDrive;
                    float currentAngle = joint.jointPosition.dofCount > 0 ? joint.jointPosition[0] * Mathf.Rad2Deg : 0;
                    
                    Debug.Log($"{joint.name}: Type={status}, Stiffness={drive.stiffness}, Target={drive.target:F1}°, Current={currentAngle:F1}°");
                }
            }
            
            Debug.Log("=========================");
        }
        
        void OnDestroy()
        {
            StopAllCoroutines();
        }
    }
}