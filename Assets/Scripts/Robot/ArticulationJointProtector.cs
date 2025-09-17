using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Protects specific ArticulationBody joints from being changed to FixedJoint
    /// Ensures link4 and link6 remain as RevoluteJoint for proper rotation control
    /// </summary>
    [DefaultExecutionOrder(-100)]  // Execute early before other scripts
    public class ArticulationJointProtector : MonoBehaviour
    {
        [Header("Protected Joints")]
        [Tooltip("Joints to protect from being changed to Fixed")]
        public List<ArticulationBody> protectedJoints = new List<ArticulationBody>();
        
        [Header("Auto-Find Settings")]
        public bool autoFindJoints = true;
        public string[] jointNamesToProtect = { "link4", "link6" };
        
        [Header("Protection Settings")]
        [Tooltip("Continuously monitor and fix joints")]
        public bool continuousProtection = true;
        [Tooltip("Check interval in seconds")]
        public float checkInterval = 0.1f;
        [Tooltip("Fix joints immediately when detected")]
        public bool autoFix = true;
        
        [Header("Joint Configuration")]
        public float driveStiffness = 10000000f;
        public float driveDamping = 1000000f;
        public float driveForceLimit = float.MaxValue;
        
        [Header("Debug")]
        public bool debugMode = true;
        private Dictionary<ArticulationBody, ArticulationJointType> lastKnownTypes = new Dictionary<ArticulationBody, ArticulationJointType>();
        private bool isInitialized = false;
        
        void Awake()
        {
            // Execute as early as possible
            Initialize();
        }
        
        void Start()
        {
            // Double-check after all Start methods have run
            StartCoroutine(DelayedInitialize());
        }
        
        IEnumerator DelayedInitialize()
        {
            yield return new WaitForEndOfFrame();
            Initialize();
            
            // Start continuous protection
            if (continuousProtection)
            {
                StartCoroutine(ContinuousProtectionRoutine());
            }
        }
        
        void Initialize()
        {
            if (debugMode)
                Debug.Log("[JointProtector] Initializing joint protection...");
            
            // Auto-find joints if needed
            if (autoFindJoints)
            {
                FindProtectedJoints();
            }
            
            // Ensure all protected joints are properly configured
            foreach (var joint in protectedJoints)
            {
                if (joint != null)
                {
                    EnsureRevoluteJoint(joint);
                    lastKnownTypes[joint] = joint.jointType;
                }
            }
            
            isInitialized = true;
            
            if (debugMode)
                Debug.Log($"[JointProtector] Protecting {protectedJoints.Count} joints from being changed to Fixed");
        }
        
        void FindProtectedJoints()
        {
            protectedJoints.Clear();
            
            // Find robot root
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10");
            if (robot == null) robot = gameObject;
            
            // Find all ArticulationBodies
            ArticulationBody[] allBodies = robot.GetComponentsInChildren<ArticulationBody>();
            
            foreach (var body in allBodies)
            {
                // Check if this joint should be protected
                string lowerName = body.name.ToLower();
                foreach (string protectName in jointNamesToProtect)
                {
                    if (lowerName.Contains(protectName.ToLower()))
                    {
                        protectedJoints.Add(body);
                        if (debugMode)
                            Debug.Log($"[JointProtector] Found joint to protect: {body.name}");
                        break;
                    }
                }
            }
        }
        
        IEnumerator ContinuousProtectionRoutine()
        {
            WaitForSeconds wait = new WaitForSeconds(checkInterval);
            
            while (true)
            {
                yield return wait;
                
                if (isInitialized)
                {
                    CheckAndProtectJoints();
                }
            }
        }
        
        void CheckAndProtectJoints()
        {
            foreach (var joint in protectedJoints)
            {
                if (joint == null) continue;
                
                // Check if joint type has been changed
                if (joint.jointType == ArticulationJointType.FixedJoint)
                {
                    if (debugMode)
                        Debug.LogWarning($"[JointProtector] {joint.name} was changed to FixedJoint! Fixing...");
                    
                    if (autoFix)
                    {
                        EnsureRevoluteJoint(joint);
                    }
                }
                
                // Update last known type
                lastKnownTypes[joint] = joint.jointType;
            }
        }
        
        void EnsureRevoluteJoint(ArticulationBody joint)
        {
            if (joint == null) return;
            
            // Only change if it's currently Fixed
            if (joint.jointType == ArticulationJointType.FixedJoint)
            {
                // Change to Revolute
                joint.jointType = ArticulationJointType.RevoluteJoint;
                
                // Configure the joint properly
                joint.anchorRotation = Quaternion.identity;
                
                // Set up drive parameters
                var drive = joint.xDrive;
                drive.stiffness = driveStiffness;
                drive.damping = driveDamping;
                drive.forceLimit = driveForceLimit;
                drive.driveType = ArticulationDriveType.Target;
                joint.xDrive = drive;
                
                // Set solver iterations for better response
                joint.solverIterations = 20;
                joint.solverVelocityIterations = 10;
                
                if (debugMode)
                    Debug.Log($"[JointProtector] Changed {joint.name} back to RevoluteJoint");
            }
        }
        
        // Called by Unity when values change in Inspector
        void OnValidate()
        {
            if (Application.isPlaying && isInitialized)
            {
                // Re-protect joints if settings change
                CheckAndProtectJoints();
            }
        }
        
        // Public methods for external control
        
        [ContextMenu("Force Protect All Joints")]
        public void ForceProtectAllJoints()
        {
            Debug.Log("[JointProtector] Force protecting all joints...");
            
            foreach (var joint in protectedJoints)
            {
                if (joint != null)
                {
                    EnsureRevoluteJoint(joint);
                }
            }
            
            Debug.Log($"[JointProtector] Protected {protectedJoints.Count} joints");
        }
        
        [ContextMenu("Find and Protect Joints")]
        public void FindAndProtectJoints()
        {
            FindProtectedJoints();
            ForceProtectAllJoints();
        }
        
        [ContextMenu("Log Joint Status")]
        public void LogJointStatus()
        {
            Debug.Log("=== Joint Protection Status ===");
            Debug.Log($"Protection Active: {continuousProtection}");
            Debug.Log($"Auto-Fix: {autoFix}");
            Debug.Log($"Protected Joints: {protectedJoints.Count}");
            
            foreach (var joint in protectedJoints)
            {
                if (joint != null)
                {
                    Debug.Log($"  {joint.name}: {joint.jointType}");
                }
            }
            
            Debug.Log("==============================");
        }
        
        /// <summary>
        /// Add a joint to protection list
        /// </summary>
        public void AddProtectedJoint(ArticulationBody joint)
        {
            if (joint != null && !protectedJoints.Contains(joint))
            {
                protectedJoints.Add(joint);
                EnsureRevoluteJoint(joint);
                lastKnownTypes[joint] = joint.jointType;
                
                if (debugMode)
                    Debug.Log($"[JointProtector] Added {joint.name} to protection list");
            }
        }
        
        /// <summary>
        /// Remove a joint from protection list
        /// </summary>
        public void RemoveProtectedJoint(ArticulationBody joint)
        {
            if (protectedJoints.Contains(joint))
            {
                protectedJoints.Remove(joint);
                lastKnownTypes.Remove(joint);
                
                if (debugMode)
                    Debug.Log($"[JointProtector] Removed {joint.name} from protection list");
            }
        }
        
        /// <summary>
        /// Check if a joint is protected
        /// </summary>
        public bool IsJointProtected(ArticulationBody joint)
        {
            return protectedJoints.Contains(joint);
        }
        
        // Prevent other scripts from changing protected joints
        void LateUpdate()
        {
            if (!continuousProtection || !isInitialized) return;
            
            // Quick check in LateUpdate to catch any last-frame changes
            foreach (var joint in protectedJoints)
            {
                if (joint != null && joint.jointType == ArticulationJointType.FixedJoint)
                {
                    EnsureRevoluteJoint(joint);
                }
            }
        }
    }
}