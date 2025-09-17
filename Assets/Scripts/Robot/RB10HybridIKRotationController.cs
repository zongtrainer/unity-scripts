using UnityEngine;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Enhanced controller that maps TargetTransform rotations to link4 and link6 joints
    /// Fixes both the rotation mapping and physics simulation update issues
    /// </summary>
    public class RB10HybridIKRotationController : MonoBehaviour
    {
        [Header("Target Settings")]
        [Tooltip("Target transform to follow")]
        public Transform targetTransform;
        
        [Tooltip("Initial Y rotation baseline (degrees)")]
        public float yBaseline = 45f;
        
        [Tooltip("Initial X rotation baseline (degrees)")]
        public float xBaseline = 0f;
        
        [Header("Joint References")]
        public Transform link4Transform;
        public Transform link6Transform;
        public ArticulationBody link4ArticulationBody;
        public ArticulationBody link6ArticulationBody;
        
        [Header("Control Mode")]
        [Tooltip("Direct: Bypass physics, Hybrid: Use physics with transform override")]
        public ControlMode controlMode = ControlMode.Hybrid;
        public enum ControlMode
        {
            Direct,     // Direct transform manipulation only
            Physics,    // ArticulationBody physics only
            Hybrid      // Physics with transform override in FixedUpdate
        }
        
        [Header("Control Settings")]
        public bool enableControl = true;
        public bool invertLink4X = true;  // Invert X rotation for link4
        
        [Header("Physics Settings (for Physics/Hybrid modes)")]
        public float driveStiffness = 10000000f;  // Very high for immediate response
        public float driveDamping = 1000000f;     // High damping
        public float driveForceLimit = float.MaxValue;
        
        [Header("Debug Info")]
        [SerializeField] private bool initialized = false;
        [SerializeField] private Vector3 targetRotation;
        [SerializeField] private float link4TargetAngle;
        [SerializeField] private float link6TargetAngle;
        [SerializeField] private float link4CurrentAngle;
        [SerializeField] private float link6CurrentAngle;
        
        private bool hasArticulationBodies = false;
        private Quaternion initialTargetRotation;
        
        void Start()
        {
            StartCoroutine(InitializeWithDelay());
        }
        
        IEnumerator InitializeWithDelay()
        {
            // Wait for physics to initialize
            yield return new WaitForFixedUpdate();
            yield return null;
            
            Initialize();
        }
        
        void Initialize()
        {
            Debug.Log("[RB10HybridIKRotation] Initializing rotation controller...");
            
            // Find target if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    // Store initial rotation with baseline values
                    targetTransform.rotation = Quaternion.Euler(xBaseline, yBaseline, 180f);
                    initialTargetRotation = targetTransform.rotation;
                    Debug.Log($"[RB10HybridIKRotation] Found TargetTransform with initial rotation: {targetTransform.eulerAngles}");
                }
                else
                {
                    Debug.LogError("[RB10HybridIKRotation] TargetTransform not found!");
                    enabled = false;
                    return;
                }
            }
            
            // Find joints if not assigned
            if (link4Transform == null || link6Transform == null)
            {
                FindJoints();
            }
            
            if (link4Transform == null || link6Transform == null)
            {
                Debug.LogError("[RB10HybridIKRotation] Could not find link4 or link6!");
                enabled = false;
                return;
            }
            
            // Get ArticulationBody components
            if (link4ArticulationBody == null)
                link4ArticulationBody = link4Transform.GetComponent<ArticulationBody>();
            if (link6ArticulationBody == null)
                link6ArticulationBody = link6Transform.GetComponent<ArticulationBody>();
            
            hasArticulationBodies = (link4ArticulationBody != null && link6ArticulationBody != null);
            
            if (hasArticulationBodies)
            {
                ConfigureArticulationBodies();
                Debug.Log("[RB10HybridIKRotation] ArticulationBodies configured for physics control");
            }
            else if (controlMode != ControlMode.Direct)
            {
                Debug.LogWarning("[RB10HybridIKRotation] No ArticulationBodies found - switching to Direct mode");
                controlMode = ControlMode.Direct;
            }
            
            initialized = true;
            Debug.Log($"[RB10HybridIKRotation] Initialization complete - Mode: {controlMode}");
        }
        
        void FindJoints()
        {
            GameObject robot = GameObject.Find("rb10_1300e");
            if (robot == null) robot = GameObject.Find("RB10");
            if (robot == null) robot = GameObject.Find("Robot");
            
            if (robot != null)
            {
                link4Transform = FindDeepChild(robot.transform, "link4");
                link6Transform = FindDeepChild(robot.transform, "link6");
                
                if (link4Transform != null)
                    Debug.Log($"[RB10HybridIKRotation] Found link4: {link4Transform.name}");
                if (link6Transform != null)
                    Debug.Log($"[RB10HybridIKRotation] Found link6: {link6Transform.name}");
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
        
        void ConfigureArticulationBodies()
        {
            // Configure link4 ArticulationBody
            if (link4ArticulationBody != null)
            {
                if (link4ArticulationBody.jointType == ArticulationJointType.RevoluteJoint ||
                    link4ArticulationBody.jointType == ArticulationJointType.SphericalJoint)
                {
                    var drive = link4ArticulationBody.xDrive;
                    drive.stiffness = driveStiffness;
                    drive.damping = driveDamping;
                    drive.forceLimit = driveForceLimit;
                    drive.driveType = ArticulationDriveType.Target;
                    link4ArticulationBody.xDrive = drive;
                    
                    // Increase solver iterations for better response
                    link4ArticulationBody.solverIterations = 20;
                    link4ArticulationBody.solverVelocityIterations = 10;
                }
            }
            
            // Configure link6 ArticulationBody
            if (link6ArticulationBody != null)
            {
                if (link6ArticulationBody.jointType == ArticulationJointType.RevoluteJoint ||
                    link6ArticulationBody.jointType == ArticulationJointType.SphericalJoint)
                {
                    var drive = link6ArticulationBody.xDrive;
                    drive.stiffness = driveStiffness;
                    drive.damping = driveDamping;
                    drive.forceLimit = driveForceLimit;
                    drive.driveType = ArticulationDriveType.Target;
                    link6ArticulationBody.xDrive = drive;
                    
                    // Increase solver iterations for better response
                    link6ArticulationBody.solverIterations = 20;
                    link6ArticulationBody.solverVelocityIterations = 10;
                }
            }
        }
        
        void Update()
        {
            if (!initialized || !enableControl || targetTransform == null)
                return;
            
            // Calculate target angles from TargetTransform rotation
            CalculateTargetAngles();
            
            // Apply rotation based on control mode
            if (controlMode == ControlMode.Direct)
            {
                ApplyDirectRotation();
            }
        }
        
        void FixedUpdate()
        {
            if (!initialized || !enableControl || targetTransform == null)
                return;
            
            // Apply physics-based rotation
            if (controlMode == ControlMode.Physics || controlMode == ControlMode.Hybrid)
            {
                ApplyPhysicsRotation();
            }
            
            // In Hybrid mode, also force transform update after physics
            if (controlMode == ControlMode.Hybrid)
            {
                ForceTransformUpdate();
            }
        }
        
        void CalculateTargetAngles()
        {
            // Get current target rotation
            targetRotation = targetTransform.eulerAngles;
            
            // Normalize angles to -180 to 180 range
            float targetX = NormalizeAngle(targetRotation.x);
            float targetY = NormalizeAngle(targetRotation.y);
            
            // Calculate delta from baselines
            float deltaX = targetX - xBaseline;
            float deltaY = targetY - yBaseline;
            
            // Map to joint angles
            // TargetTransform X rotation -> link4 X axis (inverted)
            link4TargetAngle = invertLink4X ? -deltaX : deltaX;
            
            // TargetTransform Y rotation -> link6 X axis
            link6TargetAngle = deltaY;
            
            // Log debug info periodically
            if (Time.frameCount % 60 == 0)
            {
                Debug.Log($"[RB10HybridIKRotation] Target: X={targetX:F1}° Y={targetY:F1}° | " +
                         $"Delta: X={deltaX:F1}° Y={deltaY:F1}° | " +
                         $"Joints: L4={link4TargetAngle:F1}° L6={link6TargetAngle:F1}°");
            }
        }
        
        void ApplyDirectRotation()
        {
            // Directly set transform rotations
            if (link4Transform != null)
            {
                Vector3 euler = link4Transform.localEulerAngles;
                euler.x = link4TargetAngle;
                link4Transform.localEulerAngles = euler;
                link4CurrentAngle = link4Transform.localEulerAngles.x;
            }
            
            if (link6Transform != null)
            {
                Vector3 euler = link6Transform.localEulerAngles;
                euler.x = link6TargetAngle;
                link6Transform.localEulerAngles = euler;
                link6CurrentAngle = link6Transform.localEulerAngles.x;
            }
        }
        
        void ApplyPhysicsRotation()
        {
            // Apply to ArticulationBody drives
            if (link4ArticulationBody != null)
            {
                // Set drive target
                var drive = link4ArticulationBody.xDrive;
                drive.target = link4TargetAngle;
                link4ArticulationBody.xDrive = drive;
                
                // Also set joint position directly for immediate response
                if (controlMode == ControlMode.Hybrid)
                {
                    float radians = link4TargetAngle * Mathf.Deg2Rad;
                    link4ArticulationBody.jointPosition = new ArticulationReducedSpace(radians);
                }
                
                // Force ArticulationBody to update
                link4ArticulationBody.SetDriveTarget(ArticulationDriveAxis.X, link4TargetAngle);
                
                // Get current angle
                if (link4ArticulationBody.jointPosition.dofCount > 0)
                {
                    link4CurrentAngle = link4ArticulationBody.jointPosition[0] * Mathf.Rad2Deg;
                }
            }
            
            if (link6ArticulationBody != null)
            {
                // Set drive target
                var drive = link6ArticulationBody.xDrive;
                drive.target = link6TargetAngle;
                link6ArticulationBody.xDrive = drive;
                
                // Also set joint position directly for immediate response
                if (controlMode == ControlMode.Hybrid)
                {
                    float radians = link6TargetAngle * Mathf.Deg2Rad;
                    link6ArticulationBody.jointPosition = new ArticulationReducedSpace(radians);
                }
                
                // Force ArticulationBody to update
                link6ArticulationBody.SetDriveTarget(ArticulationDriveAxis.X, link6TargetAngle);
                
                // Get current angle
                if (link6ArticulationBody.jointPosition.dofCount > 0)
                {
                    link6CurrentAngle = link6ArticulationBody.jointPosition[0] * Mathf.Rad2Deg;
                }
            }
        }
        
        void ForceTransformUpdate()
        {
            // Force transform to match target angle in Hybrid mode
            // This ensures visual update even if physics hasn't caught up
            if (link4Transform != null)
            {
                Vector3 euler = link4Transform.localEulerAngles;
                euler.x = link4TargetAngle;
                link4Transform.localEulerAngles = euler;
            }
            
            if (link6Transform != null)
            {
                Vector3 euler = link6Transform.localEulerAngles;
                euler.x = link6TargetAngle;
                link6Transform.localEulerAngles = euler;
            }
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
            
            // Draw debug visualization
            if (targetTransform != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
                Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            }
            
            if (link4Transform != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(link4Transform.position, 0.03f);
                Gizmos.DrawRay(link4Transform.position, link4Transform.right * 0.15f);
            }
            
            if (link6Transform != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(link6Transform.position, 0.03f);
                Gizmos.DrawRay(link6Transform.position, link6Transform.right * 0.15f);
            }
        }
        
        [ContextMenu("Force Initialize")]
        public void ForceInitialize()
        {
            Initialize();
        }
        
        [ContextMenu("Log Current State")]
        public void LogCurrentState()
        {
            Debug.Log("=== RB10 Hybrid IK Rotation Controller State ===");
            Debug.Log($"Initialized: {initialized}");
            Debug.Log($"Control Mode: {controlMode}");
            Debug.Log($"Has ArticulationBodies: {hasArticulationBodies}");
            
            if (targetTransform != null)
            {
                Debug.Log($"Target Rotation: {targetTransform.eulerAngles}");
                Debug.Log($"Target Normalized: X={NormalizeAngle(targetTransform.eulerAngles.x):F1}° Y={NormalizeAngle(targetTransform.eulerAngles.y):F1}°");
            }
            
            Debug.Log($"Link4: Target={link4TargetAngle:F1}° Current={link4CurrentAngle:F1}°");
            Debug.Log($"Link6: Target={link6TargetAngle:F1}° Current={link6CurrentAngle:F1}°");
            
            if (link4Transform != null)
                Debug.Log($"Link4 Transform.localEulerAngles: {link4Transform.localEulerAngles}");
            if (link6Transform != null)
                Debug.Log($"Link6 Transform.localEulerAngles: {link6Transform.localEulerAngles}");
            
            Debug.Log("================================================");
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
            
            // Test X rotation
            targetTransform.rotation = Quaternion.Euler(30f, yBaseline, 180f);
            CalculateTargetAngles();
            Debug.Log($"Test 1: Target X=30° -> Link4 should be {link4TargetAngle:F1}°");
            
            // Test Y rotation
            targetTransform.rotation = Quaternion.Euler(xBaseline, 75f, 180f);
            CalculateTargetAngles();
            Debug.Log($"Test 2: Target Y=75° (45° baseline) -> Link6 should be {link6TargetAngle:F1}°");
            
            // Test combined
            targetTransform.rotation = Quaternion.Euler(15f, 60f, 180f);
            CalculateTargetAngles();
            Debug.Log($"Test 3: Target X=15° Y=60° -> Link4={link4TargetAngle:F1}° Link6={link6TargetAngle:F1}°");
            
            // Reset
            targetTransform.rotation = Quaternion.Euler(xBaseline, yBaseline, 180f);
            Debug.Log("=== Test Complete ===");
        }
    }
}