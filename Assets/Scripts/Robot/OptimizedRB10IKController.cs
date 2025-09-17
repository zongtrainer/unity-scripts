using UnityEngine;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// 최적화된 RB10 로봇 IK 컨트롤러
    /// 자연스러운 로봇 모션을 위한 개선된 설정
    /// </summary>
    public class OptimizedRB10IKController : MonoBehaviour
    {
        [Header("=== Robot Configuration ===")]
        [Tooltip("로봇 루트 GameObject")]
        public GameObject robotRoot;
        
        [Tooltip("IK 타겟 Transform")]
        public Transform targetTransform;
        
        [Header("=== IK Settings (Optimized) ===")]
        [Tooltip("IK 반복 횟수 (높을수록 정확하지만 느림)")]
        [Range(5, 30)]
        public int ikIterations = 16;
        
        [Tooltip("IK 수렴 임계값")]
        [Range(0.0001f, 0.01f)]
        public float ikTolerance = 0.001f;
        
        [Tooltip("IK 댐핑 계수 (특이점 회피)")]
        [Range(0.01f, 0.5f)]
        public float ikDamping = 0.15f;
        
        [Header("=== Motion Smoothing ===")]
        [Tooltip("모션 스무딩 계수 (높을수록 부드럽지만 반응 느림)")]
        [Range(0.1f, 1.0f)]
        public float motionSmoothing = 0.5f;
        
        [Tooltip("속도 제한 (deg/s)")]
        public float maxJointVelocity = 90f;
        
        [Tooltip("가속도 제한 (deg/s²)")]
        public float maxJointAcceleration = 180f;
        
        [Header("=== ArticulationBody Drive Settings ===")]
        [Tooltip("관절 강성 (높을수록 정확하지만 진동 가능)")]
        public float driveStiffness = 20000f;
        
        [Tooltip("관절 댐핑 (진동 억제)")]
        public float driveDamping = 200f;
        
        [Tooltip("최대 힘")]
        public float driveForceLimit = 100000f;
        
        [Header("=== Joint Limits (RB10-1300e) ===")]
        public JointLimit[] jointLimits = new JointLimit[]
        {
            new JointLimit { name = "Joint1_Base", min = -180f, max = 180f },
            new JointLimit { name = "Joint2_Shoulder", min = -130f, max = 130f },
            new JointLimit { name = "Joint3_Elbow", min = -162f, max = 162f },
            new JointLimit { name = "Joint4_Wrist1", min = -180f, max = 180f },
            new JointLimit { name = "Joint5_Wrist2", min = -180f, max = 180f },
            new JointLimit { name = "Joint6_Wrist3", min = -180f, max = 180f }
        };
        
        [System.Serializable]
        public class JointLimit
        {
            public string name;
            public float min;
            public float max;
        }
        
        [Header("=== Advanced Settings ===")]
        [Tooltip("특이점 회피")]
        public bool avoidSingularities = true;
        
        [Tooltip("Direct wrist control mode - bypasses smoothing for immediate response")]
        public bool directWristControl = true;
        
        [Tooltip("Force override wrist control - completely bypasses IK for wrist joints")]
        public bool forceWristOverride = true;
        
        [Tooltip("Use direct Transform control instead of ArticulationBody physics")]
        public bool useDirectTransformControl = true;
        
        [Tooltip("Rotation sensitivity multiplier for wrist joints")]
        [Range(0.5f, 3.0f)]
        public float wristRotationMultiplier = 2.0f;
        
        [Tooltip("관절 가중치 (중요도)")]
        public float[] jointWeights = new float[] { 1f, 1f, 1f, 1.0f, 1.0f, 1.0f }; // Wrist joints set to 1.0 for direct control
        
        [Tooltip("엘보우 선호 각도 (자연스러운 자세)")]
        [Range(-90f, 90f)]
        public float preferredElbowAngle = 45f;
        
        [Header("=== Debug Visualization ===")]
        public bool showDebugVisualization = true;
        public bool showJointAngles = false;
        public bool showTargetPath = true;
        
        // Private members
        private List<ArticulationBody> articulationJoints = new List<ArticulationBody>();
        private Component hybridIK;
        private float[] currentJointAngles;
        private float[] targetJointAngles;
        private float[] jointVelocities;
        private Vector3 lastTargetPosition;
        private Quaternion lastTargetRotation;
        private List<Vector3> targetPathHistory = new List<Vector3>();
        private const int MAX_PATH_POINTS = 50;
        
        // Delta rotation tracking
        private Quaternion initialTargetRotation;
        private Vector3 initialTargetEuler;
        private bool initialRotationCaptured = false;
        private float[] initialJointAngles;
        
        // Baseline rotation values
        private float baselineYRotation = 45f; // Y-axis starts at 45°
        private float baselineXRotation = 0f;  // X-axis starts at 0°
        
        // Debug values
        private Vector3 debugDeltaRotation;
        private float debugLink4Angle;
        private float debugLink6Angle;
        
        void Start()
        {
            Initialize();
        }
        
        void Initialize()
        {
            // Find robot root if not assigned
            if (robotRoot == null)
            {
                robotRoot = GameObject.Find("rb10_1300e");
                if (robotRoot == null)
                {
                    Debug.LogError("[OptimizedRB10IK] Robot root not found!");
                    enabled = false;
                    return;
                }
            }
            
            // Initialize arrays FIRST to prevent null reference errors
            currentJointAngles = new float[6];
            targetJointAngles = new float[6];
            jointVelocities = new float[6];
            
            // Find ArticulationBodies
            FindArticulationJoints();
            
            // Configure ArticulationBody drives with optimized settings
            ConfigureOptimizedDrives();
            
            // Find or create target transform
            if (targetTransform == null)
            {
                GameObject targetObj = GameObject.Find("TargetTransform");
                if (targetObj == null)
                {
                    targetObj = new GameObject("TargetTransform");
                    // Position at TCP initially
                    Transform tcp = FindTCP();
                    if (tcp != null)
                    {
                        targetObj.transform.position = tcp.position;
                        targetObj.transform.rotation = tcp.rotation;
                    }
                }
                targetTransform = targetObj.transform;
            }
            
            // Store initial target position and rotation
            lastTargetPosition = targetTransform.position;
            lastTargetRotation = targetTransform.rotation;
            
            // Capture initial rotation for delta tracking
            initialTargetRotation = targetTransform.rotation;
            initialTargetEuler = targetTransform.rotation.eulerAngles;
            initialRotationCaptured = true;
            
            // Store initial joint angles
            initialJointAngles = new float[6];
            for (int i = 0; i < articulationJoints.Count && i < 6; i++)
            {
                if (articulationJoints[i] != null && articulationJoints[i].jointPosition.dofCount > 0)
                {
                    initialJointAngles[i] = articulationJoints[i].jointPosition[0] * Mathf.Rad2Deg;
                }
            }
            
            Debug.Log($"[OptimizedRB10IK] Initialized with {articulationJoints.Count} joints");
            Debug.Log($"[OptimizedRB10IK] Initial target rotation: {initialTargetEuler}");
        }
        
        void FindArticulationJoints()
        {
            articulationJoints.Clear();
            
            // Find joints in order: link1 to link6
            for (int i = 1; i <= 6; i++)
            {
                string linkName = $"link{i}";
                Transform linkTransform = FindDeepChild(robotRoot.transform, linkName);
                
                if (linkTransform != null)
                {
                    ArticulationBody ab = linkTransform.GetComponent<ArticulationBody>();
                    if (ab != null)
                    {
                        articulationJoints.Add(ab);
                        // Read current joint angle (safe check for array)
                        if (ab.jointType == ArticulationJointType.RevoluteJoint && currentJointAngles != null && i - 1 < currentJointAngles.Length)
                        {
                            // Check if jointPosition has values
                            if (ab.jointPosition.dofCount > 0)
                            {
                                currentJointAngles[i - 1] = ab.jointPosition[0] * Mathf.Rad2Deg;
                            }
                            else
                            {
                                currentJointAngles[i - 1] = 0f;
                                Debug.LogWarning($"[OptimizedRB10IK] Joint {i} has no DOF values");
                            }
                        }
                    }
                }
            }
        }
        
        void ConfigureOptimizedDrives()
        {
            for (int i = 0; i < articulationJoints.Count; i++)
            {
                var ab = articulationJoints[i];
                if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    // Configure xDrive with optimized values
                    var drive = ab.xDrive;
                    drive.stiffness = driveStiffness;
                    drive.damping = driveDamping;
                    drive.forceLimit = driveForceLimit;
                    drive.driveType = ArticulationDriveType.Force; // Use force mode for smoother motion
                    
                    // Apply joint limits
                    if (i < jointLimits.Length)
                    {
                        drive.lowerLimit = jointLimits[i].min;
                        drive.upperLimit = jointLimits[i].max;
                    }
                    
                    ab.xDrive = drive;
                    
                    // Set velocity and acceleration limits
                    ab.maxJointVelocity = maxJointVelocity;
                    
                    // Configure solver iterations for stability
                    ab.solverIterations = 12;
                    ab.solverVelocityIterations = 4;
                    
                    Debug.Log($"[OptimizedRB10IK] Configured {ab.name} with optimized drive settings");
                }
            }
        }
        
        void FixedUpdate()
        {
            if (targetTransform == null || articulationJoints.Count == 0)
                return;
            
            // Update target path history for visualization
            if (showTargetPath && Vector3.Distance(targetTransform.position, lastTargetPosition) > 0.01f)
            {
                targetPathHistory.Add(targetTransform.position);
                if (targetPathHistory.Count > MAX_PATH_POINTS)
                    targetPathHistory.RemoveAt(0);
                
                lastTargetPosition = targetTransform.position;
                lastTargetRotation = targetTransform.rotation;
            }
            
            // Only calculate IK if not using force override for wrists
            if (!forceWristOverride)
            {
                // Calculate IK solution
                CalculateOptimizedIK();
                
                // Apply smooth motion to joints
                ApplySmoothMotion();
            }
            else
            {
                // When force override is enabled, only handle first 3 joints with IK
                // and directly control wrist joints
                CalculateOptimizedIKForBase();
                ApplySmoothMotionForBase();
                ApplyDirectWristControl();
            }
        }
        
        void CalculateOptimizedIKForBase()
        {
            // Only calculate IK for joints 1-3 (base, shoulder, elbow)
            if (targetTransform == null) return;
            
            Vector3 targetPos = targetTransform.position;
            
            // Calculate base rotation (Joint 1)
            Vector3 toTarget = targetPos - robotRoot.transform.position;
            float baseAngle = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            targetJointAngles[0] = ClampAngle(baseAngle, jointLimits[0].min, jointLimits[0].max);
            
            // Calculate shoulder and elbow angles (Joint 2 & 3)
            float horizontalDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            float verticalDist = toTarget.y;
            
            float L1 = 0.35f; // Upper arm
            float L2 = 0.305f; // Forearm
            
            float targetDist = Mathf.Sqrt(horizontalDist * horizontalDist + verticalDist * verticalDist);
            targetDist = Mathf.Clamp(targetDist, 0.1f, L1 + L2 - 0.01f);
            
            // Elbow angle (Joint 3)
            float cosElbow = (L1 * L1 + L2 * L2 - targetDist * targetDist) / (2 * L1 * L2);
            cosElbow = Mathf.Clamp(cosElbow, -1f, 1f);
            float elbowAngle = Mathf.Acos(cosElbow) * Mathf.Rad2Deg;
            
            if (preferredElbowAngle > 0)
                elbowAngle = 180f - elbowAngle;
            else
                elbowAngle = elbowAngle - 180f;
            
            targetJointAngles[2] = ClampAngle(elbowAngle, jointLimits[2].min, jointLimits[2].max);
            
            // Shoulder angle (Joint 2)
            float shoulderAngle1 = Mathf.Atan2(verticalDist, horizontalDist) * Mathf.Rad2Deg;
            float shoulderAngle2 = Mathf.Asin((L2 * Mathf.Sin(elbowAngle * Mathf.Deg2Rad)) / targetDist) * Mathf.Rad2Deg;
            float shoulderAngle = shoulderAngle1 + shoulderAngle2;
            targetJointAngles[1] = ClampAngle(shoulderAngle, jointLimits[1].min, jointLimits[1].max);
        }
        
        void ApplySmoothMotionForBase()
        {
            // Only apply to first 3 joints
            for (int i = 0; i < 3 && i < articulationJoints.Count; i++)
            {
                var ab = articulationJoints[i];
                if (ab == null || ab.jointType != ArticulationJointType.RevoluteJoint)
                    continue;
                
                float actualCurrentAngle = ab.jointPosition[0] * Mathf.Rad2Deg;
                float targetAngle = targetJointAngles[i];
                float currentAngle = actualCurrentAngle;
                
                // Apply velocity limiting
                float maxDelta = maxJointVelocity * Time.fixedDeltaTime;
                float delta = Mathf.Clamp(targetAngle - currentAngle, -maxDelta, maxDelta);
                
                // Apply acceleration limiting
                float targetVelocity = delta / Time.fixedDeltaTime;
                float currentVelocity = jointVelocities[i];
                float maxAccelDelta = maxJointAcceleration * Time.fixedDeltaTime;
                float velocityDelta = Mathf.Clamp(targetVelocity - currentVelocity, -maxAccelDelta, maxAccelDelta);
                jointVelocities[i] = currentVelocity + velocityDelta;
                
                // Update angle with smoothing
                float smoothedAngle = currentAngle + jointVelocities[i] * Time.fixedDeltaTime;
                smoothedAngle = Mathf.Lerp(currentAngle, smoothedAngle, motionSmoothing);
                
                currentJointAngles[i] = actualCurrentAngle;
                
                // Apply target to ArticulationBody
                var drive = ab.xDrive;
                drive.target = smoothedAngle;
                ab.xDrive = drive;
            }
        }
        
        void CalculateOptimizedIK()
        {
            // This is a simplified IK calculation
            // In production, you would use proper Jacobian IK or FABRIK
            
            // For now, use a simple approach based on the target position
            Vector3 targetPos = targetTransform.position;
            Quaternion targetRot = targetTransform.rotation;
            
            // Calculate base rotation (Joint 1)
            Vector3 toTarget = targetPos - robotRoot.transform.position;
            float baseAngle = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            targetJointAngles[0] = ClampAngle(baseAngle, jointLimits[0].min, jointLimits[0].max);
            
            // Calculate shoulder and elbow angles (Joint 2 & 3)
            // Using simplified 2D IK in the vertical plane
            float horizontalDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            float verticalDist = toTarget.y;
            
            // Arm lengths (approximate for RB10-1300e)
            float L1 = 0.35f; // Upper arm
            float L2 = 0.305f; // Forearm
            
            // 2-link IK solution
            float targetDist = Mathf.Sqrt(horizontalDist * horizontalDist + verticalDist * verticalDist);
            targetDist = Mathf.Clamp(targetDist, 0.1f, L1 + L2 - 0.01f);
            
            // Elbow angle (Joint 3)
            float cosElbow = (L1 * L1 + L2 * L2 - targetDist * targetDist) / (2 * L1 * L2);
            cosElbow = Mathf.Clamp(cosElbow, -1f, 1f);
            float elbowAngle = Mathf.Acos(cosElbow) * Mathf.Rad2Deg;
            
            // Apply preferred elbow configuration
            if (preferredElbowAngle > 0)
                elbowAngle = 180f - elbowAngle; // Elbow up configuration
            else
                elbowAngle = elbowAngle - 180f; // Elbow down configuration
            
            targetJointAngles[2] = ClampAngle(elbowAngle, jointLimits[2].min, jointLimits[2].max);
            
            // Shoulder angle (Joint 2)
            float shoulderAngle1 = Mathf.Atan2(verticalDist, horizontalDist) * Mathf.Rad2Deg;
            float shoulderAngle2 = Mathf.Asin((L2 * Mathf.Sin(elbowAngle * Mathf.Deg2Rad)) / targetDist) * Mathf.Rad2Deg;
            float shoulderAngle = shoulderAngle1 + shoulderAngle2;
            targetJointAngles[1] = ClampAngle(shoulderAngle, jointLimits[1].min, jointLimits[1].max);
            
            // Wrist angles (Joint 4, 5, 6) - Precise axis mapping with baselines
            // Map TargetTransform rotations to specific joint axes
            
            if (initialRotationCaptured)
            {
                // Get current euler angles of TargetTransform
                Vector3 currentEuler = targetRot.eulerAngles;
                
                // Normalize to -180 to 180 range
                float currentX = NormalizeAngle(currentEuler.x);
                float currentY = NormalizeAngle(currentEuler.y);
                float currentZ = NormalizeAngle(currentEuler.z);
                
                // Calculate deltas from baselines
                // X-axis: baseline is 0°
                float deltaX = currentX - baselineXRotation;
                
                // Y-axis: baseline is 45°
                float deltaY = currentY - baselineYRotation;
                
                // Store for debug
                debugDeltaRotation = new Vector3(deltaX, deltaY, currentZ);
                
                // Apply rotation multiplier for more responsive control
                deltaX *= wristRotationMultiplier;
                deltaY *= wristRotationMultiplier;
                
                // link4 (Joint4) - X-axis of TargetTransform with INVERSION
                // Maps TargetTransform X rotation to link4's X-axis (revolute joint)
                // Apply inversion: negative delta for proper direction
                float link4TargetAngle = initialJointAngles[3] - deltaX; // Note the minus for inversion
                targetJointAngles[3] = ClampAngle(link4TargetAngle, jointLimits[3].min, jointLimits[3].max);
                debugLink4Angle = targetJointAngles[3];
                
                // link5 (Joint5) - Keep default or can be controlled separately
                // For now, maintain current position
                targetJointAngles[4] = initialJointAngles[4];
                
                // link6 (Joint6) - Y-axis of TargetTransform (from 45° baseline)
                // Maps TargetTransform Y rotation delta to link6's X-axis (revolute joint)
                float link6TargetAngle = initialJointAngles[5] + deltaY;
                targetJointAngles[5] = ClampAngle(link6TargetAngle, jointLimits[5].min, jointLimits[5].max);
                debugLink6Angle = targetJointAngles[5];
                
                // Debug output for verification
                if (showDebugVisualization)
                {
                    Debug.Log($"[IK Mapping] Target Euler: X={currentX:F1}° Y={currentY:F1}° | Baselines: X={baselineXRotation}° Y={baselineYRotation}°");
                    Debug.Log($"[IK Delta] ΔX={deltaX/wristRotationMultiplier:F1}° (inverted) | ΔY={deltaY/wristRotationMultiplier:F1}° (from 45°)");
                    Debug.Log($"[IK Joints] link4: {targetJointAngles[3]:F1}° (X-axis) | link6: {targetJointAngles[5]:F1}° (X-axis)");
                }
            }
            else
            {
                // Fallback: use current angles if initial not captured
                targetJointAngles[3] = currentJointAngles[3];
                targetJointAngles[4] = currentJointAngles[4];
                targetJointAngles[5] = currentJointAngles[5];
            }
            
            // Apply joint weights (skip for wrist joints when direct control is needed)
            for (int i = 0; i < targetJointAngles.Length && i < jointWeights.Length; i++)
            {
                // For wrist joints (4, 5, 6), use full target value when weight is 1.0
                if (i >= 3 && jointWeights[i] >= 1.0f)
                {
                    // Direct control - no blending with current position
                    continue;
                }
                else
                {
                    // Apply weighted blending for other joints
                    float weightedTarget = targetJointAngles[i] * jointWeights[i];
                    float weightedCurrent = currentJointAngles[i] * (1f - jointWeights[i]);
                    targetJointAngles[i] = weightedTarget + weightedCurrent;
                }
            }
        }
        
        void ApplySmoothMotion()
        {
            for (int i = 0; i < articulationJoints.Count; i++)
            {
                var ab = articulationJoints[i];
                if (ab == null || ab.jointType != ArticulationJointType.RevoluteJoint)
                    continue;
                
                // IMPORTANT: Read the ACTUAL current position from ArticulationBody
                // This ensures we're tracking real joint positions, not just targets
                float actualCurrentAngle = ab.jointPosition[0] * Mathf.Rad2Deg;
                
                // Calculate smooth transition
                float targetAngle = targetJointAngles[i];
                float currentAngle = actualCurrentAngle; // Use actual position
                
                // Apply different smoothing for wrist joints vs other joints
                float effectiveSmoothing = motionSmoothing;
                float effectiveMaxVelocity = maxJointVelocity;
                
                // Direct control mode for wrist joints - bypass smoothing entirely
                if (i >= 3 && directWristControl)
                {
                    // Direct control - no smoothing, immediate response
                    effectiveSmoothing = 0.0f; // No smoothing at all
                    effectiveMaxVelocity = 360f; // Very high speed limit for instant response
                }
                else if (i >= 3)
                {
                    // Standard wrist control with reduced smoothing
                    effectiveSmoothing = Mathf.Min(motionSmoothing, 0.1f);
                    effectiveMaxVelocity = maxJointVelocity * 3f;
                }
                
                // Apply velocity limiting
                float maxDelta = effectiveMaxVelocity * Time.fixedDeltaTime;
                float delta = Mathf.Clamp(targetAngle - currentAngle, -maxDelta, maxDelta);
                
                // Apply acceleration limiting
                float targetVelocity = delta / Time.fixedDeltaTime;
                float currentVelocity = jointVelocities[i];
                float maxAccelDelta = maxJointAcceleration * Time.fixedDeltaTime;
                float velocityDelta = Mathf.Clamp(targetVelocity - currentVelocity, -maxAccelDelta, maxAccelDelta);
                jointVelocities[i] = currentVelocity + velocityDelta;
                
                // Update angle with appropriate smoothing
                float smoothedAngle;
                
                // For direct wrist control, skip smoothing entirely
                if (i >= 3 && directWristControl && effectiveSmoothing == 0.0f)
                {
                    // Direct control - use target angle immediately
                    smoothedAngle = targetAngle;
                    jointVelocities[i] = (targetAngle - currentAngle) / Time.fixedDeltaTime;
                }
                else
                {
                    // Normal smoothing behavior
                    smoothedAngle = currentAngle + jointVelocities[i] * Time.fixedDeltaTime;
                    smoothedAngle = Mathf.Lerp(currentAngle, smoothedAngle, effectiveSmoothing);
                }
                
                // Store the ACTUAL current angle, not the target
                currentJointAngles[i] = actualCurrentAngle;
                
                // Apply target to ArticulationBody
                var drive = ab.xDrive;
                drive.target = smoothedAngle;
                ab.xDrive = drive;
            }
        }
        
        Transform FindTCP()
        {
            // Try to find TCP or end effector
            Transform tcp = FindDeepChild(robotRoot.transform, "tcp");
            if (tcp == null) tcp = FindDeepChild(robotRoot.transform, "tool0");
            if (tcp == null) tcp = FindDeepChild(robotRoot.transform, "link6");
            return tcp;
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
        
        float ClampAngle(float angle, float min, float max)
        {
            return Mathf.Clamp(NormalizeAngle(angle), min, max);
        }
        
        void OnDrawGizmos()
        {
            if (!showDebugVisualization) return;
            
            // Draw target
            if (targetTransform != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(targetTransform.position, 0.05f);
                Gizmos.DrawRay(targetTransform.position, targetTransform.forward * 0.2f);
            }
            
            // Draw target path
            if (showTargetPath && targetPathHistory.Count > 1)
            {
                Gizmos.color = new Color(1f, 1f, 0f, 0.5f);
                for (int i = 1; i < targetPathHistory.Count; i++)
                {
                    Gizmos.DrawLine(targetPathHistory[i - 1], targetPathHistory[i]);
                }
            }
            
            // Draw joint positions
            if (articulationJoints != null)
            {
                foreach (var joint in articulationJoints)
                {
                    if (joint != null)
                    {
                        Gizmos.color = Color.green;
                        Gizmos.DrawWireSphere(joint.transform.position, 0.03f);
                        
                        if (showJointAngles && currentJointAngles != null)
                        {
                            int index = articulationJoints.IndexOf(joint);
                            if (index >= 0 && index < currentJointAngles.Length)
                            {
                                Vector3 pos = joint.transform.position + Vector3.up * 0.1f;
                                string label = $"J{index + 1}: {currentJointAngles[index]:F1}°";
                                
                                // Add target angle for wrist joints
                                if (index >= 3 && index < targetJointAngles.Length)
                                {
                                    label += $" → {targetJointAngles[index]:F1}°";
                                }
                                
                                UnityEditor.Handles.Label(pos, label);
                            }
                        }
                    }
                }
            }
        }
        
        // Public method to get current joint angles for recording
        public float[] GetCurrentJointAngles()
        {
            if (articulationJoints == null || articulationJoints.Count == 0)
            {
                Debug.LogWarning("[OptimizedRB10IK] No articulation joints found!");
                return new float[6];
            }
            
            // Always read the ACTUAL current positions from ArticulationBody
            float[] actualAngles = new float[6];
            for (int i = 0; i < articulationJoints.Count && i < 6; i++)
            {
                var ab = articulationJoints[i];
                if (ab != null && ab.jointType == ArticulationJointType.RevoluteJoint)
                {
                    // Check if jointPosition has valid data
                    if (ab.jointPosition.dofCount > 0)
                    {
                        // Read the actual joint position, not the target
                        actualAngles[i] = ab.jointPosition[0] * Mathf.Rad2Deg;
                    }
                    else
                    {
                        // If no position data, use xDrive.target as fallback
                        actualAngles[i] = ab.xDrive.target;
                        Debug.LogWarning($"[OptimizedRB10IK] Joint {i+1} using xDrive.target as fallback: {actualAngles[i]:F2}°");
                    }
                }
                else
                {
                    actualAngles[i] = 0f;
                }
            }
            
            // Update our internal array for consistency
            currentJointAngles = actualAngles;
            
            // Debug logging
            string angleString = string.Join(", ", actualAngles.Select(a => a.ToString("F2")));
            Debug.Log($"[OptimizedRB10IK] GetCurrentJointAngles: [{angleString}]");
            
            return (float[])actualAngles.Clone();
        }
        
        // Public method to check if IK is controlling the robot
        public bool IsIKActive()
        {
            return targetTransform != null && articulationJoints.Count > 0;
        }
        
        [ContextMenu("Reset to Default Settings")]
        public void ResetToDefaults()
        {
            ikIterations = 16;
            ikTolerance = 0.001f;
            ikDamping = 0.15f;
            motionSmoothing = 0.5f;
            maxJointVelocity = 90f;
            maxJointAcceleration = 180f;
            driveStiffness = 20000f;
            driveDamping = 200f;
            driveForceLimit = 100000f;
            
            if (Application.isPlaying)
            {
                ConfigureOptimizedDrives();
            }
            
            Debug.Log("[OptimizedRB10IK] Reset to default settings");
        }
        
        [ContextMenu("Apply High Precision Settings")]
        public void ApplyHighPrecisionSettings()
        {
            ikIterations = 25;
            ikTolerance = 0.0001f;
            ikDamping = 0.1f;
            motionSmoothing = 0.3f;
            maxJointVelocity = 45f;
            maxJointAcceleration = 90f;
            driveStiffness = 50000f;
            driveDamping = 500f;
            driveForceLimit = 200000f;
            
            if (Application.isPlaying)
            {
                ConfigureOptimizedDrives();
            }
            
            Debug.Log("[OptimizedRB10IK] Applied high precision settings");
        }
        
        [ContextMenu("Apply Smooth Motion Settings")]
        public void ApplySmoothMotionSettings()
        {
            ikIterations = 12;
            ikTolerance = 0.005f;
            ikDamping = 0.2f;
            motionSmoothing = 0.8f;
            maxJointVelocity = 60f;
            maxJointAcceleration = 120f;
            driveStiffness = 10000f;
            driveDamping = 300f;
            driveForceLimit = 50000f;
            
            if (Application.isPlaying)
            {
                ConfigureOptimizedDrives();
            }
            
            Debug.Log("[OptimizedRB10IK] Applied smooth motion settings");
        }
        
        [ContextMenu("Reset Target Rotation Reference")]
        public void ResetTargetRotationReference()
        {
            if (targetTransform != null)
            {
                // Reset the initial rotation reference point
                initialTargetRotation = targetTransform.rotation;
                initialTargetEuler = targetTransform.rotation.eulerAngles;
                initialRotationCaptured = true;
                
                // Update baseline values from current rotation
                baselineXRotation = NormalizeAngle(initialTargetEuler.x);
                baselineYRotation = NormalizeAngle(initialTargetEuler.y);
                
                // Update initial joint angles
                for (int i = 0; i < articulationJoints.Count && i < 6; i++)
                {
                    if (articulationJoints[i] != null && articulationJoints[i].jointPosition.dofCount > 0)
                    {
                        initialJointAngles[i] = articulationJoints[i].jointPosition[0] * Mathf.Rad2Deg;
                    }
                }
                
                Debug.Log($"[OptimizedRB10IK] Reset rotation reference - Baselines: X={baselineXRotation:F1}°, Y={baselineYRotation:F1}°");
                Debug.Log($"[OptimizedRB10IK] Initial joint angles - J4: {initialJointAngles[3]:F1}°, J6: {initialJointAngles[5]:F1}°");
            }
        }
        
        [ContextMenu("Set Y-Baseline to 45 degrees")]
        public void SetYBaselineTo45()
        {
            baselineYRotation = 45f;
            baselineXRotation = 0f;
            Debug.Log("[OptimizedRB10IK] Set baselines: X=0°, Y=45°");
            
            // Also update initial joint angles to current
            if (Application.isPlaying && articulationJoints.Count >= 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (articulationJoints[i] != null && articulationJoints[i].jointPosition.dofCount > 0)
                    {
                        initialJointAngles[i] = articulationJoints[i].jointPosition[0] * Mathf.Rad2Deg;
                    }
                }
                initialRotationCaptured = true;
            }
        }
        
        void ApplyDirectWristControl()
        {
            // Direct control of wrist joints bypassing all IK calculations
            if (!initialRotationCaptured || targetTransform == null || articulationJoints.Count < 6)
                return;
                
            // Get current euler angles of TargetTransform
            Vector3 currentEuler = targetTransform.rotation.eulerAngles;
            
            // Normalize to -180 to 180 range
            float currentX = NormalizeAngle(currentEuler.x);
            float currentY = NormalizeAngle(currentEuler.y);
            
            // Calculate deltas from baselines
            float deltaX = currentX - baselineXRotation;
            float deltaY = currentY - baselineYRotation;
            
            // Apply rotation multiplier
            deltaX *= wristRotationMultiplier;
            deltaY *= wristRotationMultiplier;
            
            // Link4 (Joint 3) - Direct X-axis control with inversion
            if (articulationJoints[3] != null)
            {
                float link4Target = initialJointAngles[3] - deltaX; // Inverted
                link4Target = ClampAngle(link4Target, jointLimits[3].min, jointLimits[3].max);
                
                if (useDirectTransformControl)
                {
                    // METHOD 1: Force ArticulationBody position directly
                    // Convert angle to radians for ArticulationBody
                    float link4RadianTarget = link4Target * Mathf.Deg2Rad;
                    
                    // Create ArticulationReducedSpace with the target position
                    ArticulationReducedSpace targetPosition = new ArticulationReducedSpace(link4RadianTarget);
                    
                    // Directly set the joint position (bypasses physics simulation)
                    articulationJoints[3].jointPosition = targetPosition;
                    
                    // Also update the drive target for consistency
                    ArticulationDrive drive4 = articulationJoints[3].xDrive;
                    drive4.target = link4Target;
                    drive4.stiffness = float.MaxValue; // Maximum stiffness for instant response
                    drive4.damping = 10000f;
                    articulationJoints[3].xDrive = drive4;
                    
                    // Force immediate update
                    articulationJoints[3].SetDriveTarget(ArticulationDriveAxis.X, link4Target);
                }
                else
                {
                    // METHOD 2: ArticulationBody control (physics-based)
                    var drive4 = articulationJoints[3].xDrive;
                    drive4.target = link4Target;
                    drive4.stiffness = 1000000f; // Very high stiffness for immediate response
                    drive4.damping = 10000f;
                    articulationJoints[3].xDrive = drive4;
                    
                    // Force immediate update
                    articulationJoints[3].SetDriveTarget(ArticulationDriveAxis.X, link4Target);
                }
                
                debugLink4Angle = link4Target; // Store for debug
                
                if (showDebugVisualization)
                    Debug.Log($"[FORCE OVERRIDE] Link4: {link4Target:F1}° (ΔX={-deltaX/wristRotationMultiplier:F1}° inverted) - Method: {(useDirectTransformControl ? "TRANSFORM" : "ARTICULATION")}");
            }
            
            // Link6 (Joint 5) - Direct Y-axis control from 45° baseline
            if (articulationJoints[5] != null)
            {
                float link6Target = initialJointAngles[5] + deltaY;
                link6Target = ClampAngle(link6Target, jointLimits[5].min, jointLimits[5].max);
                
                if (useDirectTransformControl)
                {
                    // METHOD 1: Force ArticulationBody position directly
                    // Convert angle to radians for ArticulationBody
                    float link6RadianTarget = link6Target * Mathf.Deg2Rad;
                    
                    // Create ArticulationReducedSpace with the target position
                    ArticulationReducedSpace targetPosition = new ArticulationReducedSpace(link6RadianTarget);
                    
                    // Directly set the joint position (bypasses physics simulation)
                    articulationJoints[5].jointPosition = targetPosition;
                    
                    // Also update the drive target for consistency
                    ArticulationDrive drive6 = articulationJoints[5].xDrive;
                    drive6.target = link6Target;
                    drive6.stiffness = float.MaxValue; // Maximum stiffness for instant response
                    drive6.damping = 10000f;
                    articulationJoints[5].xDrive = drive6;
                    
                    // Force immediate update
                    articulationJoints[5].SetDriveTarget(ArticulationDriveAxis.X, link6Target);
                }
                else
                {
                    // METHOD 2: ArticulationBody control (physics-based)
                    var drive6 = articulationJoints[5].xDrive;
                    drive6.target = link6Target;
                    drive6.stiffness = 1000000f; // Very high stiffness for immediate response
                    drive6.damping = 10000f;
                    articulationJoints[5].xDrive = drive6;
                    
                    // Force immediate update
                    articulationJoints[5].SetDriveTarget(ArticulationDriveAxis.X, link6Target);
                }
                
                debugLink6Angle = link6Target; // Store for debug
                
                if (showDebugVisualization)
                    Debug.Log($"[FORCE OVERRIDE] Link6: {link6Target:F1}° (ΔY={deltaY/wristRotationMultiplier:F1}° from 45°) - Method: {(useDirectTransformControl ? "TRANSFORM" : "ARTICULATION")}");
            }
            
            // Force physics update for all methods
            if (articulationJoints.Count > 0 && articulationJoints[0] != null)
            {
                // TeleportRoot forces immediate physics update for the entire chain
                Vector3 currentPos = articulationJoints[0].transform.position;
                Quaternion currentRot = articulationJoints[0].transform.rotation;
                articulationJoints[0].TeleportRoot(currentPos, currentRot);
            }
        }
        
        [ContextMenu("Log Debug Info")]
        public void LogDebugInfo()
        {
            if (targetTransform != null)
            {
                Vector3 currentEuler = targetTransform.rotation.eulerAngles;
                float normalizedX = NormalizeAngle(currentEuler.x);
                float normalizedY = NormalizeAngle(currentEuler.y);
                
                Debug.Log($"[DEBUG] Current Target Euler: {currentEuler} (Normalized: X={normalizedX:F1}° Y={normalizedY:F1}°)");
                Debug.Log($"[DEBUG] Baselines: X={baselineXRotation:F1}° Y={baselineYRotation:F1}°");
                Debug.Log($"[DEBUG] Delta from baseline: ΔX={(normalizedX - baselineXRotation):F1}° ΔY={(normalizedY - baselineYRotation):F1}°");
                Debug.Log($"[DEBUG] Applied to joints (with multiplier {wristRotationMultiplier}x):");
                Debug.Log($"[DEBUG]   Link4 (inverted X): {debugLink4Angle:F1}°");
                Debug.Log($"[DEBUG]   Link6 (Y from 45°): {debugLink6Angle:F1}°");
                
                if (articulationJoints.Count >= 6)
                {
                    for (int i = 3; i < 6; i++)
                    {
                        var ab = articulationJoints[i];
                        if (ab != null && ab.jointPosition.dofCount > 0)
                        {
                            float current = ab.jointPosition[0] * Mathf.Rad2Deg;
                            float target = ab.xDrive.target;
                            string jointName = i == 3 ? "link4" : i == 4 ? "link5" : "link6";
                            Debug.Log($"[DEBUG] {jointName} (Joint{i+1}) - Current: {current:F1}° | Target: {target:F1}° | Error: {(target-current):F1}°");
                        }
                    }
                }
            }
        }
    }
}