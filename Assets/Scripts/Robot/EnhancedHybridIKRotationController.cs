using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Enhanced Hybrid IK controller that maps TargetTransform position to link1,2,3
    /// and TargetTransform rotation to link4 (X), link5 (Z), link6 (Y)
    /// Ensures physics simulation properly reflects the target rotations
    /// </summary>
    public class EnhancedHybridIKRotationController : MonoBehaviour
    {
        [Header("Target Settings")]
        [Tooltip("Target transform to follow")]
        public Transform targetTransform;
        
        [Tooltip("Initial rotation baseline (degrees)")]
        public Vector3 rotationBaseline = new Vector3(0f, 45f, 0f);
        
        [Header("Robot References")]
        [Tooltip("Robot root GameObject")]
        public GameObject robotRoot;
        
        [Header("Position Control Joints (Link 1-3)")]
        public ArticulationBody link1ArticulationBody;
        public ArticulationBody link2ArticulationBody;
        public ArticulationBody link3ArticulationBody;
        
        [Header("Rotation Control Joints (Link 4-6)")]
        public ArticulationBody link4ArticulationBody; // Maps to X rotation
        public ArticulationBody link5ArticulationBody; // Maps to Z rotation
        public ArticulationBody link6ArticulationBody; // Maps to Y rotation
        
        [Header("Transform References")]
        public Transform link1Transform;
        public Transform link2Transform;
        public Transform link3Transform;
        public Transform link4Transform;
        public Transform link5Transform;
        public Transform link6Transform;
        
        [Header("IK Chain Configuration")]
        [Tooltip("End effector transform (TCP)")]
        public Transform endEffector;
        
        [Header("Control Settings")]
        public bool enableControl = true;
        public bool enablePositionControl = true;
        public bool enableRotationControl = true;
        
        [Header("Rotation Mapping")]
        [Tooltip("Invert rotation mappings")]
        public bool invertLink4X = false;
        public bool invertLink5Z = false;
        public bool invertLink6Y = false;
        
        [Header("Physics Drive Settings")]
        public float positionDriveStiffness = 10000000f;
        public float positionDriveDamping = 1000000f;
        public float rotationDriveStiffness = 10000000f;
        public float rotationDriveDamping = 1000000f;
        public float driveForceLimit = float.MaxValue;
        
        [Header("IK Solver Settings")]
        [Range(0.001f, 0.1f)]
        public float ikTolerance = 0.01f;
        [Range(1, 100)]
        public int maxIterations = 50;
        
        [Header("Joint Limits")]
        public Vector2 link1Limits = new Vector2(-180f, 180f);
        public Vector2 link2Limits = new Vector2(-130f, 130f);
        public Vector2 link3Limits = new Vector2(-162f, 162f);
        public Vector2 link4Limits = new Vector2(-180f, 180f);
        public Vector2 link5Limits = new Vector2(-180f, 180f);
        public Vector2 link6Limits = new Vector2(-180f, 180f);
        
        [Header("Debug Info")]
        [SerializeField] private bool initialized = false;
        [SerializeField] private Vector3 targetPosition;
        [SerializeField] private Vector3 targetRotation;
        [SerializeField] private Vector3 rotationDelta;
        [SerializeField] private float link1TargetAngle;
        [SerializeField] private float link2TargetAngle;
        [SerializeField] private float link3TargetAngle;
        [SerializeField] private float link4TargetAngle;
        [SerializeField] private float link5TargetAngle;
        [SerializeField] private float link6TargetAngle;
        
        // Private members
        private Vector3 initialTargetPosition;
        private Quaternion initialTargetRotation;
        private List<ArticulationBody> allJoints = new List<ArticulationBody>();
        private bool hasValidSetup = false;
        
        void Start()
        {
            StartCoroutine(InitializeWithDelay());
        }
        
        IEnumerator InitializeWithDelay()
        {
            // Wait for physics to properly initialize
            yield return new WaitForFixedUpdate();
            yield return null;
            
            Initialize();
        }
        
        void Initialize()
        {
            Debug.Log("[EnhancedHybridIK] Starting initialization...");
            
            // Find and validate components
            if (!FindRequiredComponents())
            {
                Debug.LogError("[EnhancedHybridIK] Failed to find required components!");
                enabled = false;
                return;
            }
            
            // Configure all ArticulationBodies
            ConfigureArticulationBodies();
            
            // Store initial state
            if (targetTransform != null)
            {
                initialTargetPosition = targetTransform.position;
                initialTargetRotation = targetTransform.rotation;
                
                // Set baseline rotation if needed
                if (targetTransform.eulerAngles != rotationBaseline)
                {
                    targetTransform.rotation = Quaternion.Euler(rotationBaseline);
                    Debug.Log($"[EnhancedHybridIK] Set target baseline rotation to: {rotationBaseline}");
                }
            }
            
            hasValidSetup = ValidateSetup();
            initialized = true;
            
            Debug.Log($"[EnhancedHybridIK] Initialization complete. Valid setup: {hasValidSetup}");
        }
        
        bool FindRequiredComponents()
        {
            // Find robot root if not assigned
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
                if (robotRoot == null) robotRoot = GameObject.Find("RB10");
                if (robotRoot == null) robotRoot = GameObject.Find("Robot");
                
                if (robotRoot == null)
                {
                    Debug.LogError("[EnhancedHybridIK] Robot root not found!");
                    return false;
                }
            }
            
            // Find target if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log("[EnhancedHybridIK] Found TargetTransform");
                }
                else
                {
                    Debug.LogError("[EnhancedHybridIK] TargetTransform not found!");
                    return false;
                }
            }
            
            // Find all links and their ArticulationBodies
            bool allFound = true;
            
            // Find Link 1
            if (link1Transform == null) link1Transform = FindDeepChild(robotRoot.transform, "link1");
            if (link1Transform != null && link1ArticulationBody == null)
                link1ArticulationBody = link1Transform.GetComponent<ArticulationBody>();
            if (link1Transform == null || link1ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link1 not properly configured");
                allFound = false;
            }
            
            // Find Link 2
            if (link2Transform == null) link2Transform = FindDeepChild(robotRoot.transform, "link2");
            if (link2Transform != null && link2ArticulationBody == null)
                link2ArticulationBody = link2Transform.GetComponent<ArticulationBody>();
            if (link2Transform == null || link2ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link2 not properly configured");
                allFound = false;
            }
            
            // Find Link 3
            if (link3Transform == null) link3Transform = FindDeepChild(robotRoot.transform, "link3");
            if (link3Transform != null && link3ArticulationBody == null)
                link3ArticulationBody = link3Transform.GetComponent<ArticulationBody>();
            if (link3Transform == null || link3ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link3 not properly configured");
                allFound = false;
            }
            
            // Find Link 4
            if (link4Transform == null) link4Transform = FindDeepChild(robotRoot.transform, "link4");
            if (link4Transform != null && link4ArticulationBody == null)
                link4ArticulationBody = link4Transform.GetComponent<ArticulationBody>();
            if (link4Transform == null || link4ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link4 not properly configured");
                allFound = false;
            }
            
            // Find Link 5
            if (link5Transform == null) link5Transform = FindDeepChild(robotRoot.transform, "link5");
            if (link5Transform != null && link5ArticulationBody == null)
                link5ArticulationBody = link5Transform.GetComponent<ArticulationBody>();
            if (link5Transform == null || link5ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link5 not properly configured");
                allFound = false;
            }
            
            // Find Link 6
            if (link6Transform == null) link6Transform = FindDeepChild(robotRoot.transform, "link6");
            if (link6Transform != null && link6ArticulationBody == null)
                link6ArticulationBody = link6Transform.GetComponent<ArticulationBody>();
            if (link6Transform == null || link6ArticulationBody == null)
            {
                Debug.LogWarning("[EnhancedHybridIK] Link6 not properly configured");
                allFound = false;
            }
            
            // Find end effector
            if (endEffector == null && link6Transform != null)
            {
                endEffector = link6Transform.Find("tcp");
                if (endEffector == null) endEffector = link6Transform.Find("tool0");
                if (endEffector == null) endEffector = link6Transform;
            }
            
            // Collect all joints
            allJoints.Clear();
            if (link1ArticulationBody != null) allJoints.Add(link1ArticulationBody);
            if (link2ArticulationBody != null) allJoints.Add(link2ArticulationBody);
            if (link3ArticulationBody != null) allJoints.Add(link3ArticulationBody);
            if (link4ArticulationBody != null) allJoints.Add(link4ArticulationBody);
            if (link5ArticulationBody != null) allJoints.Add(link5ArticulationBody);
            if (link6ArticulationBody != null) allJoints.Add(link6ArticulationBody);
            
            Debug.Log($"[EnhancedHybridIK] Found {allJoints.Count}/6 joints");
            
            return allJoints.Count >= 6; // Need all 6 joints for proper operation
        }
        
        void ConfigureArticulationBodies()
        {
            // Configure position control joints (Link 1-3)
            ConfigureJoint(link1ArticulationBody, positionDriveStiffness, positionDriveDamping, "Link1");
            ConfigureJoint(link2ArticulationBody, positionDriveStiffness, positionDriveDamping, "Link2");
            ConfigureJoint(link3ArticulationBody, positionDriveStiffness, positionDriveDamping, "Link3");
            
            // Configure rotation control joints (Link 4-6)
            ConfigureJoint(link4ArticulationBody, rotationDriveStiffness, rotationDriveDamping, "Link4");
            ConfigureJoint(link5ArticulationBody, rotationDriveStiffness, rotationDriveDamping, "Link5");
            ConfigureJoint(link6ArticulationBody, rotationDriveStiffness, rotationDriveDamping, "Link6");
        }
        
        void ConfigureJoint(ArticulationBody joint, float stiffness, float damping, string name)
        {
            if (joint == null) return;
            
            // Configure drive parameters
            var drive = joint.xDrive;
            drive.stiffness = stiffness;
            drive.damping = damping;
            drive.forceLimit = driveForceLimit;
            drive.driveType = ArticulationDriveType.Target;
            joint.xDrive = drive;
            
            // Also configure Y and Z drives if it's a spherical joint
            if (joint.jointType == ArticulationJointType.SphericalJoint)
            {
                joint.yDrive = drive;
                joint.zDrive = drive;
            }
            
            // Increase solver iterations for better stability
            joint.solverIterations = 30;
            joint.solverVelocityIterations = 15;
            
            Debug.Log($"[EnhancedHybridIK] Configured {name} - Stiffness: {stiffness}, Damping: {damping}");
        }
        
        bool ValidateSetup()
        {
            bool valid = true;
            
            if (targetTransform == null)
            {
                Debug.LogError("[EnhancedHybridIK] Target transform is null!");
                valid = false;
            }
            
            if (allJoints.Count < 6)
            {
                Debug.LogError($"[EnhancedHybridIK] Only {allJoints.Count}/6 joints found!");
                valid = false;
            }
            
            foreach (var joint in allJoints)
            {
                if (joint.jointType != ArticulationJointType.RevoluteJoint && 
                    joint.jointType != ArticulationJointType.SphericalJoint)
                {
                    Debug.LogWarning($"[EnhancedHybridIK] Joint {joint.name} is not revolute or spherical!");
                }
            }
            
            return valid;
        }
        
        void Update()
        {
            if (!initialized || !enableControl || !hasValidSetup) return;
            
            // Update target values
            UpdateTargetValues();
        }
        
        void FixedUpdate()
        {
            if (!initialized || !enableControl || !hasValidSetup) return;
            
            // Apply position control to links 1-3
            if (enablePositionControl)
            {
                ApplyPositionControl();
            }
            
            // Apply rotation control to links 4-6
            if (enableRotationControl)
            {
                ApplyRotationControl();
            }
            
            // Force physics update
            ForcePhysicsUpdate();
        }
        
        void UpdateTargetValues()
        {
            if (targetTransform == null) return;
            
            // Get current target state
            targetPosition = targetTransform.position;
            targetRotation = targetTransform.eulerAngles;
            
            // Calculate rotation delta from baseline
            rotationDelta = new Vector3(
                NormalizeAngle(targetRotation.x - rotationBaseline.x),
                NormalizeAngle(targetRotation.y - rotationBaseline.y),
                NormalizeAngle(targetRotation.z - rotationBaseline.z)
            );
            
            // Map rotation components to joint angles
            // TargetTransform X rotation -> link4 X axis
            link4TargetAngle = invertLink4X ? -rotationDelta.x : rotationDelta.x;
            link4TargetAngle = Mathf.Clamp(link4TargetAngle, link4Limits.x, link4Limits.y);
            
            // TargetTransform Z rotation -> link5 X axis (wrist2 controls Z rotation)
            link5TargetAngle = invertLink5Z ? -rotationDelta.z : rotationDelta.z;
            link5TargetAngle = Mathf.Clamp(link5TargetAngle, link5Limits.x, link5Limits.y);
            
            // TargetTransform Y rotation -> link6 X axis
            link6TargetAngle = invertLink6Y ? -rotationDelta.y : rotationDelta.y;
            link6TargetAngle = Mathf.Clamp(link6TargetAngle, link6Limits.x, link6Limits.y);
            
            // For position control, calculate IK for first 3 joints
            if (enablePositionControl)
            {
                CalculatePositionIK();
            }
        }
        
        void CalculatePositionIK()
        {
            // Simple IK calculation for position (can be enhanced with proper IK solver)
            // This is a placeholder - you should integrate with your existing IK solver
            
            // For now, just use simple mapping based on target position
            Vector3 localPos = robotRoot.transform.InverseTransformPoint(targetPosition);
            
            // Calculate angles for first 3 joints based on position
            // This is simplified - replace with proper IK calculations
            float distanceXZ = Mathf.Sqrt(localPos.x * localPos.x + localPos.z * localPos.z);
            
            // Link1 controls base rotation (around Y axis)
            link1TargetAngle = Mathf.Atan2(localPos.x, localPos.z) * Mathf.Rad2Deg;
            link1TargetAngle = Mathf.Clamp(link1TargetAngle, link1Limits.x, link1Limits.y);
            
            // Links 2 and 3 control reaching (simplified)
            // These would need proper IK calculations based on robot arm lengths
            float height = localPos.y;
            float reach = distanceXZ;
            
            // Placeholder angles - replace with proper IK
            link2TargetAngle = Mathf.Atan2(height, reach) * Mathf.Rad2Deg;
            link2TargetAngle = Mathf.Clamp(link2TargetAngle, link2Limits.x, link2Limits.y);
            
            link3TargetAngle = -link2TargetAngle * 0.5f; // Simplified
            link3TargetAngle = Mathf.Clamp(link3TargetAngle, link3Limits.x, link3Limits.y);
        }
        
        void ApplyPositionControl()
        {
            // Apply position control to first 3 joints
            SetJointTarget(link1ArticulationBody, link1TargetAngle, ArticulationDriveAxis.X);
            SetJointTarget(link2ArticulationBody, link2TargetAngle, ArticulationDriveAxis.X);
            SetJointTarget(link3ArticulationBody, link3TargetAngle, ArticulationDriveAxis.X);
        }
        
        void ApplyRotationControl()
        {
            // Apply rotation control to last 3 joints
            SetJointTarget(link4ArticulationBody, link4TargetAngle, ArticulationDriveAxis.X);
            SetJointTarget(link5ArticulationBody, link5TargetAngle, ArticulationDriveAxis.X);
            SetJointTarget(link6ArticulationBody, link6TargetAngle, ArticulationDriveAxis.X);
        }
        
        void SetJointTarget(ArticulationBody joint, float targetAngle, ArticulationDriveAxis axis)
        {
            if (joint == null) return;
            
            // Set drive target
            joint.SetDriveTarget(axis, targetAngle);
            
            // Also set joint position directly for immediate response
            float radians = targetAngle * Mathf.Deg2Rad;
            
            // Update joint position
            if (joint.jointType == ArticulationJointType.RevoluteJoint)
            {
                joint.jointPosition = new ArticulationReducedSpace(radians);
            }
            
            // Force the drive to update
            var drive = joint.xDrive;
            drive.target = targetAngle;
            joint.xDrive = drive;
        }
        
        void ForcePhysicsUpdate()
        {
            // Force all ArticulationBodies to update their state
            foreach (var joint in allJoints)
            {
                if (joint != null)
                {
                    // This forces the ArticulationBody to recalculate
                    joint.WakeUp();
                    
                    // Update collision detection
                    joint.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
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
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        void OnDrawGizmosSelected()
        {
            if (!initialized) return;
            
            // Draw target
            if (targetTransform != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
                
                // Draw rotation axes
                Gizmos.color = Color.red;
                Gizmos.DrawRay(targetTransform.position, targetTransform.right * 0.2f);
                Gizmos.color = Color.green;
                Gizmos.DrawRay(targetTransform.position, targetTransform.up * 0.2f);
                Gizmos.color = Color.blue;
                Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            }
            
            // Draw joint positions
            if (link4Transform != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(link4Transform.position, 0.03f);
                Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.15f);
            }
            
            if (link5Transform != null)
            {
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(link5Transform.position, 0.03f);
                Gizmos.DrawRay(link5Transform.position, link5Transform.forward * 0.15f);
            }
            
            if (link6Transform != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(link6Transform.position, 0.03f);
                Gizmos.DrawRay(link6Transform.position, link6Transform.up * 0.15f);
            }
            
            // Draw end effector
            if (endEffector != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(endEffector.position, 0.04f);
                
                // Draw line from end effector to target
                if (targetTransform != null)
                {
                    Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
                    Gizmos.DrawLine(endEffector.position, targetTransform.position);
                }
            }
        }
        
        [ContextMenu("Log Current State")]
        public void LogCurrentState()
        {
            Debug.Log("=== Enhanced Hybrid IK Controller State ===");
            Debug.Log($"Initialized: {initialized}, Valid Setup: {hasValidSetup}");
            Debug.Log($"Control Enabled: {enableControl}");
            Debug.Log($"Position Control: {enablePositionControl}, Rotation Control: {enableRotationControl}");
            
            if (targetTransform != null)
            {
                Debug.Log($"Target Position: {targetPosition}");
                Debug.Log($"Target Rotation: {targetRotation}");
                Debug.Log($"Rotation Delta from Baseline: {rotationDelta}");
            }
            
            Debug.Log("=== Joint Targets ===");
            Debug.Log($"Link1 (Base Y): {link1TargetAngle:F2}°");
            Debug.Log($"Link2 (Shoulder): {link2TargetAngle:F2}°");
            Debug.Log($"Link3 (Elbow): {link3TargetAngle:F2}°");
            Debug.Log($"Link4 (Wrist1 X): {link4TargetAngle:F2}°");
            Debug.Log($"Link5 (Wrist2 Z): {link5TargetAngle:F2}°");
            Debug.Log($"Link6 (Wrist3 Y): {link6TargetAngle:F2}°");
            
            Debug.Log("=== Current Joint Positions ===");
            if (link1ArticulationBody != null && link1ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link1 Current: {link1ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            if (link2ArticulationBody != null && link2ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link2 Current: {link2ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            if (link3ArticulationBody != null && link3ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link3 Current: {link3ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            if (link4ArticulationBody != null && link4ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link4 Current: {link4ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            if (link5ArticulationBody != null && link5ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link5 Current: {link5ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            if (link6ArticulationBody != null && link6ArticulationBody.jointPosition.dofCount > 0)
                Debug.Log($"Link6 Current: {link6ArticulationBody.jointPosition[0] * Mathf.Rad2Deg:F2}°");
            
            Debug.Log("================================================");
        }
        
        [ContextMenu("Reset to Initial State")]
        public void ResetToInitialState()
        {
            if (targetTransform != null)
            {
                targetTransform.position = initialTargetPosition;
                targetTransform.rotation = Quaternion.Euler(rotationBaseline);
            }
            
            // Reset all joint targets to zero
            link1TargetAngle = 0;
            link2TargetAngle = 0;
            link3TargetAngle = 0;
            link4TargetAngle = 0;
            link5TargetAngle = 0;
            link6TargetAngle = 0;
            
            // Apply reset
            ApplyPositionControl();
            ApplyRotationControl();
            
            Debug.Log("[EnhancedHybridIK] Reset to initial state");
        }
        
        [ContextMenu("Test Rotation Mapping")]
        public void TestRotationMapping()
        {
            if (!initialized || targetTransform == null)
            {
                Debug.LogError("Not initialized or target not found!");
                return;
            }
            
            Debug.Log("=== Testing Rotation Mapping ===");
            
            // Test X rotation (should affect link4)
            targetTransform.rotation = Quaternion.Euler(30f, rotationBaseline.y, rotationBaseline.z);
            UpdateTargetValues();
            Debug.Log($"Test 1 - X=30°: Link4={link4TargetAngle:F1}°, Link5={link5TargetAngle:F1}°, Link6={link6TargetAngle:F1}°");
            
            // Test Y rotation (should affect link6)
            targetTransform.rotation = Quaternion.Euler(rotationBaseline.x, 75f, rotationBaseline.z);
            UpdateTargetValues();
            Debug.Log($"Test 2 - Y=75°: Link4={link4TargetAngle:F1}°, Link5={link5TargetAngle:F1}°, Link6={link6TargetAngle:F1}°");
            
            // Test Z rotation (should affect link5)
            targetTransform.rotation = Quaternion.Euler(rotationBaseline.x, rotationBaseline.y, 45f);
            UpdateTargetValues();
            Debug.Log($"Test 3 - Z=45°: Link4={link4TargetAngle:F1}°, Link5={link5TargetAngle:F1}°, Link6={link6TargetAngle:F1}°");
            
            // Test combined rotation
            targetTransform.rotation = Quaternion.Euler(15f, 60f, 30f);
            UpdateTargetValues();
            Debug.Log($"Test 4 - Combined (15°,60°,30°): Link4={link4TargetAngle:F1}°, Link5={link5TargetAngle:F1}°, Link6={link6TargetAngle:F1}°");
            
            // Reset
            targetTransform.rotation = Quaternion.Euler(rotationBaseline);
            UpdateTargetValues();
            Debug.Log("=== Test Complete - Reset to baseline ===");
        }
    }
}