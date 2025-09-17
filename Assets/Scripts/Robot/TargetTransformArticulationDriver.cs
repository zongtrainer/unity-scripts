using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Real-time TargetTransform rotation to ArticulationBody joint mapping
    /// X-axis rotation → link4 (inverted)
    /// Y-axis rotation (offset by 45°) → link6
    /// Ensures immediate physics simulation and transform update
    /// </summary>
    public class TargetTransformArticulationDriver : MonoBehaviour
    {
        [Header("=== Target Configuration ===")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private Vector3 baseRotationOffset = new Vector3(0f, 45f, 0f); // Y축 기본 45도
        
        [Header("=== Robot Configuration ===")]
        [SerializeField] private ArticulationBody rootBody;
        [SerializeField] private ArticulationBody link4Body;
        [SerializeField] private ArticulationBody link6Body;
        [SerializeField] private List<ArticulationBody> allJoints = new List<ArticulationBody>();
        
        [Header("=== Mapping Settings ===")]
        [SerializeField] private bool enableMapping = true;
        [SerializeField] private bool invertLink4 = true;  // X축 반전
        [SerializeField] private bool invertLink6 = false;
        [SerializeField] private float link4Scale = 1.0f;
        [SerializeField] private float link6Scale = 1.0f;
        
        [Header("=== Drive Settings ===")]
        [SerializeField] private float driveStiffness = 10000000f;
        [SerializeField] private float driveDamping = 1000000f;
        [SerializeField] private float driveForceLimit = 1000000f;
        
        [Header("=== Physics Settings ===")]
        [SerializeField] private bool forcePhysicsUpdate = true;
        [SerializeField] private bool useTeleportRoot = true;
        [SerializeField] private int physicsStepsPerFrame = 2;
        [SerializeField] private float updateFrequency = 100f; // Hz
        
        [Header("=== Limits ===")]
        [SerializeField] private Vector2 link4Limits = new Vector2(-180f, 180f);
        [SerializeField] private Vector2 link6Limits = new Vector2(-180f, 180f);
        
        [Header("=== Debug ===")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private float targetXRotation;
        [SerializeField] private float targetYRotation;
        [SerializeField] private float link4TargetAngle;
        [SerializeField] private float link6TargetAngle;
        [SerializeField] private float link4CurrentAngle;
        [SerializeField] private float link6CurrentAngle;
        
        private bool isInitialized = false;
        private float nextUpdateTime = 0f;
        
        void Start()
        {
            StartCoroutine(Initialize());
        }
        
        IEnumerator Initialize()
        {
            Debug.Log("[TargetTransformArticulationDriver] Initializing...");
            
            // Ensure physics is enabled
            EnsurePhysicsEnabled();
            
            // Find components
            yield return FindComponents();
            
            // Configure joints
            ConfigureJoints();
            
            isInitialized = true;
            Debug.Log("[TargetTransformArticulationDriver] Initialization complete!");
        }
        
        void EnsurePhysicsEnabled()
        {
            // Global physics settings
            if (!Physics.autoSimulation)
            {
                Physics.autoSimulation = true;
                Debug.LogWarning("[TargetTransformArticulationDriver] Enabled Physics.autoSimulation");
            }
            
            if (Time.timeScale <= 0)
            {
                Time.timeScale = 1f;
                Debug.LogWarning("[TargetTransformArticulationDriver] Set Time.timeScale to 1");
            }
            
            // Set fixed timestep based on update frequency
            Time.fixedDeltaTime = 1f / updateFrequency;
            
            // Increase solver iterations
            Physics.defaultSolverIterations = 50;
            Physics.defaultSolverVelocityIterations = 20;
        }
        
        IEnumerator FindComponents()
        {
            // Find TargetTransform
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                    Debug.Log($"[TargetTransformArticulationDriver] Found TargetTransform");
                }
            }
            
            // Find robot
            if (rootBody == null)
            {
                GameObject robot = GameObject.Find("rb10_1300e");
                if (robot == null) robot = GameObject.Find("rb10_1300e(Clone)");
                
                if (robot != null)
                {
                    var bodies = robot.GetComponentsInChildren<ArticulationBody>();
                    rootBody = bodies.FirstOrDefault(ab => ab.isRoot);
                    
                    if (rootBody != null)
                    {
                        Debug.Log($"[TargetTransformArticulationDriver] Found root body: {rootBody.name}");
                    }
                }
            }
            
            // Find all joints
            if (rootBody != null)
            {
                allJoints = rootBody.GetComponentsInChildren<ArticulationBody>()
                    .Where(ab => !ab.isRoot && ab.jointType == ArticulationJointType.RevoluteJoint)
                    .OrderBy(ab => ab.name)
                    .ToList();
                
                Debug.Log($"[TargetTransformArticulationDriver] Found {allJoints.Count} joints");
                
                // Find link4 and link6
                if (link4Body == null)
                {
                    // link4 is typically the 4th joint (index 3)
                    link4Body = allJoints.FirstOrDefault(ab => ab.name.ToLower().Contains("link4"));
                    if (link4Body == null && allJoints.Count > 3)
                    {
                        link4Body = allJoints[3];
                    }
                }
                
                if (link6Body == null)
                {
                    // link6 is typically the 6th joint (index 5)
                    link6Body = allJoints.FirstOrDefault(ab => ab.name.ToLower().Contains("link6"));
                    if (link6Body == null && allJoints.Count > 5)
                    {
                        link6Body = allJoints[5];
                    }
                }
                
                if (link4Body != null)
                    Debug.Log($"[TargetTransformArticulationDriver] link4: {link4Body.name}");
                if (link6Body != null)
                    Debug.Log($"[TargetTransformArticulationDriver] link6: {link6Body.name}");
            }
            
            yield return null;
        }
        
        void ConfigureJoints()
        {
            // Configure link4
            if (link4Body != null)
            {
                ConfigureJointDrive(link4Body);
                Debug.Log("[TargetTransformArticulationDriver] Configured link4 drive");
            }
            
            // Configure link6
            if (link6Body != null)
            {
                ConfigureJointDrive(link6Body);
                Debug.Log("[TargetTransformArticulationDriver] Configured link6 drive");
            }
        }
        
        void ConfigureJointDrive(ArticulationBody joint)
        {
            if (joint == null) return;
            
            var xDrive = joint.xDrive;
            xDrive.stiffness = driveStiffness;
            xDrive.damping = driveDamping;
            xDrive.forceLimit = driveForceLimit;
            xDrive.driveType = ArticulationDriveType.Target;
            joint.xDrive = xDrive;
            
            // Set solver iterations
            joint.solverIterations = 50;
            joint.solverVelocityIterations = 20;
        }
        
        void Update()
        {
            if (!isInitialized || !enableMapping || targetTransform == null)
                return;
            
            // Get target rotation
            Vector3 targetEuler = targetTransform.rotation.eulerAngles;
            
            // Normalize angles to -180 to 180 range
            targetXRotation = NormalizeAngle(targetEuler.x - baseRotationOffset.x);
            targetYRotation = NormalizeAngle(targetEuler.y - baseRotationOffset.y);
            
            // Calculate target angles for joints
            CalculateJointAngles();
            
            // Apply to joints
            ApplyJointAngles();
        }
        
        void FixedUpdate()
        {
            if (!isInitialized || !enableMapping)
                return;
            
            // Force physics update in FixedUpdate for better sync
            if (forcePhysicsUpdate)
            {
                ForcePhysicsUpdate();
            }
            
            // Update current angles for debug
            UpdateCurrentAngles();
        }
        
        void CalculateJointAngles()
        {
            // Link4: X-axis rotation (possibly inverted)
            link4TargetAngle = targetXRotation * link4Scale;
            if (invertLink4)
            {
                link4TargetAngle = -link4TargetAngle;
            }
            link4TargetAngle = Mathf.Clamp(link4TargetAngle, link4Limits.x, link4Limits.y);
            
            // Link6: Y-axis rotation (offset from 45 degrees)
            link6TargetAngle = targetYRotation * link6Scale;
            if (invertLink6)
            {
                link6TargetAngle = -link6TargetAngle;
            }
            link6TargetAngle = Mathf.Clamp(link6TargetAngle, link6Limits.x, link6Limits.y);
        }
        
        void ApplyJointAngles()
        {
            // Apply to link4
            if (link4Body != null)
            {
                ApplyAngleToJoint(link4Body, link4TargetAngle);
            }
            
            // Apply to link6
            if (link6Body != null)
            {
                ApplyAngleToJoint(link6Body, link6TargetAngle);
            }
        }
        
        void ApplyAngleToJoint(ArticulationBody joint, float angleDegrees)
        {
            if (joint == null) return;
            
            // Method 1: Set xDrive.target
            var xDrive = joint.xDrive;
            xDrive.target = angleDegrees;
            joint.xDrive = xDrive;
            
            // Method 2: Use SetDriveTarget for immediate update
            joint.SetDriveTarget(ArticulationDriveAxis.X, angleDegrees);
            
            // Method 3: Use SetDriveTargets with list
            List<float> targets = new List<float> { angleDegrees };
            joint.SetDriveTargets(targets);
        }
        
        void ForcePhysicsUpdate()
        {
            // Multiple physics steps for smoother motion
            for (int i = 0; i < physicsStepsPerFrame; i++)
            {
                Physics.Simulate(Time.fixedDeltaTime);
            }
            
            // TeleportRoot to force recalculation
            if (useTeleportRoot && rootBody != null)
            {
                rootBody.TeleportRoot(rootBody.transform.position, rootBody.transform.rotation);
            }
        }
        
        void UpdateCurrentAngles()
        {
            if (link4Body != null && link4Body.jointPosition.dofCount > 0)
            {
                link4CurrentAngle = link4Body.jointPosition[0] * Mathf.Rad2Deg;
            }
            
            if (link6Body != null && link6Body.jointPosition.dofCount > 0)
            {
                link6CurrentAngle = link6Body.jointPosition[0] * Mathf.Rad2Deg;
            }
        }
        
        float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
        
        [ContextMenu("Test Mapping")]
        public void TestMapping()
        {
            if (targetTransform == null)
            {
                Debug.LogError("[TargetTransformArticulationDriver] TargetTransform not set!");
                return;
            }
            
            Debug.Log("=== TARGET TRANSFORM MAPPING TEST ===");
            Debug.Log($"Target Rotation: X={targetXRotation:F2}°, Y={targetYRotation:F2}°");
            Debug.Log($"Link4: Target={link4TargetAngle:F2}°, Current={link4CurrentAngle:F2}°");
            Debug.Log($"Link6: Target={link6TargetAngle:F2}°, Current={link6CurrentAngle:F2}°");
            Debug.Log("=====================================");
        }
        
        [ContextMenu("Reset Target to Default")]
        public void ResetTargetToDefault()
        {
            if (targetTransform != null)
            {
                targetTransform.rotation = Quaternion.Euler(baseRotationOffset);
                Debug.Log($"[TargetTransformArticulationDriver] Reset target to: {baseRotationOffset}");
            }
        }
        
        [ContextMenu("Force Physics Step")]
        public void ManualPhysicsStep()
        {
            ForcePhysicsUpdate();
            UpdateCurrentAngles();
            Debug.Log("[TargetTransformArticulationDriver] Forced physics step");
        }
        
        void OnDrawGizmosSelected()
        {
            if (!debugMode || targetTransform == null) return;
            
            // Draw target transform axes
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(targetTransform.position, 0.1f);
            
            // X-axis (red) - controls link4
            Gizmos.color = Color.red;
            Gizmos.DrawRay(targetTransform.position, targetTransform.right * 0.3f);
            
            // Y-axis (green) - controls link6
            Gizmos.color = Color.green;
            Gizmos.DrawRay(targetTransform.position, targetTransform.up * 0.3f);
            
            // Z-axis (blue)
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.3f);
        }
        
        void OnDestroy()
        {
            StopAllCoroutines();
        }
    }
}