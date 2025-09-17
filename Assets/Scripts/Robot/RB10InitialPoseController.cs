using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace SmartTeaching.Robot
{
    /// <summary>
    /// RB10-1300E 로봇의 초기 자세를 설정하는 컨트롤러
    /// Initial pose: Base 45°, Elbow 90°, Wrist2 90°, 나머지 0°
    /// </summary>
    public class RB10InitialPoseController : MonoBehaviour
    {
        [Header("Robot Configuration")]
        [SerializeField] private string robotObjectName = "rb10_1300e";
        [SerializeField] private GameObject robotObject;
        
        [Header("Initial Joint Angles (degrees)")]
        [SerializeField] private float joint1_Base = 45f;      // Base joint - 45도
        [SerializeField] private float joint2_Shoulder = 0f;   // Shoulder joint - 0도
        [SerializeField] private float joint3_Elbow = 90f;     // Elbow joint - 90도
        [SerializeField] private float joint4_Wrist1 = 0f;     // Wrist1 joint - 0도
        [SerializeField] private float joint5_Wrist2 = 90f;    // Wrist2 joint - 90도
        [SerializeField] private float joint6_Wrist3 = 0f;     // Wrist3 joint - 0도
        
        [Header("Joint Names")]
        [SerializeField] private string[] jointNames = new string[]
        {
            "joint1",  // Base
            "joint2",  // Shoulder
            "joint3",  // Elbow
            "joint4",  // Wrist1
            "joint5",  // Wrist2
            "joint6"   // Wrist3
        };
        
        [Header("Motion Settings")]
        [SerializeField] private bool setOnStart = true;
        [SerializeField] private bool smoothTransition = false;
        [SerializeField] private float transitionDuration = 2f;
        [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        
        [Header("Joint Control Settings")]
        [SerializeField] private float jointStiffness = 10000f;
        [SerializeField] private float jointDamping = 100f;
        [SerializeField] private float jointForceLimit = 1000f;
        
        [Header("Debug")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private bool showJointStatus = true;
        
        private ArticulationBody[] articulationBodies;
        private float[] targetJointAngles;
        private float[] currentJointAngles;
        private bool isInitialized = false;
        private Coroutine transitionCoroutine;
        
        void Awake()
        {
            // Find robot object if not assigned
            if (robotObject == null)
            {
                FindRobotObject();
            }
            
            // Initialize joint angle arrays
            targetJointAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            currentJointAngles = new float[6];
        }
        
        void Start()
        {
            if (setOnStart)
            {
                InitializeRobotPose();
            }
        }
        
        void FindRobotObject()
        {
            // Try to find robot object by name
            robotObject = GameObject.Find(robotObjectName);
            
            if (robotObject == null)
            {
                // Try variations
                string[] variations = { "rb10_1300e", "rb10-1300e", "RB10_1300E", "RB10-1300E" };
                foreach (string name in variations)
                {
                    robotObject = GameObject.Find(name);
                    if (robotObject != null) break;
                }
            }
            
            if (robotObject == null)
            {
                Debug.LogError($"[RB10InitialPoseController] Robot object '{robotObjectName}' not found!");
            }
            else
            {
                Debug.Log($"[RB10InitialPoseController] Found robot object: {robotObject.name}");
            }
        }
        
        /// <summary>
        /// Initialize robot pose with configured joint angles
        /// </summary>
        public void InitializeRobotPose()
        {
            if (robotObject == null)
            {
                Debug.LogError("[RB10InitialPoseController] Robot object is null!");
                return;
            }
            
            // Get all ArticulationBody components
            articulationBodies = robotObject.GetComponentsInChildren<ArticulationBody>();
            
            if (articulationBodies == null || articulationBodies.Length == 0)
            {
                Debug.LogError("[RB10InitialPoseController] No ArticulationBody components found!");
                return;
            }
            
            Debug.Log($"[RB10InitialPoseController] Found {articulationBodies.Length} ArticulationBody components");
            
            // Filter out the root ArticulationBody (usually the base)
            List<ArticulationBody> jointBodies = new List<ArticulationBody>();
            foreach (var body in articulationBodies)
            {
                if (!body.isRoot && body.jointType != ArticulationJointType.FixedJoint)
                {
                    jointBodies.Add(body);
                    Debug.Log($"[RB10InitialPoseController] Joint found: {body.name} (Type: {body.jointType})");
                }
            }
            
            if (jointBodies.Count != 6)
            {
                Debug.LogWarning($"[RB10InitialPoseController] Expected 6 joints, but found {jointBodies.Count}");
            }
            
            // Apply initial pose
            if (smoothTransition)
            {
                StartSmoothTransition(jointBodies);
            }
            else
            {
                SetJointAnglesImmediate(jointBodies);
            }
            
            isInitialized = true;
        }
        
        /// <summary>
        /// Set joint angles immediately
        /// </summary>
        void SetJointAnglesImmediate(List<ArticulationBody> jointBodies)
        {
            for (int i = 0; i < Mathf.Min(jointBodies.Count, targetJointAngles.Length); i++)
            {
                ArticulationBody joint = jointBodies[i];
                float targetAngle = targetJointAngles[i];
                
                // Configure joint drive
                ArticulationDrive drive = joint.xDrive;
                drive.stiffness = jointStiffness;
                drive.damping = jointDamping;
                drive.forceLimit = jointForceLimit;
                drive.target = targetAngle;
                joint.xDrive = drive;
                
                if (debugMode)
                {
                    Debug.Log($"[RB10InitialPoseController] Set {joint.name} to {targetAngle}°");
                }
            }
            
            Debug.Log("[RB10InitialPoseController] Initial pose set successfully!");
        }
        
        /// <summary>
        /// Start smooth transition to target pose
        /// </summary>
        void StartSmoothTransition(List<ArticulationBody> jointBodies)
        {
            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
            }
            
            transitionCoroutine = StartCoroutine(SmoothTransitionCoroutine(jointBodies));
        }
        
        /// <summary>
        /// Coroutine for smooth transition
        /// </summary>
        IEnumerator SmoothTransitionCoroutine(List<ArticulationBody> jointBodies)
        {
            Debug.Log("[RB10InitialPoseController] Starting smooth transition...");
            
            // Get current joint angles
            float[] startAngles = new float[jointBodies.Count];
            for (int i = 0; i < jointBodies.Count; i++)
            {
                startAngles[i] = jointBodies[i].xDrive.target;
            }
            
            float elapsedTime = 0f;
            
            while (elapsedTime < transitionDuration)
            {
                float t = elapsedTime / transitionDuration;
                float curveValue = transitionCurve.Evaluate(t);
                
                for (int i = 0; i < Mathf.Min(jointBodies.Count, targetJointAngles.Length); i++)
                {
                    ArticulationBody joint = jointBodies[i];
                    float currentAngle = Mathf.Lerp(startAngles[i], targetJointAngles[i], curveValue);
                    
                    ArticulationDrive drive = joint.xDrive;
                    drive.stiffness = jointStiffness;
                    drive.damping = jointDamping;
                    drive.forceLimit = jointForceLimit;
                    drive.target = currentAngle;
                    joint.xDrive = drive;
                    
                    currentJointAngles[i] = currentAngle;
                }
                
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure final position is exactly the target
            SetJointAnglesImmediate(jointBodies);
            
            Debug.Log("[RB10InitialPoseController] Smooth transition completed!");
        }
        
        /// <summary>
        /// Set custom joint angles
        /// </summary>
        public void SetCustomJointAngles(float[] angles)
        {
            if (angles == null || angles.Length != 6)
            {
                Debug.LogError("[RB10InitialPoseController] Invalid angles array! Expected 6 values.");
                return;
            }
            
            targetJointAngles = angles;
            InitializeRobotPose();
        }
        
        /// <summary>
        /// Reset to default initial pose
        /// </summary>
        public void ResetToDefaultPose()
        {
            joint1_Base = 45f;
            joint2_Shoulder = 0f;
            joint3_Elbow = 90f;
            joint4_Wrist1 = 0f;
            joint5_Wrist2 = 90f;
            joint6_Wrist3 = 0f;
            
            targetJointAngles = new float[] 
            { 
                joint1_Base, 
                joint2_Shoulder, 
                joint3_Elbow, 
                joint4_Wrist1, 
                joint5_Wrist2, 
                joint6_Wrist3 
            };
            
            InitializeRobotPose();
        }
        
        /// <summary>
        /// Get current joint angles
        /// </summary>
        public float[] GetCurrentJointAngles()
        {
            if (articulationBodies == null || articulationBodies.Length == 0)
                return currentJointAngles;
            
            List<ArticulationBody> jointBodies = articulationBodies
                .Where(b => !b.isRoot && b.jointType != ArticulationJointType.FixedJoint)
                .ToList();
            
            for (int i = 0; i < Mathf.Min(jointBodies.Count, currentJointAngles.Length); i++)
            {
                currentJointAngles[i] = jointBodies[i].jointPosition[0] * Mathf.Rad2Deg;
            }
            
            return currentJointAngles;
        }
        
        void OnGUI()
        {
            if (!showJointStatus || !isInitialized) return;
            
            GUI.Box(new Rect(10, 10, 250, 200), "RB10 Joint Status");
            
            float[] angles = GetCurrentJointAngles();
            for (int i = 0; i < angles.Length; i++)
            {
                string jointLabel = i < jointNames.Length ? jointNames[i] : $"Joint {i + 1}";
                GUI.Label(new Rect(20, 40 + i * 25, 230, 20), 
                    $"{jointLabel}: {angles[i]:F1}° (Target: {targetJointAngles[i]:F1}°)");
            }
        }
        
        /// <summary>
        /// Editor helper to test pose in edit mode
        /// </summary>
        [ContextMenu("Apply Initial Pose")]
        public void ApplyInitialPoseInEditor()
        {
            InitializeRobotPose();
        }
        
        [ContextMenu("Reset to Zero Pose")]
        public void ResetToZeroPose()
        {
            SetCustomJointAngles(new float[] { 0, 0, 0, 0, 0, 0 });
        }
    }
}