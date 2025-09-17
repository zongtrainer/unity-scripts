using UnityEngine;
using System.Collections.Generic;
using System.Collections;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Bridges _Axis transforms with ArticulationBody physics to ensure proper physics simulation
    /// Works in conjunction with AxisTransformSynchronizer for complete synchronization
    /// </summary>
    [RequireComponent(typeof(AxisTransformSynchronizer))]
    public class AxisPhysicsBridge : MonoBehaviour
    {
        [Header("Physics Bridge Mode")]
        [Tooltip("How to bridge axis transforms with physics")]
        public BridgeMode bridgeMode = BridgeMode.AxisDrivesPhysics;
        
        public enum BridgeMode
        {
            AxisDrivesPhysics,      // _Axis transforms drive ArticulationBody
            PhysicsDrivesAxis,      // ArticulationBody drives _Axis transforms
            MutualSync,             // Keep both synchronized
            TargetOverride          // Target directly overrides both
        }
        
        [Header("Target Control")]
        [Tooltip("Target transform for rotation control")]
        public Transform targetTransform;
        
        [Tooltip("Rotation baseline for delta calculation")]
        public Vector3 rotationBaseline = new Vector3(0f, 45f, 0f);
        
        [Header("Axis Objects")]
        [Tooltip("Direct references to _Axis objects")]
        public Transform[] axisTransforms = new Transform[6];
        
        [Header("Link Transforms")]
        [Tooltip("Direct references to link transforms")]
        public Transform[] linkTransforms = new Transform[6];
        
        [Header("ArticulationBodies")]
        [Tooltip("Direct references to ArticulationBody components")]
        public ArticulationBody[] articulationBodies = new ArticulationBody[6];
        
        [Header("Physics Settings")]
        [Tooltip("Force immediate physics updates")]
        public bool forceImmediateUpdate = true;
        
        [Tooltip("Physics drive configuration")]
        public float driveStiffness = 10000000f;
        public float driveDamping = 1000000f;
        public float driveForceLimit = float.MaxValue;
        public float maxAngularVelocity = 360f; // degrees per second
        
        [Header("Rotation Mapping")]
        [Tooltip("Enable rotation mapping for link 4,5,6")]
        public bool enableRotationMapping = true;
        
        [Tooltip("Rotation axis mapping")]
        public bool mapTargetXToLink4 = true;
        public bool mapTargetZToLink5 = true;
        public bool mapTargetYToLink6 = true;
        
        [Tooltip("Invert rotations")]
        public bool invertLink4 = false;
        public bool invertLink5 = false;
        public bool invertLink6 = false;
        
        [Header("Update Settings")]
        [Tooltip("Update frequency")]
        public UpdateMode updateMode = UpdateMode.FixedUpdate;
        
        public enum UpdateMode
        {
            Update,
            FixedUpdate,
            Both
        }
        
        [Header("Debug")]
        public bool enableDebugLog = false;
        public bool visualizePhysicsState = true;
        
        [System.Serializable]
        public class JointState
        {
            public int index;
            public float currentAngle;
            public float targetAngle;
            public float physicsAngle;
            public float velocity;
            public bool isInSync;
        }
        
        [Header("Joint States (Debug)")]
        public List<JointState> jointStates = new List<JointState>();
        
        // Private members
        private AxisTransformSynchronizer axisSynchronizer;
        private bool isInitialized = false;
        private Vector3 currentTargetRotation;
        private Vector3 targetRotationDelta;
        
        void Awake()
        {
            axisSynchronizer = GetComponent<AxisTransformSynchronizer>();
            if (axisSynchronizer == null)
            {
                Debug.LogError("[AxisPhysicsBridge] AxisTransformSynchronizer not found!");
                enabled = false;
                return;
            }
        }
        
        void Start()
        {
            StartCoroutine(InitializeWithDelay());
        }
        
        IEnumerator InitializeWithDelay()
        {
            // Wait for AxisTransformSynchronizer to initialize
            yield return new WaitForSeconds(0.5f);
            
            Initialize();
        }
        
        void Initialize()
        {
            Debug.Log("[AxisPhysicsBridge] Initializing physics bridge...");
            
            // Find target if not assigned
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj != null)
                {
                    targetTransform = targetObj.transform;
                }
            }
            
            // Auto-discover components if not assigned
            AutoDiscoverComponents();
            
            // Configure all ArticulationBodies
            ConfigureAllArticulationBodies();
            
            // Initialize joint states
            InitializeJointStates();
            
            isInitialized = true;
            Debug.Log("[AxisPhysicsBridge] Initialization complete");
        }
        
        void AutoDiscoverComponents()
        {
            GameObject robotRoot = GameObject.Find("rb10_1300e");
            if (robotRoot == null) robotRoot = GameObject.Find("RB10");
            if (robotRoot == null) robotRoot = GameObject.Find("Robot");
            
            if (robotRoot == null)
            {
                Debug.LogError("[AxisPhysicsBridge] Robot root not found!");
                return;
            }
            
            for (int i = 0; i < 6; i++)
            {
                string linkName = $"link{i + 1}";
                
                // Find link transform
                if (linkTransforms[i] == null)
                {
                    linkTransforms[i] = FindDeepChild(robotRoot.transform, linkName);
                }
                
                // Find ArticulationBody
                if (linkTransforms[i] != null && articulationBodies[i] == null)
                {
                    articulationBodies[i] = linkTransforms[i].GetComponent<ArticulationBody>();
                }
                
                // Find _Axis transform
                if (axisTransforms[i] == null)
                {
                    // Try various naming conventions
                    axisTransforms[i] = FindDeepChild(robotRoot.transform, $"_Axis ({i + 1})");
                    if (axisTransforms[i] == null)
                        axisTransforms[i] = FindDeepChild(robotRoot.transform, $"_Axis({i + 1})");
                    if (axisTransforms[i] == null)
                        axisTransforms[i] = FindDeepChild(robotRoot.transform, $"Axis ({i + 1})");
                    
                    // Try as direct GameObject
                    if (axisTransforms[i] == null)
                    {
                        GameObject axisObj = GameObject.Find($"_Axis ({i + 1})");
                        if (axisObj != null)
                            axisTransforms[i] = axisObj.transform;
                    }
                }
                
                Debug.Log($"[AxisPhysicsBridge] {linkName}: " +
                         $"Link={linkTransforms[i] != null}, " +
                         $"Axis={axisTransforms[i] != null}, " +
                         $"Physics={articulationBodies[i] != null}");
            }
        }
        
        void ConfigureAllArticulationBodies()
        {
            for (int i = 0; i < articulationBodies.Length; i++)
            {
                if (articulationBodies[i] != null)
                {
                    ConfigureArticulationBody(articulationBodies[i], i);
                }
            }
        }
        
        void ConfigureArticulationBody(ArticulationBody body, int index)
        {
            // Configure X drive
            var xDrive = body.xDrive;
            xDrive.stiffness = driveStiffness;
            xDrive.damping = driveDamping;
            xDrive.forceLimit = driveForceLimit;
            xDrive.driveType = ArticulationDriveType.Target;
            body.xDrive = xDrive;
            
            // Configure Y and Z drives for spherical joints
            if (body.jointType == ArticulationJointType.SphericalJoint)
            {
                body.yDrive = xDrive;
                body.zDrive = xDrive;
            }
            
            // Set max angular velocity
            body.maxAngularVelocity = maxAngularVelocity;
            
            // Increase solver iterations for stability
            body.solverIterations = 30;
            body.solverVelocityIterations = 15;
            
            // Set collision detection mode
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            
            Debug.Log($"[AxisPhysicsBridge] Configured ArticulationBody for link{index + 1}");
        }
        
        void InitializeJointStates()
        {
            jointStates.Clear();
            for (int i = 0; i < 6; i++)
            {
                jointStates.Add(new JointState { index = i });
            }
        }
        
        void Update()
        {
            if (!isInitialized) return;
            
            // Update target rotation delta
            UpdateTargetRotation();
            
            if (updateMode == UpdateMode.Update || updateMode == UpdateMode.Both)
            {
                PerformBridge();
            }
        }
        
        void FixedUpdate()
        {
            if (!isInitialized) return;
            
            if (updateMode == UpdateMode.FixedUpdate || updateMode == UpdateMode.Both)
            {
                PerformBridge();
                
                if (forceImmediateUpdate)
                {
                    ForcePhysicsUpdate();
                }
            }
            
            // Update joint states for debugging
            UpdateJointStates();
        }
        
        void UpdateTargetRotation()
        {
            if (targetTransform != null)
            {
                currentTargetRotation = targetTransform.eulerAngles;
                targetRotationDelta = new Vector3(
                    NormalizeAngle(currentTargetRotation.x - rotationBaseline.x),
                    NormalizeAngle(currentTargetRotation.y - rotationBaseline.y),
                    NormalizeAngle(currentTargetRotation.z - rotationBaseline.z)
                );
            }
        }
        
        void PerformBridge()
        {
            switch (bridgeMode)
            {
                case BridgeMode.AxisDrivesPhysics:
                    BridgeAxisToPhysics();
                    break;
                case BridgeMode.PhysicsDrivesAxis:
                    BridgePhysicsToAxis();
                    break;
                case BridgeMode.MutualSync:
                    BridgeMutualSync();
                    break;
                case BridgeMode.TargetOverride:
                    BridgeTargetOverride();
                    break;
            }
        }
        
        void BridgeAxisToPhysics()
        {
            // First apply rotation mapping for link 4,5,6
            if (enableRotationMapping)
            {
                ApplyRotationMapping();
            }
            
            // Then sync all axis transforms to physics
            for (int i = 0; i < 6; i++)
            {
                if (axisTransforms[i] != null && articulationBodies[i] != null)
                {
                    float targetAngle = GetAxisRotationAngle(axisTransforms[i], i);
                    SetArticulationBodyTarget(articulationBodies[i], targetAngle);
                    
                    // Also update link transform to match
                    if (linkTransforms[i] != null)
                    {
                        linkTransforms[i].localRotation = axisTransforms[i].localRotation;
                    }
                }
            }
        }
        
        void BridgePhysicsToAxis()
        {
            // Sync physics state to axis transforms
            for (int i = 0; i < 6; i++)
            {
                if (articulationBodies[i] != null && axisTransforms[i] != null)
                {
                    float physicsAngle = GetArticulationBodyAngle(articulationBodies[i]);
                    SetAxisRotation(axisTransforms[i], physicsAngle, i);
                    
                    // Also update link transform
                    if (linkTransforms[i] != null)
                    {
                        SetAxisRotation(linkTransforms[i], physicsAngle, i);
                    }
                }
            }
        }
        
        void BridgeMutualSync()
        {
            // Apply rotation mapping first
            if (enableRotationMapping)
            {
                ApplyRotationMapping();
            }
            
            // Then ensure all components are synchronized
            for (int i = 0; i < 6; i++)
            {
                if (linkTransforms[i] != null && axisTransforms[i] != null && articulationBodies[i] != null)
                {
                    // Get the target angle from link transform (as it's updated by IK)
                    float targetAngle = GetAxisRotationAngle(linkTransforms[i], i);
                    
                    // Apply to axis transform
                    SetAxisRotation(axisTransforms[i], targetAngle, i);
                    
                    // Apply to physics
                    SetArticulationBodyTarget(articulationBodies[i], targetAngle);
                }
            }
        }
        
        void BridgeTargetOverride()
        {
            // Apply rotation mapping directly to all components
            if (enableRotationMapping && targetTransform != null)
            {
                // Link 4 - X rotation
                if (mapTargetXToLink4)
                {
                    float angle = invertLink4 ? -targetRotationDelta.x : targetRotationDelta.x;
                    ApplyAngleToJoint(3, angle); // Index 3 = link4
                }
                
                // Link 5 - Z rotation
                if (mapTargetZToLink5)
                {
                    float angle = invertLink5 ? -targetRotationDelta.z : targetRotationDelta.z;
                    ApplyAngleToJoint(4, angle); // Index 4 = link5
                }
                
                // Link 6 - Y rotation
                if (mapTargetYToLink6)
                {
                    float angle = invertLink6 ? -targetRotationDelta.y : targetRotationDelta.y;
                    ApplyAngleToJoint(5, angle); // Index 5 = link6
                }
            }
        }
        
        void ApplyRotationMapping()
        {
            if (targetTransform == null) return;
            
            // Apply to Link 4 (X rotation)
            if (mapTargetXToLink4 && linkTransforms[3] != null)
            {
                float angle = invertLink4 ? -targetRotationDelta.x : targetRotationDelta.x;
                SetLinkRotation(3, angle);
            }
            
            // Apply to Link 5 (Z rotation)
            if (mapTargetZToLink5 && linkTransforms[4] != null)
            {
                float angle = invertLink5 ? -targetRotationDelta.z : targetRotationDelta.z;
                SetLinkRotation(4, angle);
            }
            
            // Apply to Link 6 (Y rotation)
            if (mapTargetYToLink6 && linkTransforms[5] != null)
            {
                float angle = invertLink6 ? -targetRotationDelta.y : targetRotationDelta.y;
                SetLinkRotation(5, angle);
            }
        }
        
        void SetLinkRotation(int index, float angle)
        {
            if (linkTransforms[index] != null)
            {
                Vector3 euler = linkTransforms[index].localEulerAngles;
                euler.x = angle; // Most joints rotate on X axis
                linkTransforms[index].localEulerAngles = euler;
                
                // Sync to axis
                if (axisTransforms[index] != null)
                {
                    axisTransforms[index].localEulerAngles = euler;
                }
            }
        }
        
        void ApplyAngleToJoint(int index, float angle)
        {
            // Apply to link transform
            if (linkTransforms[index] != null)
            {
                Vector3 euler = linkTransforms[index].localEulerAngles;
                euler.x = angle;
                linkTransforms[index].localEulerAngles = euler;
            }
            
            // Apply to axis transform
            if (axisTransforms[index] != null)
            {
                Vector3 euler = axisTransforms[index].localEulerAngles;
                euler.x = angle;
                axisTransforms[index].localEulerAngles = euler;
            }
            
            // Apply to physics
            if (articulationBodies[index] != null)
            {
                SetArticulationBodyTarget(articulationBodies[index], angle);
            }
        }
        
        float GetAxisRotationAngle(Transform axisTransform, int jointIndex)
        {
            if (axisTransform == null) return 0f;
            
            // Most joints rotate on X axis
            return NormalizeAngle(axisTransform.localEulerAngles.x);
        }
        
        void SetAxisRotation(Transform axisTransform, float angle, int jointIndex)
        {
            if (axisTransform == null) return;
            
            Vector3 euler = axisTransform.localEulerAngles;
            euler.x = angle; // Most joints use X axis
            axisTransform.localEulerAngles = euler;
        }
        
        float GetArticulationBodyAngle(ArticulationBody body)
        {
            if (body == null || body.jointPosition.dofCount == 0) return 0f;
            
            return body.jointPosition[0] * Mathf.Rad2Deg;
        }
        
        void SetArticulationBodyTarget(ArticulationBody body, float angle)
        {
            if (body == null) return;
            
            // Set drive target
            body.SetDriveTarget(ArticulationDriveAxis.X, angle);
            
            // Update drive
            var drive = body.xDrive;
            drive.target = angle;
            body.xDrive = drive;
            
            // Force immediate update if enabled
            if (forceImmediateUpdate)
            {
                float radians = angle * Mathf.Deg2Rad;
                body.jointPosition = new ArticulationReducedSpace(radians);
                body.jointVelocity = new ArticulationReducedSpace(0f);
                body.WakeUp();
            }
        }
        
        void ForcePhysicsUpdate()
        {
            foreach (var body in articulationBodies)
            {
                if (body != null)
                {
                    body.WakeUp();
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                }
            }
        }
        
        void UpdateJointStates()
        {
            for (int i = 0; i < 6; i++)
            {
                if (i < jointStates.Count)
                {
                    var state = jointStates[i];
                    
                    // Get current angle from link transform
                    if (linkTransforms[i] != null)
                    {
                        state.currentAngle = NormalizeAngle(linkTransforms[i].localEulerAngles.x);
                    }
                    
                    // Get target angle from axis transform
                    if (axisTransforms[i] != null)
                    {
                        state.targetAngle = NormalizeAngle(axisTransforms[i].localEulerAngles.x);
                    }
                    
                    // Get physics angle
                    if (articulationBodies[i] != null)
                    {
                        state.physicsAngle = GetArticulationBodyAngle(articulationBodies[i]);
                        
                        if (articulationBodies[i].jointVelocity.dofCount > 0)
                        {
                            state.velocity = articulationBodies[i].jointVelocity[0] * Mathf.Rad2Deg;
                        }
                    }
                    
                    // Check sync status
                    float syncTolerance = 1f; // 1 degree tolerance
                    state.isInSync = Mathf.Abs(state.currentAngle - state.targetAngle) < syncTolerance &&
                                    Mathf.Abs(state.currentAngle - state.physicsAngle) < syncTolerance;
                }
            }
        }
        
        Transform FindDeepChild(Transform parent, string name)
        {
            // Direct search
            Transform child = parent.Find(name);
            if (child != null) return child;
            
            // Deep search
            foreach (Transform t in parent)
            {
                if (t.name == name || t.name.ToLower() == name.ToLower())
                    return t;
                
                Transform result = FindDeepChild(t, name);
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
        
        void OnDrawGizmos()
        {
            if (!visualizePhysicsState) return;
            
            for (int i = 0; i < 6; i++)
            {
                if (jointStates.Count > i)
                {
                    var state = jointStates[i];
                    
                    // Color based on sync status
                    Color color = state.isInSync ? Color.green : Color.red;
                    
                    // Draw at link position
                    if (linkTransforms[i] != null)
                    {
                        Gizmos.color = color;
                        Gizmos.DrawWireSphere(linkTransforms[i].position, 0.025f);
                        
                        // Draw rotation indicator
                        float angleRad = state.currentAngle * Mathf.Deg2Rad;
                        Vector3 direction = new Vector3(Mathf.Cos(angleRad), Mathf.Sin(angleRad), 0) * 0.1f;
                        Gizmos.DrawRay(linkTransforms[i].position, linkTransforms[i].TransformDirection(direction));
                    }
                    
                    // Draw at axis position
                    if (axisTransforms[i] != null)
                    {
                        Gizmos.color = new Color(color.r, color.g, color.b, 0.5f);
                        Gizmos.DrawWireCube(axisTransforms[i].position, Vector3.one * 0.02f);
                    }
                }
            }
        }
        
        [ContextMenu("Force Physics Sync")]
        public void ForceSync()
        {
            PerformBridge();
            ForcePhysicsUpdate();
            Debug.Log("[AxisPhysicsBridge] Forced physics sync");
        }
        
        [ContextMenu("Log Physics State")]
        public void LogPhysicsState()
        {
            Debug.Log("=== Axis Physics Bridge State ===");
            Debug.Log($"Bridge Mode: {bridgeMode}");
            Debug.Log($"Target Rotation Delta: {targetRotationDelta}");
            
            Debug.Log("\n=== Joint States ===");
            for (int i = 0; i < jointStates.Count; i++)
            {
                var state = jointStates[i];
                Debug.Log($"Link{i + 1}:");
                Debug.Log($"  Current: {state.currentAngle:F1}°");
                Debug.Log($"  Target: {state.targetAngle:F1}°");
                Debug.Log($"  Physics: {state.physicsAngle:F1}°");
                Debug.Log($"  Velocity: {state.velocity:F1}°/s");
                Debug.Log($"  In Sync: {state.isInSync}");
            }
            Debug.Log("================================");
        }
    }
}