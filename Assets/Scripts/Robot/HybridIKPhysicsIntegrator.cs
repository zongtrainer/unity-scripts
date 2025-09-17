using UnityEngine;
using System.Collections;
using System.Reflection;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// Integrates Hybrid IK with ArticulationBody physics simulation
    /// Ensures physics properly reflects IK target transformations
    /// </summary>
    [RequireComponent(typeof(EnhancedHybridIKRotationController))]
    public class HybridIKPhysicsIntegrator : MonoBehaviour
    {
        [Header("Integration Mode")]
        [Tooltip("How to integrate IK with physics")]
        public IntegrationMode mode = IntegrationMode.ForcePhysicsUpdate;
        
        public enum IntegrationMode
        {
            ForcePhysicsUpdate,     // Force ArticulationBody to match IK
            BlendWithPhysics,       // Blend IK and physics
            IKOverridePhysics       // IK completely overrides physics
        }
        
        [Header("Update Settings")]
        [Tooltip("Update physics every N frames (1 = every frame)")]
        [Range(1, 10)]
        public int updateInterval = 1;
        
        [Tooltip("Blend factor for physics/IK integration")]
        [Range(0f, 1f)]
        public float physicsBlendFactor = 0.8f;
        
        [Header("Force Update Settings")]
        public bool forceJointPositionUpdate = true;
        public bool forceDriveTargetUpdate = true;
        public bool forceWakeUp = true;
        
        [Header("Debug")]
        public bool enableDebugLog = false;
        public bool visualizeJointStates = true;
        
        // Private members
        private EnhancedHybridIKRotationController ikController;
        private Component hybridIK;
        private int frameCounter = 0;
        private ArticulationBody[] joints;
        private float[] previousJointPositions;
        private float[] targetJointPositions;
        
        void Awake()
        {
            ikController = GetComponent<EnhancedHybridIKRotationController>();
            if (ikController == null)
            {
                Debug.LogError("[HybridIKPhysicsIntegrator] EnhancedHybridIKRotationController not found!");
                enabled = false;
                return;
            }
            
            // Try to find HybridIK component
            Component[] components = GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp != null && comp.GetType().Name.Contains("HybridIK"))
                {
                    hybridIK = comp;
                    break;
                }
            }
            
            if (hybridIK != null)
            {
                Debug.Log($"[HybridIKPhysicsIntegrator] Found HybridIK component: {hybridIK.GetType().Name}");
            }
        }
        
        void Start()
        {
            StartCoroutine(InitializeAfterDelay());
        }
        
        IEnumerator InitializeAfterDelay()
        {
            // Wait for IK controller to initialize
            yield return new WaitForSeconds(0.5f);
            
            CollectJoints();
            
            if (joints != null && joints.Length > 0)
            {
                previousJointPositions = new float[joints.Length];
                targetJointPositions = new float[joints.Length];
                
                Debug.Log($"[HybridIKPhysicsIntegrator] Initialized with {joints.Length} joints");
            }
        }
        
        void CollectJoints()
        {
            var jointList = new System.Collections.Generic.List<ArticulationBody>();
            
            if (ikController.link1ArticulationBody != null) jointList.Add(ikController.link1ArticulationBody);
            if (ikController.link2ArticulationBody != null) jointList.Add(ikController.link2ArticulationBody);
            if (ikController.link3ArticulationBody != null) jointList.Add(ikController.link3ArticulationBody);
            if (ikController.link4ArticulationBody != null) jointList.Add(ikController.link4ArticulationBody);
            if (ikController.link5ArticulationBody != null) jointList.Add(ikController.link5ArticulationBody);
            if (ikController.link6ArticulationBody != null) jointList.Add(ikController.link6ArticulationBody);
            
            joints = jointList.ToArray();
        }
        
        void FixedUpdate()
        {
            if (joints == null || joints.Length == 0) return;
            
            frameCounter++;
            
            if (frameCounter % updateInterval == 0)
            {
                switch (mode)
                {
                    case IntegrationMode.ForcePhysicsUpdate:
                        ForcePhysicsToMatchIK();
                        break;
                    case IntegrationMode.BlendWithPhysics:
                        BlendPhysicsWithIK();
                        break;
                    case IntegrationMode.IKOverridePhysics:
                        OverridePhysicsWithIK();
                        break;
                }
            }
        }
        
        void ForcePhysicsToMatchIK()
        {
            if (hybridIK == null) return;
            
            // Extract IK joint rotations using reflection
            System.Type ikType = hybridIK.GetType();
            var nodesField = ikType.GetField("nodes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            
            if (nodesField != null)
            {
                var nodes = nodesField.GetValue(hybridIK) as System.Collections.IList;
                if (nodes != null)
                {
                    for (int i = 0; i < joints.Length && i < nodes.Count; i++)
                    {
                        var joint = joints[i];
                        if (joint == null) continue;
                        
                        // Get IK node transform
                        var node = nodes[i];
                        if (node == null) continue;
                        
                        var nodeType = node.GetType();
                        var transformField = nodeType.GetField("transform", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        
                        if (transformField != null)
                        {
                            Transform nodeTransform = transformField.GetValue(node) as Transform;
                            if (nodeTransform != null)
                            {
                                // Extract rotation based on joint axis
                                float targetAngle = GetJointAngleFromTransform(nodeTransform, i);
                                
                                // Force update ArticulationBody
                                ForceUpdateJoint(joint, targetAngle, i);
                            }
                        }
                    }
                }
            }
            
            // Additional force update based on controller targets
            ForceUpdateFromController();
        }
        
        void ForceUpdateFromController()
        {
            // Update rotation joints with explicit target values
            if (ikController.link4ArticulationBody != null)
            {
                float link4Target = GetControllerTargetAngle(4);
                ForceUpdateJoint(ikController.link4ArticulationBody, link4Target, 3);
            }
            
            if (ikController.link5ArticulationBody != null)
            {
                float link5Target = GetControllerTargetAngle(5);
                ForceUpdateJoint(ikController.link5ArticulationBody, link5Target, 4);
            }
            
            if (ikController.link6ArticulationBody != null)
            {
                float link6Target = GetControllerTargetAngle(6);
                ForceUpdateJoint(ikController.link6ArticulationBody, link6Target, 5);
            }
        }
        
        float GetControllerTargetAngle(int linkNumber)
        {
            // Use reflection to get target angles from controller
            var fieldName = $"link{linkNumber}TargetAngle";
            var field = ikController.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            
            if (field != null)
            {
                return (float)field.GetValue(ikController);
            }
            
            return 0f;
        }
        
        void ForceUpdateJoint(ArticulationBody joint, float targetAngle, int jointIndex)
        {
            if (joint == null) return;
            
            // Store target
            if (jointIndex < targetJointPositions.Length)
            {
                targetJointPositions[jointIndex] = targetAngle;
            }
            
            // Force joint position update
            if (forceJointPositionUpdate)
            {
                float radians = targetAngle * Mathf.Deg2Rad;
                joint.jointPosition = new ArticulationReducedSpace(radians);
            }
            
            // Force drive target update
            if (forceDriveTargetUpdate)
            {
                joint.SetDriveTarget(ArticulationDriveAxis.X, targetAngle);
                
                var drive = joint.xDrive;
                drive.target = targetAngle;
                joint.xDrive = drive;
            }
            
            // Force wake up
            if (forceWakeUp)
            {
                joint.WakeUp();
            }
            
            // Log if enabled
            if (enableDebugLog && Time.frameCount % 60 == 0)
            {
                if (joint.jointPosition.dofCount > 0)
                {
                    float currentAngle = joint.jointPosition[0] * Mathf.Rad2Deg;
                    Debug.Log($"[Physics] {joint.name}: Target={targetAngle:F1}° Current={currentAngle:F1}°");
                }
            }
        }
        
        void BlendPhysicsWithIK()
        {
            // Blend current physics state with IK targets
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                if (joint == null || joint.jointPosition.dofCount == 0) continue;
                
                float currentAngle = joint.jointPosition[0] * Mathf.Rad2Deg;
                float targetAngle = targetJointPositions[i];
                
                // Blend between current and target
                float blendedAngle = Mathf.Lerp(currentAngle, targetAngle, physicsBlendFactor);
                
                // Apply blended value
                ForceUpdateJoint(joint, blendedAngle, i);
            }
        }
        
        void OverridePhysicsWithIK()
        {
            // Completely override physics with IK results
            if (hybridIK == null) return;
            
            // Get IK solver state
            System.Type ikType = hybridIK.GetType();
            var solvedField = ikType.GetField("solved", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            
            if (solvedField != null)
            {
                bool solved = (bool)solvedField.GetValue(hybridIK);
                
                if (solved)
                {
                    // Force all joints to match IK exactly
                    ForcePhysicsToMatchIK();
                    
                    // Additionally disable physics temporarily
                    foreach (var joint in joints)
                    {
                        if (joint != null)
                        {
                            // Maximize stiffness for immediate response
                            var drive = joint.xDrive;
                            drive.stiffness = float.MaxValue;
                            drive.damping = float.MaxValue;
                            joint.xDrive = drive;
                        }
                    }
                }
            }
        }
        
        float GetJointAngleFromTransform(Transform transform, int jointIndex)
        {
            if (transform == null) return 0f;
            
            // Extract angle based on joint configuration
            // Links 0,4 use Z axis, others use Y axis typically
            Vector3 axis = Vector3.up;
            if (jointIndex == 0 || jointIndex == 4)
            {
                axis = Vector3.forward;
            }
            
            Quaternion localRot = transform.localRotation;
            localRot.ToAngleAxis(out float angle, out Vector3 rotAxis);
            
            float sign = Vector3.Dot(rotAxis, axis) >= 0 ? 1f : -1f;
            return angle * sign;
        }
        
        void OnDrawGizmos()
        {
            if (!visualizeJointStates || joints == null) return;
            
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                if (joint == null) continue;
                
                // Color based on difference between target and current
                float diff = 0f;
                if (i < targetJointPositions.Length && joint.jointPosition.dofCount > 0)
                {
                    float current = joint.jointPosition[0] * Mathf.Rad2Deg;
                    diff = Mathf.Abs(targetJointPositions[i] - current);
                }
                
                // Green = matched, Red = large difference
                Color color = Color.Lerp(Color.green, Color.red, diff / 10f);
                Gizmos.color = color;
                
                Gizmos.DrawWireCube(joint.transform.position, Vector3.one * 0.02f);
            }
        }
        
        [ContextMenu("Force Physics Update Now")]
        public void ForceUpdateNow()
        {
            ForcePhysicsToMatchIK();
            Debug.Log("[HybridIKPhysicsIntegrator] Forced physics update");
        }
        
        [ContextMenu("Log Physics State")]
        public void LogPhysicsState()
        {
            Debug.Log("=== Physics Integration State ===");
            Debug.Log($"Mode: {mode}");
            Debug.Log($"Update Interval: {updateInterval}");
            
            if (joints != null)
            {
                for (int i = 0; i < joints.Length; i++)
                {
                    var joint = joints[i];
                    if (joint != null && joint.jointPosition.dofCount > 0)
                    {
                        float current = joint.jointPosition[0] * Mathf.Rad2Deg;
                        float target = i < targetJointPositions.Length ? targetJointPositions[i] : 0f;
                        float diff = Mathf.Abs(target - current);
                        
                        Debug.Log($"{joint.name}: Current={current:F1}° Target={target:F1}° Diff={diff:F1}°");
                    }
                }
            }
            
            Debug.Log("================================");
        }
    }
}